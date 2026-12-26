using System.Linq;
using System.Numerics;
using Content.Client.Lobby;
using Content.Client.Stylesheets.Palette;
using Content.Client.UserInterface.Systems.MenuBar.Widgets;
using Content.Shared.Construction.Prototypes;
using Content.Shared.Whitelist;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Placement;
using Robust.Client.Player;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Enums;
using Robust.Shared.Prototypes;

namespace Content.Client.Construction.UI
{
    /// <summary>
    /// This class presents the Construction/Crafting UI to the client, linking the <see cref="ConstructionSystem" /> with the
    /// model. This is where the bulk of UI work is done, either calling functions in the model to change state, or collecting
    /// data out of the model to *present* to the screen though the UI framework.
    /// </summary>
    internal sealed partial class ConstructionMenuPresenter : IDisposable
    {
        [Dependency] private EntityManager _entManager = default!;
        [Dependency] private IEntitySystemManager _systemManager = default!;
        [Dependency] private IPrototypeManager _prototypeManager = default!;
        [Dependency] private IUserInterfaceManager _uiManager = default!;
        [Dependency] private IPlayerManager _playerManager = default!;
        [Dependency] private IClientPreferencesManager _preferencesManager = default!;
        [Dependency] private ILogManager _logManager = default!;

        private PlacementSystem _placementManager => _entManager.System<PlacementSystem>();

        private readonly SpriteSystem _spriteSystem;
        private readonly ISawmill _sawmill;

        private readonly IConstructionMenuView _constructionView;
        private readonly EntityWhitelistSystem _whitelistSystem;

        private ConstructionSystem? _constructionSystem;
        private ConstructionPrototype? _selected;
        private List<ConstructionPrototype> _favoritedRecipes = [];
        // map recipes to grid buttons since grid buttons can't hold metadata
        private Dictionary<ProtoId<ConstructionPrototype>, ContainerButton> _gridRecipeButtons = new();
        private string _selectedCategory = string.Empty;
        private List<RecipeHistoryRecord> _recipeHistory = [];
        /// <summary>Index of the selected recipe history record. -1 means no record is selected.</summary>
        private int _recipeHistoryIndex = -1;

        private const string FavoriteCatName = "construction-category-favorites";
        private const string ForAllCategoryName = "construction-category-all";
        /// <summary>How many recipes to remember in recipe history. After the limit is reached, older recipes past the limit will get discarded.</summary>
        private const int RecipeHistoryLimit = 50;

        private bool CraftingAvailable
        {
            get => _uiManager.GetActiveUIWidget<GameTopMenuBar>().CraftingButton.Visible;
            set
            {
                _uiManager.GetActiveUIWidget<GameTopMenuBar>().CraftingButton.Visible = value;
                if (!value)
                    _constructionView.Close();
            }
        }

        /// <summary>
        /// Does the window have focus? If the window is closed, this will always return false.
        /// </summary>
        private bool IsAtFront => _constructionView.IsOpen && _constructionView.IsAtFront();

        private bool WindowOpen
        {
            get => _constructionView.IsOpen;
            set
            {
                if (value && CraftingAvailable)
                {
                    if (_constructionView.IsOpen)
                        _constructionView.MoveToFront();
                    else
                        _constructionView.OpenCentered();

                    if (_selected != null)
                        PopulateInfo(_selected);
                }
                else
                    _constructionView.Close();
            }
        }

