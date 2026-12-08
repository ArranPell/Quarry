using Blish_HUD;
using Blish_HUD.Controls;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;

namespace Quarry.UserInterface.Controls
{
    // Points from the player to a world position, relative to where the camera faces: straight up means
    // "ahead on screen", right means "turn right". Recomputed every frame from Mumble, so it follows the
    // camera as you turn without waiting for the 4Hz distance refresh. Positions are Blish world space
    // (X east, Y north, Z up), the same space ObjectiveGeometry.ToWorld returns.
    public class BearingArrow : Control
    {
        // Closer than this the direction flips around wildly; draw a dot meaning "you're on it".
        private const float ArrivedMetres = 3f;
        private const float Thickness = 2f;

        public Vector3? Target { get; set; }

        public Color ArrowColor { get; set; } = UiStyle.Accent;

        protected override CaptureType CapturesInput() => CaptureType.None;

        protected override void Paint(SpriteBatch spriteBatch, Rectangle bounds)
        {
            if (!this.Target.HasValue)
            {
                return;
            }

            var player = GameService.Gw2Mumble.PlayerCharacter.Position;
            var camera = GameService.Gw2Mumble.PlayerCamera.Forward;
            var toTarget = new Vector2(this.Target.Value.X - player.X, this.Target.Value.Y - player.Y);
            var facing = new Vector2(camera.X, camera.Y);

            var abs = this.AbsoluteBounds;
            var centre = new Vector2(abs.X + (abs.Width / 2f), abs.Y + (abs.Height / 2f));
            var color = this.ArrowColor * this.AbsoluteOpacity();

            if (toTarget.LengthSquared() < ArrivedMetres * ArrivedMetres || facing.LengthSquared() < 1e-6f)
            {
                DrawLine(spriteBatch, centre - new Vector2(2.5f, 0), centre + new Vector2(2.5f, 0), color, 5f);
                return;
            }

            // Signed angle from facing to target in the ground plane (counter-clockwise positive, i.e.
            // positive = target is to the left). Screen rotation is clockwise-positive, hence the minus.
            var cross = (facing.X * toTarget.Y) - (facing.Y * toTarget.X);
            var dot = Vector2.Dot(facing, toTarget);
            var screenAngle = -(float)Math.Atan2(cross, dot);

            var radius = (Math.Min(abs.Width, abs.Height) / 2f) - 1f;
            var dir = new Vector2((float)Math.Sin(screenAngle), -(float)Math.Cos(screenAngle));
            var tip = centre + (dir * radius);
            var tail = centre - (dir * radius);

            DrawLine(spriteBatch, tail, tip, color, Thickness);

            var head = radius * 0.6f;
            DrawLine(spriteBatch, tip, tip + (Rotate(-dir, 0.55f) * head), color, Thickness);
            DrawLine(spriteBatch, tip, tip + (Rotate(-dir, -0.55f) * head), color, Thickness);
        }

        private static Vector2 Rotate(Vector2 v, float radians)
        {
            var cos = (float)Math.Cos(radians);
            var sin = (float)Math.Sin(radians);
            return new Vector2((v.X * cos) - (v.Y * sin), (v.X * sin) + (v.Y * cos));
        }

        private static void DrawLine(SpriteBatch spriteBatch, Vector2 from, Vector2 to, Color color, float thickness)
        {
            var delta = to - from;
            var angle = (float)Math.Atan2(delta.Y, delta.X);
            spriteBatch.Draw(ContentService.Textures.Pixel, from, null, color, angle, new Vector2(0, 0.5f), new Vector2(delta.Length(), thickness), SpriteEffects.None, 0);
        }
    }
}
