// #Misfits Add - UI controller for the Persistent Tile Spawn Window.
// Manages the tile list, search filtering, and wires up placement via
// PersistentTileSpawnHijack so tile placements go through our persistence system.
using System;
using System.Collections.Generic;
using System.Linq;
using Robust.Client.Graphics;
using Robust.Client.Placement;
using Robust.Client.Placement.Modes;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controllers;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.GameObjects;
using Robust.Shared.Graphics;
using Robust.Shared.Enums;
using Robust.Shared.IoC;
using Robust.Shared.Localization;
using Robust.Shared.Map;
using static Robust.Client.UserInterface.Controls.BaseButton;

namespace Content.Client._Misfits.PersistentSpawn;

/// <summary>
/// Mirrors <see cref="Robust.Client.UserInterface.Controllers.Implementations.TileSpawningUIController"/>
/// but routes all tile placement through the persistent-tile network channel.
/// </summary>
public sealed class PersistentTileSpawnUIController : UIController
{
    [Dependency] private readonly IEntitySystemManager _entitySystemManager = default!;
    private PlacementSystem _placement => _entitySystemManager.GetEntitySystem<PlacementSystem>();
    [Dependency] private readonly IResourceCache _resources = default!;
    [Dependency] private readonly ITileDefinitionManager _tiles = default!;

    private PersistentTileSpawnWindow? _window;
    private PersistentTileSpawnHijack? _hijack;
    private readonly List<ITileDefinition> _shownTiles = new();
    private bool _clearingTileSelections;
    // #Misfits Add - erase mode flag, mirrors vanilla TileSpawningUIController
    private bool _eraseTile;
    private bool _mirrorableTile;
    private bool _mirroredTile;
    // Sirius: tile layer/alpha selection for layered placement.
    private byte _selectedLayer = 1;
    private byte _selectedAlpha = 255;
    private int? _currentTileType;

    private bool _subscribed;

    public override void Initialize()
    {
        // #Sirius Fix: defer placement system access; UIController.Initialize() can run before entity systems are ready.
    }

    private void EnsureSubscribed()
    {
        if (_subscribed)
            return;

        _placement.PlacementChanged += ClearTileSelection;
        _placement.DirectionChanged += OnDirectionChanged;
        _placement.MirroredChanged += OnMirroredChanged;
        _subscribed = true;
    }

    // ── Public API ─────────────────────────────────────────────────────────────

    public void ToggleWindow()
    {
        EnsureWindow();

        if (_window!.IsOpen)
            _window.Close();
        else
        {
            _window.Open();
            UpdateDirectionLabel();
            UpdateMirroredButton();
            _window.SearchBar.GrabKeyboardFocus();
        }
    }

    public void CloseWindow()
    {
        if (_window == null || _window.Disposed)
            return;

        _window.Close();
    }

    // ── Window setup ───────────────────────────────────────────────────────────

    private void EnsureWindow()
    {
        EnsureSubscribed();
        if (_window is { Disposed: false })
            return;

        _window = UIManager.CreateWindow<PersistentTileSpawnWindow>();
        _window.ClearButton.OnPressed += OnTileClearPressed;
        _window.SearchBar.OnTextChanged += OnTileSearchChanged;
        _window.TileList.OnItemSelected += OnTileItemSelected;
        _window.TileList.OnItemDeselected += OnTileItemDeselected;
        // #Misfits Add - wire erase button, mirrors vanilla TileSpawnWindow erase toggle
        _window.EraseButton.Pressed = _eraseTile;
        _window.EraseButton.OnToggled += OnTileEraseToggled;
        _window.MirroredButton.Disabled = !_mirrorableTile;
        _window.RotationLabel.FontColorOverride = _mirrorableTile ? Color.White : Color.Gray;
        _window.MirroredButton.Pressed = _mirroredTile;
        _window.MirroredButton.OnToggled += OnTileMirroredToggled;

        // Sirius: layer selector + alpha slider.
        _window.LayerButton.Clear();
        _window.LayerButton.ToolTip = Loc.GetString("tile-spawn-layer-tooltip");
        _window.LayerButton.AddItem(Loc.GetString("tile-spawn-layer-lower"), 0);
        _window.LayerButton.AddItem(Loc.GetString("tile-spawn-layer-surface"), 1);
        _window.LayerButton.AddItem(Loc.GetString("tile-spawn-layer-on-surface"), 2);
        _window.LayerButton.AddItem(Loc.GetString("tile-spawn-layer-roof"), 3);
        _window.LayerButton.SelectId(_selectedLayer);
        _window.LayerButton.OnItemSelected += args =>
        {
            _selectedLayer = (byte) args.Id;
            _window.LayerButton.SelectId(args.Id);
            if (_currentTileType != null)
                StartTilePlacement(_currentTileType.Value);
        };

        _window.AlphaSlider.Value = _selectedAlpha;
        _window.AlphaLabel.Text = _selectedAlpha.ToString();
        _window.AlphaSlider.OnValueChanged += args =>
        {
            _selectedAlpha = (byte) Math.Clamp((int) args.Value, 0, 255);
            _window.AlphaLabel.Text = _selectedAlpha.ToString();
            if (_currentTileType != null)
                StartTilePlacement(_currentTileType.Value);
        };

        // Create the placement hijack wired to our persistence system
        _hijack = new PersistentTileSpawnHijack(
            IoCManager.Resolve<IEntityManager>(),
            IoCManager.Resolve<IEntityNetworkManager>(),
            IoCManager.Resolve<IEntityManager>().System<SharedTransformSystem>(),
            _tiles);

        BuildTileList();
    }

