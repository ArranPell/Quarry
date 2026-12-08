using Quarry.Services;
using Blish_HUD;
using Quarry.Interfaces;
using Quarry.Models;
using Quarry.UserInterface.Controls;
using Quarry.WikiData.Achievement;

namespace Quarry.Services.Factories
{
    // Phase 40. Replaces IAchievementListItemFactory -- deleted in Phase 44 along with
    // AchievementListItem/AchievementButton, the View/DetailsButton path this supersedes.
    public class AchievementCardFactory
    {
        private readonly AchievementTrackerService achievementTrackerService;
        private readonly AchievementService achievementService;
        private readonly TextureService textureService;
        private readonly HuntService huntService;
        private readonly NearestObjectiveService nearestObjectiveService;
        private readonly CurrentMapService currentMapService;

        public AchievementCardFactory(
            AchievementTrackerService achievementTrackerService,
            AchievementService achievementService,
            TextureService textureService,
            HuntService huntService,
            NearestObjectiveService nearestObjectiveService,
            CurrentMapService currentMapService)
        {
            this.achievementTrackerService = achievementTrackerService;
            this.achievementService = achievementService;
            this.textureService = textureService;
            this.huntService = huntService;
            this.nearestObjectiveService = nearestObjectiveService;
            this.currentMapService = currentMapService;
        }

        public AchievementCard Create(AchievementTableEntry achievement, string icon, GuidanceInfo guidance = null, IHereCardActions hereCardActions = null, int? rank = null)
            => new AchievementCard(
                achievement,
                this.achievementTrackerService,
                this.achievementService,
                this.textureService,
                this.huntService,
                this.nearestObjectiveService,
                this.currentMapService,
                icon,
                guidance,
                hereCardActions,
                rank);
    }
}