        /// <summary>
        /// Constructs a new instance of <see cref="ConstructionMenuPresenter" />.
        /// </summary>
        public ConstructionMenuPresenter()
        {
            // This is a lot easier than a factory
            IoCManager.InjectDependencies(this);
            _constructionView = new ConstructionMenu();
            _whitelistSystem = _entManager.System<EntityWhitelistSystem>();
            _spriteSystem = _entManager.System<SpriteSystem>();
            _sawmill = _logManager.GetSawmill("construction.ui");

            // This is required so that if we load after the system is initialized, we can bind to it immediately
            if (_systemManager.TryGetEntitySystem<ConstructionSystem>(out var constructionSystem))
                SystemBindingChanged(constructionSystem);

            if (_systemManager.TryGetEntitySystem<PlacementSystem>(out var placementSystem))
                placementSystem.PlacementChanged += OnPlacementChanged;

            _systemManager.SystemLoaded += OnSystemLoaded;
            _systemManager.SystemUnloaded += OnSystemUnloaded;

            _constructionView.OnClose +=
                () => _uiManager.GetActiveUIWidget<GameTopMenuBar>().CraftingButton.Pressed = false;
            _constructionView.ClearAllGhosts += (_, _) => _constructionSystem?.ClearAllGhosts();
            _constructionView.PopulateRecipes += OnViewPopulateRecipes;
            _constructionView.RecipeSelected +=
                ((sender, data) => OnViewRecipeSelected(sender, data?.ConstructionProto));
            _constructionView.BuildButtonToggled += (_, b) => BuildButtonToggled(b);
            _constructionView.EraseButtonToggled += (_, b) =>
            {
                if (_constructionSystem is null)
                    return;
                if (b)
                    _placementManager.Clear();
                _placementManager.ToggleEraserHijacked(new ConstructionPlacementHijack(null));
                _constructionView.EraseButtonPressed = b;
            };

            _constructionView.RecipeFavorited += (_, _) => OnViewFavoriteRecipe();

            _constructionView.PreviousRecipeInHistoryButtonPressed +=
                (sender, args) => TrySelectRecipeFromHistory(_recipeHistoryIndex - 1);
            _constructionView.NextRecipeInHistoryButtonPressed +=
                (sender, args) => TrySelectRecipeFromHistory(_recipeHistoryIndex + 1);

            SetFavorites(_preferencesManager.Preferences?.ConstructionFavorites ?? []);
            OnViewPopulateRecipes(_constructionView, (string.Empty, string.Empty));
        }

        public void OnHudCraftingButtonToggled(BaseButton.ButtonToggledEventArgs args)
        {
            WindowOpen = args.Pressed;
        }

        private void OnPlacementChanged(object? sender, EventArgs e)
        {
            _constructionView.ResetPlacement();
        }

        private void OnViewPopulateRecipes(object? sender, (string search, string catagory) args)
        {
            if (_constructionSystem is null)
                return;

            var actualRecipes = GetAndSortRecipes(args);

            var recipesList = _constructionView.ListViewRecipes;
            var recipesGrid = _constructionView.GridViewRecipes;
            recipesGrid.RemoveAllChildren();
            _gridRecipeButtons.Clear();

            _constructionView.GridViewRecipesScrollContainer.Visible = _constructionView.GridViewButtonPressed;
            _constructionView.ListViewRecipes.Visible = !_constructionView.GridViewButtonPressed;

            if (_constructionView.GridViewButtonPressed)
            {
                recipesList.PopulateList([]);
                PopulateGridView(recipesGrid, actualRecipes);
            }
            else
            {
                recipesList.PopulateList(actualRecipes);
            }
        }

