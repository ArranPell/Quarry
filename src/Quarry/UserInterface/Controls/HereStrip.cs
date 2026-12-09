using Blish_HUD;
using Blish_HUD.Controls;
using Blish_HUD.Settings;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Quarry.Interfaces;
using Quarry.Models;
using Quarry.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Quarry.UserInterface.Controls
{
    // The Target List's Here strip: top three Here candidates for the current map, under the targets.
    // Owns its data refresh and rows; the window only positions it and listens for ContentHeightChanged.
    public class HereStrip : Panel
    {
        private const int Cap = 3;
        private const int HeaderHeight = 24;
        private const int RowHeight = 24;
        private const int DividerHeight = 1;
        private const int TopPadding = 4;
        // ArranPell, 2026-09-14, after the Phase 35 load-test: the "+" read as too tiny at 16px/SectionFont.
        private const int AddButtonWidth = 22;

        private readonly IAchievementTrackerService achievementTrackerService;
        private readonly IInspectorWindowManager inspectorWindowManager;
        private readonly ICurrentMapService currentMapService;
        private readonly IHereService hereService;
        private readonly IHereExclusionService hereExclusionService;
        private readonly SettingEntry<int> hereCap;
        private readonly Logger logger;
        private readonly List<(Panel Row, Label NameLabel, Label ProgressLabel, Label AddLabel, Label MoreLabel, ContextMenuStrip Menu, string Name)> rows = new List<(Panel, Label, Label, Label, Label, ContextMenuStrip, string)>();
        private readonly CancellationTokenSource cts = new CancellationTokenSource();
        private readonly Label headerLabel;
        private int requestSequence;

        public HereStrip(
            IAchievementTrackerService achievementTrackerService,
            IInspectorWindowManager inspectorWindowManager,
            ICurrentMapService currentMapService,
            IHereService hereService,
            IHereExclusionService hereExclusionService,
            SettingEntry<int> hereCap,
            Logger logger)
        {
            this.achievementTrackerService = achievementTrackerService;
            this.inspectorWindowManager = inspectorWindowManager;
            this.currentMapService = currentMapService;
            this.hereService = hereService;
            this.hereExclusionService = hereExclusionService;
            this.hereCap = hereCap;
            this.logger = logger;
            this.Visible = false;
            this.Height = 0;

            this.headerLabel = new Label()
            {
                Parent = this,
                Font = UiStyle.SectionFont,
                Height = HeaderHeight,
                Location = new Point(4, DividerHeight + TopPadding),
            };

            UiStyle.ApplyShadow(this.headerLabel, UiStyle.Accent);

            // Everything that changes the strip's answer: map, targets, hide/snooze, and HereService's
            // own invalidation (a poll, a tick, the API categories, an alignment, the pack index).
            this.currentMapService.Changed += this.Refresh;
            this.achievementTrackerService.AchievementTracked += this.OnTrackedChanged;
            this.achievementTrackerService.AchievementUntracked += this.OnTrackedChanged;
            this.hereExclusionService.Changed += this.Refresh;
            this.hereService.CandidatesInvalidated += this.Refresh;
        }

        // Raised on the main thread whenever ContentHeight changes, so the owner can re-flow.
        public event Action ContentHeightChanged;

        // Divider, header and rows; 0 when the strip has nothing to say (data not loaded yet).
        public int ContentHeight { get; private set; }

        private void OnTrackedChanged(int achievementId) => this.Refresh();

        // Shares HereService's (mapId, max, filter) cache with Quarry's Here tab -- pass hereCap.Value,
        // not Cap, or the two callers would evict each other's cached result on every map change.
        public void Refresh()
        {
            var requestId = Interlocked.Increment(ref this.requestSequence);
            var token = this.cts.Token;

            _ = Task.Run(async () =>
            {
                HereResult result;

                try
                {
                    result = await this.hereService.GetCandidatesAsync(this.hereCap.Value, token);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                catch (Exception ex)
                {
                    this.logger.Warn(ex, "Here strip: the candidates lookup failed.");
                    result = null;
                }

                if (token.IsCancellationRequested || requestId != this.requestSequence)
                {
                    return;
                }

                GameService.Overlay.QueueMainThreadUpdate(gameTime => this.Render(result));
            }, token);
        }

        // Rebuilt wholesale rather than diffed -- at most 3 rows.
        private void Render(HereResult result)
        {
            if (this.cts.IsCancellationRequested)
            {
                return;
            }

            foreach (var controls in this.rows)
            {
                controls.Menu?.Dispose();
                controls.Row.Dispose();
            }

            this.rows.Clear();

            var headerText = this.BuildHeaderText(result, out var shown);

            if (headerText != null)
            {
                this.headerLabel.Text = headerText;

                foreach (var candidate in shown)
                {
                    this.CreateRow(candidate);
                }
            }

            var height = headerText == null ? 0 : DividerHeight + TopPadding + HeaderHeight + (this.rows.Count * RowHeight);
            this.Visible = height > 0;
            this.Height = height;
            this.LayoutRows();

            if (height != this.ContentHeight)
            {
                this.ContentHeight = height;
                this.ContentHeightChanged?.Invoke();
            }
        }

        // When the data can't answer, say so in one line. Null only for NotLoaded: no line at all.
        private string BuildHeaderText(HereResult result, out IReadOnlyList<HereCandidate> shown)
        {
            shown = Array.Empty<HereCandidate>();

            if (result is null)
            {
                return "HERE  couldn't load — try again shortly";
            }

            if (result.Reason == HereResultReason.NotLoaded)
            {
                return null;
            }

            var mapName = this.currentMapService.MapName ?? "this map";

            if (result.Reason == HereResultReason.NoCategoryForMap)
            {
                return $"HERE  {mapName}: no guided achievements yet";
            }

            if (result.Reason == HereResultReason.NoPermission)
            {
                return "HERE  achievement permissions not granted";
            }

            // Filtered against the tracked set from the uncapped ranking, so tracking the top N refills
            // the strip with the next three rather than emptying it.
            var pool = result.RankedUncapped.Count > 0 ? result.RankedUncapped : result.Candidates;
            shown = pool.Where(c => !this.achievementTrackerService.IsBeingTracked(c.Achievement.Id)).Take(Cap).ToList();

            var text = shown.Count > 0 || result.FilteredByGuidance == 0
                ? $"HERE  {mapName} · {shown.Count}"
                : $"HERE  {mapName} · {result.FilteredByGuidance} filtered by your guidance filter";

            if (result.HiddenCount > 0)
            {
                text += $" · {result.HiddenCount} hidden";
            }

            if (result.Partial)
            {
                text += " · partial";
            }

            return text;
        }

        private void CreateRow(HereCandidate candidate)
        {
            var achievement = candidate.Achievement;
            var achievementId = achievement.Id;

            var row = new Panel()
            {
                Parent = this,
                Height = RowHeight,
            };

            var addLabel = new Label()
            {
                Parent = row,
                Text = "+",
                Width = AddButtonWidth,
                Height = RowHeight,
                Font = UiStyle.NumeralFont,
                HorizontalAlignment = HorizontalAlignment.Center,
                BasicTooltipText = "Add to Target List",
            };

            UiStyle.ApplyShadow(addLabel, UiStyle.NearDone);

            addLabel.Click += (s, e) =>
            {
                if (!this.achievementTrackerService.TrackAchievement(achievementId))
                {
                    ScreenNotification.ShowNotification("Target list full");
                }
            };

            var progressLabel = new Label()
            {
                Parent = row,
                Text = $"{candidate.Current}/{candidate.Max}",
                Height = RowHeight,
                HorizontalAlignment = HorizontalAlignment.Right,
                Font = UiStyle.BodyFont,
            };

            UiStyle.ApplyShadow(progressLabel, candidate.Max > 0 && (double)candidate.Current / candidate.Max >= 0.75 ? UiStyle.NearDone : UiStyle.TextPrimary);

            var nameLabel = new Label()
            {
                Parent = row,
                Height = RowHeight,
                Location = new Point(4, 0),
                Font = UiStyle.BodyFont,
            };

            UiStyle.ApplyTextPrimary(nameLabel);

            void OpenInInspector(object s, Blish_HUD.Input.MouseEventArgs e) => this.inspectorWindowManager.ShowAchievement(achievement);
            nameLabel.Click += OpenInInspector;
            progressLabel.Click += OpenInInspector;

            // Same exclusion actions as the Here card. Left-click "⋯", not right-click (Blish UI rule).
            var menu = new ContextMenuStrip();
            var notToday = menu.AddMenuItem("Not today");
            notToday.BasicTooltipText = "Hide from Here until the daily reset (00:00 UTC).";
            notToday.Click += (s, e) => this.hereExclusionService.Snooze(achievementId);

            var notInterested = menu.AddMenuItem("Not interested");
            notInterested.BasicTooltipText = "Hide from Here until you un-hide it.";
            notInterested.Click += (s, e) => this.hereExclusionService.Hide(achievementId);

            var moreLabel = UiStyle.CreateMoreLabel(row, RowHeight, "More: hide for today, hide for good");
            moreLabel.Click += (s, e) => menu.Show(GameService.Input.Mouse.Position);

            this.rows.Add((row, nameLabel, progressLabel, addLabel, moreLabel, menu, achievement.Name.Trim()));
        }

        private void LayoutRows()
        {
            // Panel's constructor sizes the control before ours has built the header label.
            if (this.headerLabel is null)
            {
                return;
            }

            this.headerLabel.Width = Math.Max(this.Width - 8, 0);
            var y = DividerHeight + TopPadding + HeaderHeight;

            foreach (var c in this.rows)
            {
                c.Row.Location = new Point(8, y);
                c.Row.Width = Math.Max(this.Width - 16, 0);
                c.AddLabel.Location = new Point(c.Row.ContentRegion.Width - AddButtonWidth, 0);
                c.MoreLabel.Location = new Point(c.AddLabel.Location.X - UiStyle.MenuGlyphWidth - 2, 0);
                var progressWidth = UiStyle.MeasureBodyWidth(c.ProgressLabel.Text) + 4;
                c.ProgressLabel.Width = progressWidth;
                c.ProgressLabel.Location = new Point(c.MoreLabel.Location.X - progressWidth - 2, 0);
                var nameWidth = Math.Max(c.ProgressLabel.Location.X - 10, 20);
                c.NameLabel.Width = nameWidth;
                c.NameLabel.Text = StringUtils.TrimNameToWidth(c.Name, nameWidth);
                y += RowHeight;
            }
        }

        protected override void OnResized(ResizedEventArgs e)
        {
            base.OnResized(e);
            this.LayoutRows();
        }

        // Top edge: separates "what you're doing" (targets, above) from "what you could do" (here).
        public override void PaintBeforeChildren(SpriteBatch spriteBatch, Rectangle bounds)
        {
            spriteBatch.DrawOnCtrl(this, ContentService.Textures.Pixel, new Rectangle(0, 0, this.Width, DividerHeight), UiStyle.CardBorder);
            base.PaintBeforeChildren(spriteBatch, bounds);
        }

        protected override void DisposeControl()
        {
            this.currentMapService.Changed -= this.Refresh;
            this.achievementTrackerService.AchievementTracked -= this.OnTrackedChanged;
            this.achievementTrackerService.AchievementUntracked -= this.OnTrackedChanged;
            this.hereExclusionService.Changed -= this.Refresh;
            this.hereService.CandidatesInvalidated -= this.Refresh;
            this.cts.Cancel();
            this.cts.Dispose();

            foreach (var controls in this.rows)
            {
                controls.Menu?.Dispose();
            }

            this.rows.Clear();
            base.DisposeControl();
        }
    }
}
