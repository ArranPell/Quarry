using Blish_HUD;
using Blish_HUD.Controls;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Quarry.Interfaces;
using Quarry.Models;

namespace Quarry.UserInterface.Controls
{
    // A compass under the crosshair: arrow, distance and the objective's name, so you can keep your
    // eyes on the game instead of the Target List. Never takes mouse input -- it sits over the play area.
    public class ScreenGuide : Control
    {
        private const int GuideWidth = 320;
        private const int GuideHeight = 96;
        private const float ArrowRadius = 18f;

        private readonly IGuidanceService guidanceService;

        public ScreenGuide(IGuidanceService guidanceService)
        {
            this.guidanceService = guidanceService;
            this.Size = new Point(GuideWidth, GuideHeight);
            this.Parent = GameService.Graphics.SpriteScreen;
            this.ZIndex = -10;
        }

        public ScreenArrowMode Mode { get; set; } = ScreenArrowMode.WhenGuiding;

        protected override CaptureType CapturesInput() => CaptureType.None;

        public override void DoUpdate(GameTime gameTime)
        {
            base.DoUpdate(gameTime);

            var screen = GameService.Graphics.SpriteScreen.Size;
            this.Location = new Point((screen.X - GuideWidth) / 2, (int)(screen.Y * 0.62f));

            var guide = this.guidanceService.Current;
            var wanted = this.Mode == ScreenArrowMode.Always || (this.Mode == ScreenArrowMode.WhenGuiding && guide != null && guide.Focused);
            var inGame = GameService.GameIntegration.Gw2Instance.IsInGame && !GameService.Gw2Mumble.UI.IsMapOpen;
            this.Visible = wanted && inGame && guide != null;
        }

        protected override void Paint(SpriteBatch spriteBatch, Rectangle bounds)
        {
            var guide = this.guidanceService.Current;

            if (guide is null)
            {
                return;
            }

            var objective = guide.Objective;
            var abs = this.AbsoluteBounds;
            var color = (guide.Arrived ? UiStyle.NearDone : guide.Focused ? UiStyle.NearDone : UiStyle.Accent) * this.AbsoluteOpacity();
            var centre = new Vector2(abs.X + (abs.Width / 2f), abs.Y + ArrowRadius + 2);

            BearingArrow.DrawArrow(spriteBatch, centre, ArrowRadius, objective.Position, color, 3f);

            var player = GameService.Gw2Mumble.PlayerCharacter.Position;
            var distance = guide.Arrived
                ? (objective.Row >= 0 ? "You're there. Tick it from the Target List or your keybind." : "You're there.")
                : $"{(objective.GroundDistanceOnly ? "~" : string.Empty)}{objective.DistanceMetres:F0} m{objective.HeightHint(player)}";

            var y = (int)(ArrowRadius * 2) + 6;
            spriteBatch.DrawStringOnCtrl(this, distance, UiStyle.SectionFont, new Rectangle(0, y, GuideWidth, 18), color, false, true, 1, HorizontalAlignment.Center, VerticalAlignment.Top);
            spriteBatch.DrawStringOnCtrl(this, objective.Name, UiStyle.BodyFont, new Rectangle(0, y + 18, GuideWidth, 18), UiStyle.TextPrimary * this.AbsoluteOpacity(), false, true, 1, HorizontalAlignment.Center, VerticalAlignment.Top);

            if (!guide.Arrived && guide.Waypoint != null && guide.Waypoint.WorthTaking)
            {
                var saves = guide.Waypoint.MetresOnFoot - guide.Waypoint.MetresFromObjective;
                spriteBatch.DrawStringOnCtrl(this, $"Waypoint saves ~{saves:F0} m (copy from the Target List)", UiStyle.BodyFont, new Rectangle(0, y + 36, GuideWidth, 18), UiStyle.TextSecondary * this.AbsoluteOpacity(), false, true, 1, HorizontalAlignment.Center, VerticalAlignment.Top);
            }
        }
    }
}