        private List<ConstructionMenu.ConstructionMenuListData> GetAndSortRecipes((string, string) args)
        {
            var recipes = new List<ConstructionMenu.ConstructionMenuListData>();

            var (search, category) = args;
            var isEmptyCategory = string.IsNullOrEmpty(category) || category == ForAllCategoryName;
            _selectedCategory = isEmptyCategory ? string.Empty : category;

            foreach (var recipe in _prototypeManager.EnumeratePrototypes<ConstructionPrototype>())
            {
                if (recipe.Hide)
                    continue;

                if (_playerManager.LocalSession == null
                    || _playerManager.LocalEntity == null
                    || _whitelistSystem.IsWhitelistFail(recipe.EntityWhitelist, _playerManager.LocalEntity.Value))
                    continue;

                if (!string.IsNullOrEmpty(search) && (recipe.Name is { } name &&
                                                      !name.Contains(search.Trim(),
                                                          StringComparison.InvariantCultureIgnoreCase)))
                    continue;

                if (!isEmptyCategory)
                {
                    if ((category != FavoriteCatName || !_favoritedRecipes.Contains(recipe)) &&
                        recipe.Category != category)
                        continue;
                }

                if (!_constructionSystem!.TryGetRecipePrototype(recipe.ID, out var targetProtoId))
                {
                    _sawmill.Error("Cannot find the target prototype in the recipe cache with the id \"{0}\" of {1}.",
                        recipe.ID,
                        nameof(ConstructionPrototype));
                    continue;
                }

                if (!_prototypeManager.TryIndex(targetProtoId, out EntityPrototype? proto))
                    continue;

                recipes.Add(new(recipe, proto));
            }

            recipes.Sort(
                (a, b) => string.Compare(a.ConstructionProto.Name, b.ConstructionProto.Name, StringComparison.InvariantCulture));

            return recipes;
        }

        private void PopulateInfo(ConstructionPrototype? prototype)
        {
            if (_constructionSystem is null)
                return;

            _constructionView.ClearRecipeInfo();

            if (prototype is null)
                return;

            if (!_constructionSystem.TryGetRecipePrototype(prototype.ID, out var targetProtoId))
                return;

            if (!_prototypeManager.TryIndex(targetProtoId, out EntityPrototype? proto))
                return;

            _constructionView.SetRecipeInfo(
                prototype.Name!,
                prototype.Description!,
                proto,
                prototype.Type != ConstructionType.Item,
                !_favoritedRecipes.Contains(prototype));

            var stepList = _constructionView.RecipeStepList;
            GenerateStepList(prototype, stepList);
        }

        private void GenerateStepList(ConstructionPrototype prototype, ItemList stepList)
        {
            if (_constructionSystem?.GetGuide(prototype) is not { } guide)
                return;

            foreach (var entry in guide.Entries)
            {
                if (entry.Empty())
                    continue;

                var text = entry.Arguments != null
                    ? Loc.GetString(entry.Localization, entry.Arguments)
                    : Loc.GetString(entry.Localization);

                if (entry.EntryNumber is { } number)
                {
                    text = Loc.GetString("construction-presenter-step-wrapper",
                        ("step-number", number),
                        ("text", text));
                }

                // The padding needs to be applied regardless of text length... (See PadLeft documentation)
                text = text.PadLeft(text.Length + entry.Padding);

                var icon = entry.Icon != null ? _spriteSystem.Frame0(entry.Icon) : Texture.Transparent;
                stepList.AddItem(text, icon, false);
            }
        }

        private void BuildButtonToggled(bool pressed)
        {
            if (pressed)
            {
                if (_selected == null)
                    return;

                // not bound to a construction system
                if (_constructionSystem is null)
                {
                    _constructionView.BuildButtonPressed = false;
                    return;
                }

                if (_selected.Type == ConstructionType.Item)
                {
                    _constructionSystem.TryStartItemConstruction(_selected.ID);
                    _constructionView.BuildButtonPressed = false;
                    return;
                }

                _placementManager.BeginPlacing(new PlacementInformation
                    {
                        IsTile = false,
                        PlacementOption = _selected.PlacementMode
                    },
                    new ConstructionPlacementHijack(_selected));

                UpdateGhostPlacement();
            }
            else
                _placementManager.Clear();

            _constructionView.BuildButtonPressed = pressed;
        }

        private void OnViewRecipeSelected(object? sender, ConstructionPrototype? constructionProto, bool appendToHistory = true)
        {
            if (constructionProto is null)
            {
                _selected = null;
                _constructionView.ClearRecipeInfo();
                return;
            }

            _selected = constructionProto;
            if (appendToHistory)
            {
                AppendToRecipeHistory(_selected, _constructionView.OptionCategories.SelectedId);
            }

            if (_placementManager is { IsActive: true, Eraser: false })
                UpdateGhostPlacement();

            PopulateInfo(_selected);
        }

