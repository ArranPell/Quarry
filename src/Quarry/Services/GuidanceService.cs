using Blish_HUD;
using Blish_HUD.Controls;
using Microsoft.Xna.Framework;
using Quarry.Models;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Quarry.Services
{
    // What the player is being guided to right now: a focused achievement (optionally one step of it),
    // or failing that the nearest remaining objective across the Target List. Shared by the Target List
    // strip, the Inspector and the on-screen arrow so they all agree.
    public class GuidanceService : IDisposable
    {
        // 4Hz while moving; every 2s when standing still (progress, pack or map data can still change).
        private const double RefreshSeconds = 0.25;
        private const double IdleRefreshSeconds = 2.0;
        private const float MoveThresholdSquared = 0.25f;
        // Within this many metres you're "there". Generous on purpose: marker and wiki positions are
        // approximate and the API takes minutes to confirm a step anyway.
        private const float ArrivalMetres = 8f;

        private readonly NearestObjectiveService nearestObjectiveService;
        private readonly AchievementTrackerService achievementTrackerService;
        private readonly AchievementService achievementService;
        private readonly CurrentMapService currentMapService;
        private readonly Logger logger;

        private double refreshTimer;
        private double idleTimer;
        private Vector3 lastPosition;
        private volatile bool invalidated = true;

        public GuidanceService(NearestObjectiveService nearestObjectiveService, AchievementTrackerService achievementTrackerService, AchievementService achievementService, CurrentMapService currentMapService, Logger logger)
        {
            this.nearestObjectiveService = nearestObjectiveService;
            this.achievementTrackerService = achievementTrackerService;
            this.achievementService = achievementService;
            this.currentMapService = currentMapService;
            this.logger = logger;

            // These can fire off the main thread; they only flag a refresh, which Update does.
            this.currentMapService.Changed += this.Invalidate;
            this.achievementService.PlayerAchievementsLoaded += this.Invalidate;
            this.achievementTrackerService.AchievementTracked += this.OnTrackedChanged;
            this.achievementTrackerService.AchievementUntracked += this.OnUntracked;
        }

        public int? FocusAchievementId { get; private set; }

        public int? FocusBit { get; private set; }

        // Null when nothing tracked (or focused) has anything left on this map.
        public GuideTarget Current { get; private set; }

        // Raised on the main thread whenever Current or the focus changes.
        public event Action Changed;

        public void Focus(int achievementId, int? bit = null)
        {
            this.FocusAchievementId = achievementId;
            this.FocusBit = bit is int b && b >= 0 ? bit : null;
            this.Invalidate();
        }

        public void ClearFocus()
        {
            this.FocusAchievementId = null;
            this.FocusBit = null;
            this.Invalidate();
        }

        // Steps the focus through tracked achievements that have something on this map, then off.
        public void FocusNext()
        {
            var mapId = this.currentMapService.MapId;
            var player = GameService.Gw2Mumble.PlayerCharacter.Position;

            // Nearest first, so the first press goes to what's closest.
            var candidates = this.achievementTrackerService.ActiveAchievements.ToList()
                .Select(id => (Id: id, Top: this.nearestObjectiveService.GetRemaining(id, mapId, player).FirstOrDefault()))
                .Where(x => x.Top != null)
                .OrderBy(x => x.Top.DistanceMetres)
                .Select(x => x.Id)
                .ToList();

            if (candidates.Count == 0)
            {
                ScreenNotification.ShowNotification("Nothing on your Target List is on this map");
                this.ClearFocus();
                return;
            }

            var index = this.FocusAchievementId.HasValue ? candidates.IndexOf(this.FocusAchievementId.Value) : -1;

            if (index + 1 >= candidates.Count && index >= 0)
            {
                this.ClearFocus();
                ScreenNotification.ShowNotification("Guiding to the nearest target");
                return;
            }

            this.Focus(candidates[index + 1]);
        }

        // Ticks the step you've arrived at as done (manual tick, until the API confirms it).
        public void TickArrived()
        {
            var current = this.Current;

            if (current is null || !current.Arrived || current.Objective.Row < 0)
            {
                return;
            }

            this.achievementService.ToggleManualCompleteStatus(current.AchievementId, current.Objective.Row);
            ScreenNotification.ShowNotification($"Ticked: {current.Objective.Name}");
            this.Invalidate();
        }

        public void Invalidate() => this.invalidated = true;

        public void Update(GameTime gameTime)
        {
            var elapsed = gameTime.ElapsedGameTime.TotalSeconds;
            this.refreshTimer += elapsed;
            this.idleTimer += elapsed;

            if (!this.invalidated && this.refreshTimer < RefreshSeconds)
            {
                return;
            }

            this.refreshTimer = 0;
            var player = GameService.Gw2Mumble.PlayerCharacter.Position;
            var moved = Vector3.DistanceSquared(player, this.lastPosition) > MoveThresholdSquared;

            if (!this.invalidated && !moved && this.idleTimer < IdleRefreshSeconds)
            {
                return;
            }

            this.invalidated = false;
            this.idleTimer = 0;
            this.lastPosition = player;

            try
            {
                this.Current = this.Compute(player);
            }
            catch (Exception ex)
            {
                // Never let a bad route or wiki row take the game loop down; try again next tick.
                this.logger.Warn(ex, "Guidance: couldn't work out the current target.");
                this.Current = null;
            }

            this.Changed?.Invoke();
        }

        private GuideTarget Compute(Vector3 player)
        {
            // Until the account's progress is in, everything looks unfinished.
            if (this.achievementService.PlayerAchievements is null)
            {
                return null;
            }

            var mapId = this.currentMapService.MapId;

            if (mapId <= 0)
            {
                return null;
            }

            int achievementId;
            RemainingObjective objective;

            // A finished achievement has nothing left to guide to anywhere; go back to the nearest.
            if (this.FocusAchievementId is int done && this.achievementService.HasFinishedAchievement(done))
            {
                this.FocusAchievementId = null;
                this.FocusBit = null;
            }

            if (this.FocusAchievementId is int focused)
            {
                var remaining = this.nearestObjectiveService.GetRemaining(focused, mapId, player);

                // A focused step that's gone (done, or ticked) hands over to the achievement's next
                // nearest step -- that's the auto-advance.
                objective = this.FocusBit is int bit ? remaining.FirstOrDefault(o => o.Bit == bit) : null;

                if (objective is null)
                {
                    this.FocusBit = null;
                    objective = remaining.FirstOrDefault();
                }

                achievementId = focused;
            }
            else
            {
                achievementId = 0;
                objective = null;

                foreach (var id in this.achievementTrackerService.ActiveAchievements.ToList())
                {
                    var top = this.nearestObjectiveService.GetRemaining(id, mapId, player).FirstOrDefault();

                    if (top != null && (objective is null || top.DistanceMetres < objective.DistanceMetres))
                    {
                        objective = top;
                        achievementId = id;
                    }
                }
            }

            if (objective is null)
            {
                return null;
            }

            return new GuideTarget
            {
                AchievementId = achievementId,
                Objective = objective,
                Waypoint = this.nearestObjectiveService.NearestWaypoint(achievementId, mapId, player),
                // An area (sector centroid) has no spot to arrive at.
                Arrived = objective.AreaHint is null && objective.DistanceMetres <= ArrivalMetres,
                Focused = this.FocusAchievementId.HasValue,
            };
        }

        private void OnTrackedChanged(int achievementId) => this.Invalidate();

        private void OnUntracked(int achievementId)
        {
            if (this.FocusAchievementId == achievementId)
            {
                this.FocusAchievementId = null;
                this.FocusBit = null;
            }

            this.Invalidate();
        }

        public void Dispose()
        {
            this.currentMapService.Changed -= this.Invalidate;
            this.achievementService.PlayerAchievementsLoaded -= this.Invalidate;
            this.achievementTrackerService.AchievementTracked -= this.OnTrackedChanged;
            this.achievementTrackerService.AchievementUntracked -= this.OnUntracked;
        }
    }
}
