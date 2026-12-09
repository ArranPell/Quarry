namespace Quarry.Models
{
    public class GuideTarget
    {
        public int AchievementId { get; set; }

        public RemainingObjective Objective { get; set; }

        // Null when no waypoint is known for this map.
        public WaypointSuggestion Waypoint { get; set; }

        // Close enough to count as "you're on it" (and the step can be ticked from here).
        public bool Arrived { get; set; }

        public bool Focused { get; set; }
    }
}