        #region View mode: Grid

        private void PopulateGridView(GridContainer recipesGrid,
            IEnumerable<ConstructionMenu.ConstructionMenuListData> actualRecipes)
        {
            foreach (var recipe in actualRecipes)
            {
                var protoView = new EntityPrototypeView()
                {
                    Scale = new Vector2(1.2f),
                };
                protoView.SetPrototype(recipe.EntityProto);

                var itemButton = new ContainerButton()
                {
                    VerticalAlignment = Control.VAlignment.Center,
                    Name = recipe.ConstructionProto.Name,
                    ToolTip = recipe.ConstructionProto.Name,
                    ToggleMode = true,
                    Children = { protoView },
                };

                var itemButtonPanelContainer = new PanelContainer
                {
                    PanelOverride = new StyleBoxFlat(Palettes.Navy.Element),
                    Children = { itemButton },
                };

                itemButton.OnToggled += _ =>
                    OnGridViewButtonToggled(recipe.ConstructionProto, itemButton);

                recipesGrid.AddChild(itemButtonPanelContainer);
                _gridRecipeButtons[recipe.ConstructionProto.ID] = itemButton;
                var isCurrentButtonSelected = _selected == recipe.ConstructionProto;
                itemButton.Pressed = isCurrentButtonSelected;
                _constructionView.UpdateGridViewButtonStyle(itemButton, isCurrentButtonSelected);
            }
        }

        /// <summary>
        /// Handles grid view button toggle.
        /// </summary>
        private void OnGridViewButtonToggled(ConstructionPrototype constructionProto, ContainerButton button)
        {
            ContainerButton? previousButton = null;
            if (_selected != null)
            {
                _gridRecipeButtons.TryGetValue(_selected, out previousButton);
            }

            _constructionView.TrySelectGridViewButton(button, previousButton);
            OnViewRecipeSelected(this, constructionProto);
        }

        #endregion

        #region Categories

        private void PopulateCategories(string? selectCategory = null)
        {
            var uniqueCategories = new HashSet<string>();

            foreach (var prototype in _prototypeManager.EnumeratePrototypes<ConstructionPrototype>())
            {
                var category = prototype.Category;

                if (!string.IsNullOrEmpty(category))
                    uniqueCategories.Add(category);
            }

            var isFavorites = _favoritedRecipes.Count > 0;
            var categoriesArray = new string[isFavorites ? uniqueCategories.Count + 2 : uniqueCategories.Count + 1];

            // hard-coded to show all recipes
            var idx = 0;
            categoriesArray[idx++] = ForAllCategoryName;

            // hard-coded to show favorites if it need
            if (isFavorites)
            {
                categoriesArray[idx++] = FavoriteCatName;
            }

            var sortedProtoCategories = uniqueCategories.OrderBy(Loc.GetString);

            foreach (var cat in sortedProtoCategories)
            {
                categoriesArray[idx++] = cat;
            }

            _constructionView.OptionCategories.Clear();

            for (var i = 0; i < categoriesArray.Length; i++)
            {
                _constructionView.OptionCategories.AddItem(Loc.GetString(categoriesArray[i]), i);

                if (!string.IsNullOrEmpty(selectCategory) && selectCategory == categoriesArray[i])
                    _constructionView.OptionCategories.SelectId(i);
            }

            _constructionView.Categories = categoriesArray;

            // keep category indices in recipe history aligned to categories
            for (var i = 0; i < _recipeHistory.Count; i++)
            {
                var entry = _recipeHistory[i];

                // category index = category display ID, see "OptionCategories.AddItem" above.
                if (entry.CategoryId == 0)
                {
                    // 0 = "all" category. these should remain as is.
                    continue;
                }

                var newCategoryDisplayId = Array.IndexOf(categoriesArray, entry.Category);
                if (newCategoryDisplayId == -1)
                {
                    // set to "all" if category wasn't found
                    newCategoryDisplayId = 0;
                }

                if (newCategoryDisplayId != entry.CategoryId)
                {
                    entry.CategoryId = newCategoryDisplayId;
                    _recipeHistory[i] = entry;
                }
            }
        }

