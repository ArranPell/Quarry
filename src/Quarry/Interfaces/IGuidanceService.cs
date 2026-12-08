using Microsoft.Xna.Framework;
using Quarry.Models;
using System;

namespace Quarry.Interfaces
{
    // What the player is being guided to right now: a focused achievement (optionally one step of it),
    // or failing that the nearest remaining objective across the Target List. Shared by the Target List
    // strip, the Inspector and the on-screen arrow so they all agree.
    public interface IGuidanceService
    {
        int? FocusAchievementId { get; }

        int? FocusBit { get; }

        // Null when nothing tracked (or focused) has anything left on this map.
        GuideTarget Current { get; }

        // Raised on the main thread whenever Current or the focus changes.
        event Action Changed;

        void Focus(int achievementId, int? bit = null);

        void ClearFocus();

        // Steps the focus through tracked achievements that have something on this map, then off.
        void FocusNext();

        // Ticks the step you've arrived at as done (manual tick, until the API confirms it).
        void TickArrived();

        void Invalidate();

        void Update(GameTime gameTime);
    }
}
