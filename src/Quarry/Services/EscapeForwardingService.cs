using Blish_HUD;
using Blish_HUD.Controls;
using Blish_HUD.Input;
using Microsoft.Xna.Framework.Input;
using Quarry.Interfaces;
using Quarry.UserInterface.Windows;
using System;
using System.Linq;

namespace Quarry.Services
{
    public class EscapeForwardingService : IEscapeForwardingService
    {
        // Enabled only while there is a window to forward to, so Esc still reaches the game (main menu)
        // when the only thing open is a Quarry window that ignores it. While enabled, the binding blocks
        // Esc from the game the same way Blish does when it closes a window itself.
        private readonly KeyBinding escape = new KeyBinding(Keys.Escape)
        {
            BlockSequenceFromGw2 = true,
        };

        public EscapeForwardingService()
        {
            this.escape.Activated += this.Escape_Activated;
        }

        public void Update()
        {
            var shouldForward = TryGetForwardTarget(out _);

            if (this.escape.Enabled != shouldForward)
            {
                this.escape.Enabled = shouldForward;
            }
        }

        public void Dispose()
        {
            this.escape.Activated -= this.Escape_Activated;
            this.escape.Enabled = false;
        }

        private static bool IsQuarryWindow(IWindow window)
        {
            return window is AchievementTrackWindow || window is AchievementOverviewWindow || window is InspectorWindow;
        }

        // Mirrors Blish's own rule (topmost visible window, CanClose && CanCloseWithEscape), one step down:
        // only when the topmost window is a Quarry window set to ignore Esc.
        private static bool TryGetForwardTarget(out IWindow target)
        {
            target = null;

            if (!GameService.Overlay.CloseWindowOnEscape.Value)
            {
                return false;
            }

            var visibleWindows = WindowBase2.GetWindows()
                .Where(w => w.Visible)
                .OrderByDescending(WindowBase2.GetZIndex)
                .ToList();

            if (visibleWindows.Count < 2)
            {
                return false;
            }

            var top = visibleWindows[0];

            if (!IsQuarryWindow(top) || (top.CanClose && top.CanCloseWithEscape))
            {
                return false;
            }

            target = visibleWindows.Skip(1).FirstOrDefault(w => w.CanClose && w.CanCloseWithEscape);
            return target != null;
        }

        private void Escape_Activated(object sender, EventArgs e)
        {
            if (TryGetForwardTarget(out var target))
            {
                target.Hide();
            }
        }
    }
}
