using Blish_HUD;
using Blish_HUD.Modules.Managers;
using Quarry.UserInterface.Windows;
using Quarry.WikiData.Achievement;
using Microsoft.Xna.Framework;
using System.Collections.Generic;
using System.Linq;

namespace Quarry.Services
{
    // Phase 45. Owns one "default" (unpinned) InspectorWindow, reused by replacing its content on every
    // Show* call -- a pinned copy stops being the default and lives on its own, closed the normal way.
    public class InspectorWindowManager
    {
        private readonly GraphicsService graphicsService;
        private readonly ContentsManager contentsManager;
        private readonly AchievementService achievementService;
        private readonly WikiSubpageDataService wikiSubpageDataService;
        private readonly BitAlignmentService bitAlignmentService;
        private readonly HuntService huntService;
        private readonly NearestObjectiveService nearestObjectiveService;
        private readonly CurrentMapService currentMapService;
        private readonly FormattedLabelHtmlService formattedLabelHtmlService;
        private readonly ExternalImageService externalImageService;
        private readonly AchievementTrackerService achievementTrackerService;
        private readonly GuidanceService guidanceService;
        private readonly List<InspectorWindow> pinnedWindows = new List<InspectorWindow>();

        // ArranPell, 2026-09-13: windows Update() hid for the world-map-open rule, not by the user closing
        // them -- a window's own Hidden handler checks this before disposing, the same guard
        // the old detail-window manager used for the same reason (retired in Phase 53).
        private readonly HashSet<InspectorWindow> forciblyHidden = new HashSet<InspectorWindow>();

        private InspectorWindow defaultWindow;

        public InspectorWindowManager(
            GraphicsService graphicsService,
            ContentsManager contentsManager,
            AchievementService achievementService,
            WikiSubpageDataService wikiSubpageDataService,
            BitAlignmentService bitAlignmentService,
            HuntService huntService,
            NearestObjectiveService nearestObjectiveService,
            CurrentMapService currentMapService,
            FormattedLabelHtmlService formattedLabelHtmlService,
            ExternalImageService externalImageService,
            AchievementTrackerService achievementTrackerService,
            GuidanceService guidanceService)
        {
            this.guidanceService = guidanceService;
            this.graphicsService = graphicsService;
            this.contentsManager = contentsManager;
            this.achievementService = achievementService;
            this.wikiSubpageDataService = wikiSubpageDataService;
            this.bitAlignmentService = bitAlignmentService;
            this.huntService = huntService;
            this.nearestObjectiveService = nearestObjectiveService;
            this.currentMapService = currentMapService;
            this.formattedLabelHtmlService = formattedLabelHtmlService;
            this.externalImageService = externalImageService;
            this.achievementTrackerService = achievementTrackerService;
        }

        // Opens (or replaces the content of) the default Inspector on the achievement view. A pinned
        // Inspector is untouched -- this always targets the one live "default" instance.
        public void ShowAchievement(AchievementTableEntry achievement)
        {
            var window = this.GetOrCreateDefaultWindow();
            window.SetAchievement(achievement);
            window.Show();
        }

        // Called by an InspectorWindow's own pin toggle: it stops being the default (so the next Show*
        // opens a fresh one) and keeps living until closed on its own.
        public void NotifyPinned(InspectorWindow window)
        {
            this.pinnedWindows.Add(window);

            if (this.defaultWindow == window)
            {
                this.defaultWindow = null;
            }

            // Load-test 2026-09-13: pinning was invisible -- the pinned window's Id-based SavesPosition
            // means the *next* fresh default window restores the exact same saved spot and lands right on
            // top of it, so nothing looked different. Move the pinned copy itself, once, so the click has
            // a visible effect regardless of where the next default window ends up.
            window.Location = new Point(window.Location.X + 30, window.Location.Y + 30);

            window.Hidden += (s, e) =>
            {
                if (this.forciblyHidden.Contains(window))
                {
                    return;
                }

                _ = this.pinnedWindows.Remove(window);
                window.Dispose();
            };
        }

        private InspectorWindow GetOrCreateDefaultWindow()
        {
            if (this.defaultWindow != null)
            {
                return this.defaultWindow;
            }

            var window = new InspectorWindow(
                this.contentsManager,
                this.achievementService,
                this.wikiSubpageDataService,
                this.bitAlignmentService,
                this.huntService,
                this.nearestObjectiveService,
                this.currentMapService,
                this.formattedLabelHtmlService,
                this.externalImageService,
                this.achievementTrackerService,
                this.guidanceService,
                this,
                isDefault: true)
            {
                Parent = this.graphicsService.SpriteScreen,
            };

            window.Hidden += (s, e) =>
            {
                if (this.forciblyHidden.Contains(window))
                {
                    return;
                }

                if (this.defaultWindow == window)
                {
                    this.defaultWindow = null;
                }

                window.Dispose();
            };

            this.defaultWindow = window;
            return window;
        }

        // ArranPell, 2026-09-13: same rule the Target List already has (Module.cs's own Update loop) --
        // hidden while the world map is open or the player isn't in-game, shown again once it closes.
        // Called from Module.Update().
        public void Update()
        {
            if (!GameService.Gw2Mumble.IsAvailable)
            {
                return;
            }

            var liveWindows = this.defaultWindow != null
                ? this.pinnedWindows.Append(this.defaultWindow)
                : this.pinnedWindows.AsEnumerable();

            if (!GameService.GameIntegration.Gw2Instance.IsInGame || GameService.Gw2Mumble.UI.IsMapOpen)
            {
                foreach (var window in liveWindows)
                {
                    if (window.Visible && this.forciblyHidden.Add(window))
                    {
                        window.Hide();
                    }
                }
            }
            else if (this.forciblyHidden.Count > 0)
            {
                foreach (var window in this.forciblyHidden)
                {
                    window.Show();
                }

                this.forciblyHidden.Clear();
            }
        }

        public void Dispose()
        {
            this.defaultWindow?.Dispose();
            this.defaultWindow = null;

            foreach (var window in this.pinnedWindows)
            {
                window.Dispose();
            }

            this.pinnedWindows.Clear();
        }
    }
}