        #endregion

        #region Recipe history

        /// <summary>
        /// Adds recipe to recipe history.
        ///
        /// If the recipe is duplicate of previous recipe in the history, it will be ignored.
        /// If there are recipes that follow, they will be discarded.
        /// </summary>
        private void AppendToRecipeHistory(ConstructionPrototype constructionProto, int categoryId)
        {
            var previous = _recipeHistory.ElementAtOrDefault(_recipeHistoryIndex);

            // check if previous is the same as current
            if (previous != default && previous.ConstructionProtoId.Id == constructionProto.ID)
            {
                return;
            }

            // discard recipes that follow, if any
            if (_recipeHistory.Count > _recipeHistoryIndex + 1)
            {
                var removeFromIdx = _recipeHistoryIndex + 1;
                var numElementsToRemove = _recipeHistory.Count - (removeFromIdx + 1) + 1;
                _recipeHistory.RemoveRange(removeFromIdx, numElementsToRemove);
            }

            _recipeHistory.Add(new RecipeHistoryRecord()
            {
                ConstructionProtoId = constructionProto,
                Category = constructionProto.Category,
                CategoryId = categoryId
            });
            _recipeHistoryIndex++;

            if (RecipeHistoryLimit > 0 && _recipeHistory.Count > RecipeHistoryLimit)
            {
                _recipeHistory.RemoveAt(0);
                _recipeHistoryIndex--;
                ClampRecipeHistoryIndex();
            }

            SyncRecipeHistoryButtons();
        }

        /// <summary>
        /// Attempts to select recipe from history with specified index. The index is clamped first to be within history bounds.
        /// </summary>
        private void TrySelectRecipeFromHistory(int historyIndex)
        {
            _recipeHistoryIndex = historyIndex;
            if (ClampRecipeHistoryIndex() < 0)
            {
                return;
            }

            var record = _recipeHistory[_recipeHistoryIndex];
            TrySelectRecipeFromHistory(record);
        }

        /// <summary>
        /// Attempts to select recipe from history using a history entry.
        /// </summary>
        private void TrySelectRecipeFromHistory(RecipeHistoryRecord record)
        {
            if(!_prototypeManager.TryIndex(record.ConstructionProtoId, out var constructionProto))
                return;

            _constructionView.TrySelectCategory(record.CategoryId);

            var isGridView = _constructionView.GridViewButtonPressed;
            if (isGridView)
            {
                if (_gridRecipeButtons.TryGetValue(constructionProto.ID, out var button))
                {
                    // use the press handler here it does exactly what we want.
                    OnGridViewButtonToggled(constructionProto, button);
                }
            }
            else
            {
                _constructionView.TrySelectListViewButton(constructionProto.ID);
            }

            OnViewRecipeSelected(this, constructionProto, appendToHistory:false);
            SyncRecipeHistoryButtons();
        }

        /// <summary>
        /// Toggle recipe history buttons based to recipy history state.
        /// </summary>
        private void SyncRecipeHistoryButtons()
        {
            if (ClampRecipeHistoryIndex() < 0)
            {
                _constructionView.TogglePreviousRecipeButton(false);
                _constructionView.ToggleNextRecipeButton(false);
                return;
            }

            _constructionView.TogglePreviousRecipeButton(_recipeHistoryIndex > 0);
            _constructionView.ToggleNextRecipeButton(_recipeHistoryIndex < _recipeHistory.Count - 1);
        }

