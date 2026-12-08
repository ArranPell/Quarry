using Quarry.Services;
using Quarry.WikiData.Achievement;
using Quarry.UserInterface.Views;
using Gw2Sharp.WebApi.V2.Models;
using System.Collections.Generic;

namespace Quarry.Services.Factories
{
    public class AchievementItemOverviewFactory
    {
        private readonly AchievementCardFactory achievementCardFactory;
        private readonly AchievementService achievementService;
        private readonly BitAlignmentService bitAlignmentService;

        public AchievementItemOverviewFactory(AchievementCardFactory achievementCardFactory, AchievementService achievementService, BitAlignmentService bitAlignmentService)
        {
            this.achievementCardFactory = achievementCardFactory;
            this.achievementService = achievementService;
            this.bitAlignmentService = bitAlignmentService;
        }

        public AchievementItemOverview Create(IEnumerable<(AchievementCategory, AchievementTableEntry)> achievements, string title)
            => new AchievementItemOverview(achievements, title, this.achievementService, this.achievementCardFactory, this.bitAlignmentService);
    }
}