    // ── Event handlers ─────────────────────────────────────────────────────────

    private void StartTilePlacement(int tileType)
    {
        var newObjInfo = new PlacementInformation
        {
            PlacementOption = nameof(AlignTileAny),
            TileType = tileType,
            Range = 400,
            IsTile = true,
            // Sirius
            TileLayer = _selectedLayer,
            TileAlpha = _selectedAlpha,
        };

        _currentTileType = tileType;
        _placement.BeginPlacing(newObjInfo, _hijack);
    }

    // #Misfits Add - erase toggle: placing tile ID 0 (space) signals server to erase the tile and remove its persistent record
    private void OnTileEraseToggled(ButtonToggledEventArgs args)
    {
        if (_window == null || _window.Disposed)
            return;

        _placement.Clear();

        if (args.Pressed)
        {
            _eraseTile = true;
            // Tile type 0 = space / empty tile; the hijack sends this to the server
            // which interprets it as a persistent erase (removes the record + sets tile to space).
            StartTilePlacement(0);
        }
        else
        {
            _eraseTile = false;
        }

        args.Button.Pressed = args.Pressed;
    }

    private void OnTileMirroredToggled(ButtonToggledEventArgs args)
    {
        if (_window == null || _window.Disposed)
            return;

        _placement.Mirrored = args.Pressed;
        _mirroredTile = _placement.Mirrored;
        args.Button.Pressed = args.Pressed;
    }

    private void OnTileItemSelected(ItemList.ItemListSelectedEventArgs args)
    {
        var definition = _shownTiles[args.ItemIndex];
        StartTilePlacement(definition.TileId);
        UpdateMirroredButton();
    }

    private void OnTileItemDeselected(ItemList.ItemListDeselectedEventArgs args)
    {
        if (_clearingTileSelections)
            return;

        _currentTileType = null;
        _placement.Clear();
    }

    private void OnTileClearPressed(ButtonEventArgs args)
    {
        if (_window == null || _window.Disposed)
            return;

        _currentTileType = null;
        _window.TileList.ClearSelected();
        _placement.Clear();
        _window.SearchBar.Clear();
        BuildTileList(string.Empty);
        _window.ClearButton.Disabled = true;
    }

    private void OnTileSearchChanged(LineEdit.LineEditEventArgs args)
    {
        if (_window == null || _window.Disposed)
            return;

        _currentTileType = null;
        _window.TileList.ClearSelected();
        _placement.Clear();
        BuildTileList(args.Text);
        _window.ClearButton.Disabled = string.IsNullOrEmpty(args.Text);
    }

    private void ClearTileSelection(object? sender, EventArgs e)
    {
        if (_window == null || _window.Disposed)
            return;

        _clearingTileSelections = true;
        _window.TileList.ClearSelected();
        _clearingTileSelections = false;
        // #Misfits Add - also reset erase state when placement clears, mirrors vanilla
        _eraseTile = false;
        _window.EraseButton.Pressed = false;
        _window.MirroredButton.Pressed = _placement.Mirrored;
    }

    // ── Direction / mirror ─────────────────────────────────────────────────────

    private void OnDirectionChanged(object? sender, EventArgs e)
    {
        UpdateDirectionLabel();
    }

    private void OnMirroredChanged(object? sender, EventArgs e)
    {
        UpdateMirroredButton();
    }

    private void UpdateDirectionLabel()
    {
        if (_window == null || _window.Disposed)
            return;

        _window.RotationLabel.Text = _placement.Direction.ToString();
    }

    private void UpdateMirroredButton()
    {
        if (_window == null || _window.Disposed)
            return;

        if (_placement.CurrentPermission != null && _placement.CurrentPermission.IsTile)
        {
            var allowed = _tiles[_placement.CurrentPermission.TileType].AllowRotationMirror;
            _mirrorableTile = allowed;
            _window.MirroredButton.Disabled = !_mirrorableTile;
            _window.RotationLabel.FontColorOverride = _mirrorableTile ? Color.White : Color.Gray;
        }

        _mirroredTile = _placement.Mirrored;
        _window.MirroredButton.Pressed = _mirroredTile;
    }

    // ── Tile list building ─────────────────────────────────────────────────────

    private void BuildTileList(string? searchStr = null)
    {
        if (_window == null || _window.Disposed)
            return;

        _window.TileList.Clear();

        IEnumerable<ITileDefinition> tileDefs = _tiles.Where(def => !def.EditorHidden);

        if (!string.IsNullOrEmpty(searchStr))
        {
            tileDefs = tileDefs.Where(s =>
                Loc.GetString(s.Name).Contains(searchStr, StringComparison.CurrentCultureIgnoreCase) ||
                s.ID.Contains(searchStr, StringComparison.OrdinalIgnoreCase));
        }

        tileDefs = tileDefs.OrderBy(d => Loc.GetString(d.Name));

        _shownTiles.Clear();
        _shownTiles.AddRange(tileDefs);

        foreach (var entry in _shownTiles)
        {
            Texture? texture = null;
            var path = entry.Sprite?.ToString();

            if (path != null)
                texture = _resources.GetResource<TextureResource>(path);

            _window.TileList.AddItem(Loc.GetString(entry.Name), texture);
        }
    }
}