        /// <summary>
        /// Clamps recipe history index to bounds of the recipes history list and writes it.
        /// If there are no history entries, the index is set to -1.
        /// </summary>
        ///  <returns>Resulting index.</returns>
        private int ClampRecipeHistoryIndex()
        {
            switch (_recipeHistory.Count)
            {
                case 0:
                    _recipeHistoryIndex = -1;
                    break;
                case >0:
                    _recipeHistoryIndex = int.Clamp(_recipeHistoryIndex, 0, _recipeHistory.Count - 1);
                    break;
            }

            return _recipeHistoryIndex;
        }

        #endregion

        #region Ghosts

        private void UpdateGhostPlacement()
        {
            if (_selected == null)
                return;

            if (_selected.Type != ConstructionType.Structure)
            {
                _placementManager.Clear();
                return;
            }

            var constructSystem = _systemManager.GetEntitySystem<ConstructionSystem>();

            _placementManager.BeginPlacing(new PlacementInformation()
                {
                    IsTile = false,
                    PlacementOption = _selected.PlacementMode,
                },
                new ConstructionPlacementHijack(_selected));

            _constructionView.BuildButtonPressed = true;
        }

        #endregion

        #region Favorites

        private void OnViewFavoriteRecipe()
        {
            if (_selected is null)
                return;

            if (!_favoritedRecipes.Remove(_selected))
                _favoritedRecipes.Add(_selected);

            if (_selectedCategory == FavoriteCatName)
            {
                OnViewPopulateRecipes(_constructionView,
                    _favoritedRecipes.Count > 0 ? (string.Empty, FavoriteCatName) : (string.Empty, string.Empty));
            }

            var newFavorites = new List<ProtoId<ConstructionPrototype>>(_favoritedRecipes.Count);
            foreach (var recipe in _favoritedRecipes)
                newFavorites.Add(recipe.ID);

            _preferencesManager.UpdateConstructionFavorites(newFavorites);
            PopulateInfo(_selected);
            PopulateCategories(_selectedCategory);
        }

        public void SetFavorites(IReadOnlyList<ProtoId<ConstructionPrototype>> favorites)
        {
            _favoritedRecipes.Clear();

            foreach (var id in favorites)
            {
                if (_prototypeManager.TryIndex(id, out ConstructionPrototype? recipe))
                    _favoritedRecipes.Add(recipe);
            }

            if (_selectedCategory == FavoriteCatName)
            {
                OnViewPopulateRecipes(_constructionView,
                    _favoritedRecipes.Count > 0 ? (string.Empty, FavoriteCatName) : (string.Empty, string.Empty));
            }

            PopulateCategories(_selectedCategory);
        }

        #endregion

        /// <inheritdoc />
        public void Dispose()
        {
            _constructionView.Dispose();

            SystemBindingChanged(null);
            _systemManager.SystemLoaded -= OnSystemLoaded;
            _systemManager.SystemUnloaded -= OnSystemUnloaded;

            if (_systemManager.TryGetEntitySystem<PlacementSystem>(out var placementSystem))
                placementSystem.PlacementChanged -= OnPlacementChanged;
        }

        private void OnSystemLoaded(object? sender, SystemChangedArgs args)
        {
            if (args.System is ConstructionSystem system)
                SystemBindingChanged(system);
            else if (args.System is PlacementSystem placementSystem)
                placementSystem.PlacementChanged += OnPlacementChanged;
        }

        private void OnSystemUnloaded(object? sender, SystemChangedArgs args)
        {
            if (args.System is ConstructionSystem)
                SystemBindingChanged(null);
            else if (args.System is PlacementSystem placementSystem)
                placementSystem.PlacementChanged -= OnPlacementChanged;
        }

        private void SystemBindingChanged(ConstructionSystem? newSystem)
        {
            if (newSystem is null)
            {
                if (_constructionSystem is null)
                    return;

                UnbindFromSystem();
            }
            else
            {
                if (_constructionSystem is null)
                {
                    BindToSystem(newSystem);
                    return;
                }

                UnbindFromSystem();
                BindToSystem(newSystem);
            }
        }

