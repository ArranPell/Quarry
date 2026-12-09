using Gw2Sharp.WebApi.V2.Models;
using Microsoft.Xna.Framework;
using Quarry.Services;
using System;
using System.Collections.Generic;
using Xunit;

namespace Quarry.Tests
{
    public class PureLogicTests
    {
        private static readonly IReadOnlyDictionary<int, string> NoNames = new Dictionary<int, string>();

        // Wiki rows in a different order than the API's bits, one with a footnote marker, one matched by
        // item id: each row must land on its own bit, or ticking a row marks a different step done.
        [Fact]
        public void RowsMapToTheirOwnBits()
        {
            var rows = new[]
            {
                new BitAlignmentMatcher.Row("Ashen Skerries[1]", 0),
                new BitAlignmentMatcher.Row("Some Item", 4242),
                new BitAlignmentMatcher.Row("First Step.", 0),
            };

            var bits = new List<AchievementBit>
            {
                new AchievementTextBit { Text = "First Step" },
                new AchievementTextBit { Text = "Ashen  Skerries" },
                new AchievementItemBit { Id = 4242 },
            };

            var rowToBit = BitAlignmentMatcher.ComputeRowToBit(rows, bits, NoNames, NoNames);

            Assert.Equal(new[] { 1, 2, 0 }, rowToBit);
        }

        // Quarry#5: the API can list one id twice; keep the finished (or further along) entry.
        [Fact]
        public void DuplicateAccountAchievementsKeepTheBestEntry()
        {
            var result = AchievementService.DeduplicateAccountAchievements(new[]
            {
                new AccountAchievement { Id = 8462, Current = 3, Done = false },
                new AccountAchievement { Id = 8462, Current = 1, Done = true },
                new AccountAchievement { Id = 8469, Current = 2, Done = false },
                new AccountAchievement { Id = 8469, Current = 5, Done = false },
            });

            Assert.Equal(2, result.Count);
            Assert.True(result[8462].Done);
            Assert.Equal(5, result[8469].Current);
        }

        // Facing north (+Y), a target due east (+X) is to the right: the arrow turns clockwise (+90°).
        // If the game's axes ever turn out mirrored, this is the convention to flip.
        [Theory]
        [InlineData(1f, 0f, 90f)]
        [InlineData(-1f, 0f, -90f)]
        [InlineData(0f, 1f, 0f)]
        public void ArrowPointsTowardTheTarget(float targetX, float targetY, float expectedDegrees)
        {
            var angle = ObjectiveGeometry.ScreenBearing(new Vector2(0, 1), new Vector2(targetX, targetY));

            Assert.Equal(expectedDegrees, MathHelper.ToDegrees(angle), 3);
        }
    }
}
