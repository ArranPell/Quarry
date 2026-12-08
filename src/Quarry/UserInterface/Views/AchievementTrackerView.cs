using Quarry.Services.Factories;
using Quarry.Services;
using Blish_HUD;
using Blish_HUD.Controls;
using Blish_HUD.Graphics.UI;
using Quarry.WikiData.Achievement;
using Gw2Sharp.WebApi.V2.Models;
using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Quarry.UserInterface.Views
{

    public class AchievementTrackerView : View
    {
        private readonly SemaphoreSlim searchSemaphore = new SemaphoreSlim(1, 1);

        private readonly AchievementItemOverviewFactory achievementItemOverviewFactory;
        private readonly AchievementService achievementService;
        private readonly TextureService textureService;
        private readonly Action openTrackedWindow;
        private readonly IDictionary<MenuItem, AchievementCategory> menuItemCategories;
        private Menu menu;
        private ViewContainer selectedMenuItemView;
        private Container buildPanel;
        private EventHandler<ResizedEventArgs> buildPanelResizedHandler;

        private Task delayTask;
        private CancellationTokenSource delayCancellationToken;
        private TextBox searchBar;
        private Action apiAchievementsLoadedHandler;

        public AchievementTrackerView(
            AchievementItemOverviewFactory achievementItemOverviewFactory,
            AchievementService achievementService,
            TextureService textureService,
            Action openTrackedWindow)
        {
            this.achievementItemOverviewFactory = achievementItemOverviewFactory;
            this.achievementService = achievementService;
            this.textureService = textureService;
            this.openTrackedWindow = openTrackedWindow;
            this.menuItemCategories = new Dictionary<MenuItem, AchievementCategory>();
        }

        protected override void Build(Container buildPanel)
        {
            const int trackedWindowButtonWidth = 110;
            // A bit wider than Blish's standard menu, and the menu itself stops short of the panel's
            // scrollbar, which otherwise draws over the end of every name.
            const int scrollbarAllowance = 16;
            var menuWidth = Panel.MenuStandard.Size.X + 30;

            this.searchBar = new TextBox()
            {
                PlaceholderText = "Search...",
                Width = menuWidth - trackedWindowButtonWidth - 5,
                Parent = buildPanel,
            };

            this.searchBar.TextChanged += this.SearchBar_TextChanged;

            var trackedWindowButton = new StandardButton()
            {
                Text = "Target List",
                Width = trackedWindowButtonWidth,
                Height = this.searchBar.Height,
                Location = new Point(this.searchBar.Width + 5, 0),
                Parent = buildPanel,
            };

            trackedWindowButton.Click += (s, e) => this.openTrackedWindow();

            var menuPanel = new Panel()
            {
                Title = "Achievements",
                ShowBorder = true,
                Width = menuWidth,
                Height = buildPanel.ContentRegion.Height - this.searchBar.Height - 10,
                Location = new Point(0, this.searchBar.Height + 10),
                Parent = buildPanel,
                CanScroll = true,
            };

            this.menu = new Menu()
            {
                Size = new Point(menuPanel.ContentRegion.Width - scrollbarAllowance, menuPanel.ContentRegion.Height),
                MenuItemHeight = 40,
                CanSelect = true,
                Parent = menuPanel,
            };

            this.selectedMenuItemView = new ViewContainer()
            {
                FadeView = true,
                Parent = buildPanel,
                Size = new Point(buildPanel.ContentRegion.Width - menuPanel.Width, menuPanel.Height),
                Location = new Point(menuPanel.Width, 0),
            };

            var apiErrorLabel = new Label()
            {
                Text = "Waiting for the Guild Wars 2 API. Quarry keeps retrying on its own; the log has details.",
                Parent = buildPanel,
                Font = GameService.Content.DefaultFont18,
                AutoSizeHeight = true,
                Width = 250,
                WrapText = true,
                TextColor = Microsoft.Xna.Framework.Color.Red,
            };

            apiErrorLabel.Visible = false;

            // Sized once at build, these stayed put when the window was resized (menu scrollbar and
            // card area stuck at the old size). Re-fit them to the panel on every resize.
            void Layout()
            {
                var region = buildPanel.ContentRegion;
                menuPanel.Height = Math.Max(region.Height - this.searchBar.Height - 10, 100);
                this.menu.Width = menuPanel.ContentRegion.Width - scrollbarAllowance;
                this.selectedMenuItemView.Size = new Point(Math.Max(region.Width - menuPanel.Width, 100), menuPanel.Height + this.searchBar.Height + 10);
                apiErrorLabel.Location = new Point(((this.selectedMenuItemView.Width - apiErrorLabel.Width) / 2) + this.selectedMenuItemView.Location.X, ((this.selectedMenuItemView.Height - apiErrorLabel.Height) / 2) + this.selectedMenuItemView.Location.Y);
            }

            Layout();
            this.buildPanelResizedHandler = (s, e) => Layout();
            this.buildPanel = buildPanel;
            buildPanel.Resized += this.buildPanelResizedHandler;

            if (this.achievementService.AchievementGroups is null || this.achievementService.AchievementCategories is null)
            {
                this.apiAchievementsLoadedHandler = () =>
                {
                    // Fires on the API background thread; InitializeAchievementElements builds ~355
                    // MenuItems, so marshal to the main thread before touching any controls.
                    // Can fire twice: once from the on-disk categories during an API outage, again when
                    // the live fetch lands. Build the menu once; later fires only drop the search cache
                    // so achievements added from the API since then are searchable.
                    GameService.Overlay.QueueMainThreadUpdate(gameTime =>
                    {
                        if (this.categories != null)
                        {
                            this.achievementCache = null;
                            return;
                        }

                        apiErrorLabel.Visible = false;
                        this.searchBar.Enabled = true;
                        this.InitializeAchievementElements();
                    });
                };

                this.achievementService.ApiAchievementsLoaded += this.apiAchievementsLoadedHandler;

                this.searchBar.Enabled = false;
                apiErrorLabel.Visible = true;
            }
            else
            {
                this.InitializeAchievementElements();
            }
        }

        protected override void Unload()
        {
            if (this.buildPanel != null)
            {
                this.buildPanel.Resized -= this.buildPanelResizedHandler;
            }

            if (this.apiAchievementsLoadedHandler != null)
            {
                this.achievementService.ApiAchievementsLoaded -= this.apiAchievementsLoadedHandler;
            }

            this.delayCancellationToken?.Cancel();
            this.delayCancellationToken?.Dispose();
            this.searchSemaphore.Dispose();

            base.Unload();
        }

        private void InitializeAchievementElements()
        {
            this.categories = this.achievementService.AchievementCategories.ToDictionary(x => x.Id, y => y);
            foreach (var group in this.achievementService.AchievementGroups.OrderBy(x => x.Order))
            {
                var menuItem = this.menu.AddMenuItem(group.Name);
                foreach (var category in group.Categories.Select(x => this.categories[x]).OrderBy(x => x.Order))
                {
                    var innerMenuItem = new MenuItem(category.Name, this.textureService.GetTexture(category.Icon))
                    {
                        Parent = menuItem,
                        BasicTooltipText = category.Name,
                    };

                    innerMenuItem.ItemSelected += (sender, e) =>
                    {
                        var menuItemCategory = this.menuItemCategories[(MenuItem)sender];
                        var achievements = this.GetCategoryAchievements(menuItemCategory);
                        this.selectedMenuItemView.Clear();
                        this.selectedMenuItemView.Show(
                            this.achievementItemOverviewFactory.Create(
                                achievements.Select(x => (menuItemCategory, x)),
                                menuItemCategory.Name));
                    };

                    this.menuItemCategories.Add(innerMenuItem, category);

                }
            }
        }

        private void SearchBar_TextChanged(object sender, System.EventArgs e)
        {
            if (!this.searchBar.Enabled)
            {
                return;
            }

            if (this.delayTask != null)
            {
                this.delayCancellationToken.Cancel();
                this.delayCancellationToken.Dispose();
                this.delayTask = null;
                this.delayCancellationToken = null;
            }

            // Phase 56 (review item 5): read the TextBox here, on the main thread, rather than from the
            // worker the search runs on.
            var searchText = this.searchBar.Text;

            this.delayCancellationToken = new CancellationTokenSource();
            this.delayTask = Task.Run(() => this.DelaySeach(searchText, this.delayCancellationToken.Token), this.delayCancellationToken.Token);
        }

        private async Task DelaySeach(string searchText, CancellationToken cancellationToken)
        {
            try
            {
                await Task.Delay(300, cancellationToken);
                await this.SearchAsync(searchText, cancellationToken);
            }
            catch (OperationCanceledException) { }
        }

        // Wiki-data order (what the category view has always shown), via a set instead of a list scan.
        private List<AchievementTableEntry> GetCategoryAchievements(AchievementCategory category)
        {
            var ids = new HashSet<int>(category.Achievements);
            return this.achievementService.Achievements.Where(x => ids.Contains(x.Id)).ToList();
        }

        private Dictionary<AchievementCategory, IEnumerable<AchievementTableEntry>> achievementCache;
        private Dictionary<int, AchievementCategory> categories;

        private async Task SearchAsync(string searchText, CancellationToken cancellationToken = default)
        {
            await this.searchSemaphore.WaitAsync(cancellationToken);
            try
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (string.IsNullOrWhiteSpace(searchText))
                {
                    GameService.Overlay.QueueMainThreadUpdate(gameTime =>
                    {
                        if (!cancellationToken.IsCancellationRequested)
                        {
                            this.selectedMenuItemView.Clear();
                        }
                    });
                    return;
                }

                if (this.achievementCache is null)
                {
                    // Materialized once: the lazy Where used to re-run a list Contains per achievement
                    // for every category on every keystroke. Search is only enabled after
                    // ApiAchievementsLoaded, so the API-only entries are already in Achievements here.
                    var achievements = new Dictionary<AchievementCategory, IEnumerable<AchievementTableEntry>>();

                    foreach (var item in this.categories.Values)
                    {
                        if (item.Achievements.Count > 0)
                        {
                            achievements[item] = this.GetCategoryAchievements(item);
                        }
                    }

                    this.achievementCache = achievements;
                }

                var searchedAchievements = new List<(AchievementCategory, AchievementTableEntry)>();
                var needle = searchText.Trim();

                foreach (var item in this.achievementCache)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    foreach (var categoryAchievement in item.Value.Where(x => x.Name.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0))
                    {
                        searchedAchievements.Add((item.Key, categoryAchievement));
                    }
                }

                // Phase 56 (review item 5): the filtering above is fine on the worker; showing the view
                // builds a Dropdown, a CardGrid and every card, which is main-thread work -- same hop the
                // ApiAchievementsLoaded handler in Build already makes.
                GameService.Overlay.QueueMainThreadUpdate(gameTime =>
                {
                    if (cancellationToken.IsCancellationRequested)
                    {
                        return;
                    }

                    this.selectedMenuItemView.Clear();
                    this.selectedMenuItemView.Show(this.achievementItemOverviewFactory.Create(searchedAchievements, searchText));
                });
            }
            finally
            {
                _ = this.searchSemaphore.Release();
            }
        }
    }
}
