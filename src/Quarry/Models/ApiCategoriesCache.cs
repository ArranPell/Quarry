using System;
using System.Collections.Generic;

namespace Quarry.Models
{
    // The last /v2/achievements/groups and /categories answer that loaded, kept on disk so an API outage
    // at startup falls back to it instead of an empty All tab (AchievementService). Only the fields the
    // module reads; the icon is kept as its URL because Gw2Sharp's RenderUrl doesn't serialize.
    public class ApiCategoriesCache
    {
        public int Schema { get; set; }

        public List<CachedAchievementGroup> Groups { get; set; } = new List<CachedAchievementGroup>();

        public List<CachedAchievementCategory> Categories { get; set; } = new List<CachedAchievementCategory>();
    }

    public class CachedAchievementGroup
    {
        public Guid Id { get; set; }

        public string Name { get; set; }

        public string Description { get; set; }

        public int Order { get; set; }

        public List<int> Categories { get; set; } = new List<int>();
    }

    public class CachedAchievementCategory
    {
        public int Id { get; set; }

        public string Name { get; set; }

        public string Description { get; set; }

        public int Order { get; set; }

        public string Icon { get; set; }

        public List<int> Achievements { get; set; } = new List<int>();
    }
}