        private void BindToSystem(ConstructionSystem system)
        {
            _constructionSystem = system;

            OnViewPopulateRecipes(_constructionView, (string.Empty, string.Empty));

            system.ToggleCraftingWindow += SystemOnToggleMenu;
            system.FlipConstructionPrototype += SystemFlipConstructionPrototype;
            system.CraftingAvailabilityChanged += SystemCraftingAvailabilityChanged;
            system.ConstructionGuideAvailable += SystemGuideAvailable;
            if (_uiManager.GetActiveUIWidgetOrNull<GameTopMenuBar>() != null)
            {
                CraftingAvailable = system.CraftingEnabled;
            }
        }

        private void UnbindFromSystem()
        {
            var system = _constructionSystem;

            if (system is null)
                throw new InvalidOperationException();

            system.ToggleCraftingWindow -= SystemOnToggleMenu;
            system.FlipConstructionPrototype -= SystemFlipConstructionPrototype;
            system.CraftingAvailabilityChanged -= SystemCraftingAvailabilityChanged;
            system.ConstructionGuideAvailable -= SystemGuideAvailable;
            _constructionSystem = null;
        }

        private void SystemCraftingAvailabilityChanged(object? sender, CraftingAvailabilityChangedArgs e)
        {
            if (_uiManager.ActiveScreen == null)
                return;
            CraftingAvailable = e.Available;
        }

        private void SystemOnToggleMenu(object? sender, EventArgs eventArgs)
        {
            if (!CraftingAvailable)
                return;

            if (WindowOpen)
            {
                if (IsAtFront)
                {
                    WindowOpen = false;
                    _uiManager.GetActiveUIWidget<GameTopMenuBar>()
                        .CraftingButton.SetClickPressed(false); // This does not call CraftingButtonToggled
                }
                else
                    _constructionView.MoveToFront();
            }
            else
            {
                WindowOpen = true;
                _uiManager.GetActiveUIWidget<GameTopMenuBar>()
                    .CraftingButton.SetClickPressed(true); // This does not call CraftingButtonToggled
            }
        }

        private void SystemFlipConstructionPrototype(object? sender, EventArgs eventArgs)
        {
            if (!_placementManager.IsActive || _placementManager.Eraser)
            {
                return;
            }

            if (_selected == null || _selected.Mirror == null)
            {
                return;
            }

            _selected = _prototypeManager.Index<ConstructionPrototype>(_selected.Mirror);
            UpdateGhostPlacement();
        }

        private void SystemGuideAvailable(object? sender, string e)
        {
            if (!CraftingAvailable)
                return;

            if (!WindowOpen)
                return;

            if (_selected == null)
                return;

            PopulateInfo(_selected);
        }
    }
}

/// <summary>
/// Represents a construction menu recipe history entry.
/// </summary>
internal struct RecipeHistoryRecord : IEquatable<RecipeHistoryRecord>
{
    public ProtoId<ConstructionPrototype> ConstructionProtoId;

    /// <summary>
    /// An ID to uniquely indentify category without relying on its label.
    /// </summary>
    public int CategoryId;
    public string Category;

    public bool Equals(RecipeHistoryRecord other)
    {
        return this == other;
    }

    public override bool Equals(object? obj)
    {
        return obj is RecipeHistoryRecord other && Equals(other);
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(ConstructionProtoId.GetHashCode(), CategoryId.GetHashCode());
    }
    public static bool operator == (RecipeHistoryRecord left, RecipeHistoryRecord right)
    {
        return left.ConstructionProtoId.Equals(right.ConstructionProtoId)
            &&  left.CategoryId == right.CategoryId;
    }

    public static bool operator != (RecipeHistoryRecord left, RecipeHistoryRecord right)
    {
        return !left.ConstructionProtoId.Equals(right.ConstructionProtoId);
    }
}
