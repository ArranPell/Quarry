using Blish_HUD;
using Blish_HUD.Content;
using Blish_HUD.Controls;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Quarry.Interfaces;

namespace Quarry.UserInterface.Windows
{
    // A small dialog that stays on screen until dismissed, used when a route's marker pack isn't enabled in
    // Pathing (a screen notification is too brief and easy to miss).
    public class PackHintWindow : WindowBase2
    {
        private const int WindowWidth = 420;
        private const int WindowHeight = 250;

        private static PackHintWindow current;

        private PackHintWindow(ITextureService textureService, string packName)
        {
            this.ConstructWindow(textureService.GetRefTexture("window_blank.png"), new Rectangle(0, 0, WindowWidth, WindowHeight), new Rectangle(0, 30, WindowWidth, WindowHeight - 30));
            this.Title = "Marker pack not enabled";
            this.Parent = GameService.Graphics.SpriteScreen;
            this.CanClose = true;
            this.Location = new Point((GameService.Graphics.SpriteScreen.Width - WindowWidth) / 2, (GameService.Graphics.SpriteScreen.Height - WindowHeight) / 3);

            var message = new Label
            {
                Parent = this,
                Location = new Point(20, 45),
                Width = WindowWidth - 40,
                Height = 130,
                VerticalAlignment = VerticalAlignment.Top,
                WrapText = true,
                Font = UiStyle.BodyFont,
                Text = $"These pins come from \"{packName}\", which isn't enabled in Pathing.\n\nOpen Blish's Pathing marker pack list and turn it on to see them in the world.",
            };

            UiStyle.ApplyTextPrimary(message);

            var ok = new StandardButton
            {
                Parent = this,
                Text = "OK",
                Width = 90,
                Location = new Point((WindowWidth - 90) / 2, WindowHeight - 60),
            };

            ok.Click += (s, e) => this.Hide();
        }

        public static void ShowFor(ITextureService textureService, string packName)
        {
            current?.Dispose();
            current = new PackHintWindow(textureService, packName);
            current.Show();
        }

        // Called from Module.Unload: the static would otherwise keep the window (and its textures) alive
        // past the module's lifetime.
        public static void CloseCurrent()
        {
            current?.Dispose();
            current = null;
        }

        public override void PaintBeforeChildren(SpriteBatch spriteBatch, Rectangle bounds)
        {
            WindowBodyPainter.PaintBody(spriteBatch, this, this.ContentRegion, showLeftAccent: false);
            base.PaintBeforeChildren(spriteBatch, bounds);
        }

        protected override void DisposeControl()
        {
            if (current == this)
            {
                current = null;
            }

            base.DisposeControl();
        }
    }
}
