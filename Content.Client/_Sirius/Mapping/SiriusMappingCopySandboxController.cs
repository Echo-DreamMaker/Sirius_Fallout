// #Sirius Add: sandbox entity-spawn panel hooks for multi-entity mapping copy/paste.
using System.Numerics;
using Content.Client.Gameplay;
using Content.Client.Mapping;
using Content.Shared._Sirius.Mapping;
using Content.Shared.Input;
using Content.Shared.Interaction;
using Content.Shared.Mapping;
using JetBrains.Annotations;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Input;
using Robust.Client.Placement;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.Controllers;
using Robust.Client.UserInterface.CustomControls;
using Robust.Shared.Enums;
using Robust.Shared.GameObjects;
using Robust.Shared.Input;
using Robust.Shared.Input.Binding;
using Robust.Shared.Localization;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using static Robust.Shared.Input.Binding.PointerInputCmdHandler;

namespace Content.Client._Sirius.Mapping;

/// <summary>
/// Adds selection/copy/paste buttons to the sandbox entity spawn window and exposes the hotkeys in admin-ghost mode.
/// This lives in Content.Client because the spawn window itself is an engine control.
/// </summary>
[UsedImplicitly]
public sealed class SiriusMappingCopySandboxController : UIController, IOnStateChanged<GameplayState>
{
    [Dependency] private readonly IInputManager _input = default!;
    [Dependency] private readonly IOverlayManager _overlay = default!;
    [Dependency] private readonly IPlacementManager _placement = default!;
    [Dependency] private readonly IPrototypeManager _prototypeManager = default!;

    private const string RowName = "SiriusMappingCopyRow";

    private SiriusMappingCopyClientSystem? _copyClient;
    private SharedTransformSystem? _transform;
    private SiriusSelectionOverlay? _selectionOverlay;

    private EntitySpawnWindow? _window;
    private Button? _selectionButton;
    private Button? _copyButton;
    private Button? _pasteButton;
    private CheckBox? _multiPasteCheckBox;
    private CheckBox? _snapToTilesCheckBox;
    private Label? _statusLabel;

    private bool _selectionMode;
    private bool _pastePreviewActive;
    private MapCoordinates? _selectionStart;
    private MapCoordinates? _selectionCurrent;

    public void OnStateEntered(GameplayState state)
    {
        _copyClient = EntityManager.System<SiriusMappingCopyClientSystem>();
        _transform = EntityManager.System<SharedTransformSystem>();

        _copyClient.SelectionChanged += OnSelectionChanged;
        _copyClient.CopyCompleted += OnCopyCompleted;
        _copyClient.CopyFailed += OnCopyFailed;
        _copyClient.PasteCompleted += OnPasteCompleted;
        _copyClient.PasteFailed += OnPasteFailed;
        _placement.PlacementChanged += OnPlacementChanged;

        _selectionOverlay ??= new SiriusSelectionOverlay(this);
        _overlay.AddOverlay(_selectionOverlay);

        CommandBinds.Builder
            .BindBefore(
                ContentKeyFunctions.MappingSelection,
                new PointerInputCmdHandler(HandleSelectionPlace, ignoreUp: false, outsidePrediction: true),
                typeof(SharedInteractionSystem),
                typeof(PlacementManager))
            // With the selection button active, ordinary LMB uses selection instead of placing / interacting.
            .BindBefore(
                EngineKeyFunctions.EditorPlaceObject,
                new PointerInputCmdHandler(HandleSelectionPlaceActive, ignoreUp: false, outsidePrediction: true),
                typeof(PlacementManager),
                typeof(SharedInteractionSystem))
            .BindBefore(
                EngineKeyFunctions.Use,
                new PointerInputCmdHandler(HandleSelectionPlaceActive, ignoreUp: false, outsidePrediction: true),
                typeof(SharedInteractionSystem),
                typeof(PlacementManager))
            // Paste previews share the placement manager's 4-direction MMB rotation, restricted to cardinals.
            .BindBefore(
                EngineKeyFunctions.EditorRotateObject,
                new PointerInputCmdHandler(HandlePasteRotate, outsidePrediction: true),
                typeof(PlacementManager))
            .Bind(
                ContentKeyFunctions.MappingCopy,
                new PointerInputCmdHandler(HandleMappingCopy, outsidePrediction: true))
            .Bind(
                ContentKeyFunctions.MappingPaste,
                new PointerInputCmdHandler(HandleMappingPaste, outsidePrediction: true))
            .Register<SiriusMappingCopySandboxController>();
    }

    public void OnStateExited(GameplayState state)
    {
        if (_copyClient != null)
        {
            _copyClient.SelectionChanged -= OnSelectionChanged;
            _copyClient.CopyCompleted -= OnCopyCompleted;
            _copyClient.CopyFailed -= OnCopyFailed;
            _copyClient.PasteCompleted -= OnPasteCompleted;
            _copyClient.PasteFailed -= OnPasteFailed;
        }

        _placement.PlacementChanged -= OnPlacementChanged;
        CommandBinds.Unregister<SiriusMappingCopySandboxController>();

        if (_selectionOverlay != null)
            _overlay.RemoveOverlay(_selectionOverlay);

        _window = null;
        _selectionButton = null;
        _copyButton = null;
        _pasteButton = null;
        _multiPasteCheckBox = null;
        _snapToTilesCheckBox = null;
        _statusLabel = null;
        _selectionMode = false;
        _pastePreviewActive = false;
        _selectionStart = null;
        _selectionCurrent = null;
    }

    public override void FrameUpdate(FrameEventArgs e)
    {
        base.FrameUpdate(e);
        EnsureButtons();
        UpdateSelectionDrag();
    }

    #region Sandbox panel injection

    private void EnsureButtons()
    {
        if (_window is { Disposed: false } &&
            _selectionButton is { Disposed: false } &&
            _copyButton is { Disposed: false } &&
            _pasteButton is { Disposed: false } &&
            _multiPasteCheckBox is { Disposed: false } &&
            _snapToTilesCheckBox is { Disposed: false })
        {
            UpdateButtonLocale();
            return;
        }

        _window = FindEntitySpawnWindow(UIManager.WindowRoot);
        if (_window == null || _window.Disposed)
            return;

        if (FindControlByName(_window, RowName) is { } existing)
        {
            // Another injection already succeeded, recover references by name.
            _selectionButton = FindControlByName(existing, "SiriusSelectionButton") as Button ?? _selectionButton;
            _copyButton = FindControlByName(existing, "SiriusCopyButton") as Button ?? _copyButton;
            _pasteButton = FindControlByName(existing, "SiriusPasteButton") as Button ?? _pasteButton;
            _multiPasteCheckBox = FindControlByName(existing, "SiriusMultiPasteCheckBox") as CheckBox ?? _multiPasteCheckBox;
            _snapToTilesCheckBox = FindControlByName(existing, "SiriusSnapToTilesCheckBox") as CheckBox ?? _snapToTilesCheckBox;
            _statusLabel = FindControlByName(existing, "SiriusMappingStatus") as Label ?? _statusLabel;
            UpdateButtonLocale();
            return;
        }

        var replaceRow = _window.ReplaceButton.Parent;
        var parent = replaceRow?.Parent;
        if (replaceRow == null || parent == null)
            return;

        var replaceRowIndex = replaceRow.GetPositionInParent();

        var row = new BoxContainer
        {
            Name = RowName,
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            HorizontalExpand = true,
            SeparationOverride = 4,
            Margin = new Thickness(0, 2),
        };

        _selectionButton = MakeButton("SiriusSelectionButton", "mapping-selection", "mapping-selection-tooltip", toggle: true);
        _copyButton = MakeButton("SiriusCopyButton", "mapping-copy", "mapping-copy-tooltip", toggle: false);
        _pasteButton = MakeButton("SiriusPasteButton", "mapping-paste", "mapping-paste-tooltip", toggle: false);

        _multiPasteCheckBox = new CheckBox
        {
            Name = "SiriusMultiPasteCheckBox",
            Text = Loc.GetString("mapping-multi-paste"),
            ToolTip = Loc.GetString("mapping-multi-paste-tooltip"),
            Pressed = false,
            HorizontalExpand = false,
            VerticalAlignment = Control.VAlignment.Center,
        };

        _snapToTilesCheckBox = new CheckBox
        {
            Name = "SiriusSnapToTilesCheckBox",
            Text = Loc.GetString("mapping-snap-to-tiles"),
            ToolTip = Loc.GetString("mapping-snap-to-tiles-tooltip"),
            Pressed = true,
            HorizontalExpand = false,
            VerticalAlignment = Control.VAlignment.Center,
        };

        _selectionButton.OnToggled += OnSelectionToggled;
        _copyButton.OnPressed += _ => CopySelection();
        _pasteButton.OnPressed += _ => StartPaste();

        _statusLabel = new Label
        {
            Name = "SiriusMappingStatus",
            HorizontalExpand = true,
            VerticalAlignment = Control.VAlignment.Center,
            ClipText = true,
        };

        row.AddChild(_selectionButton);
        row.AddChild(_copyButton);
        row.AddChild(_pasteButton);
        row.AddChild(_multiPasteCheckBox);
        row.AddChild(_snapToTilesCheckBox);
        row.AddChild(_statusLabel);

        parent.AddChild(row);
        row.SetPositionInParent(replaceRowIndex);

        UpdateButtonLocale();
    }

    private Button MakeButton(string name, string textKey, string tooltipKey, bool toggle)
    {
        var button = new Button
        {
            Name = name,
            ToggleMode = toggle,
            HorizontalExpand = true,
            SetHeight = 40,
            TooltipDelay = 0,
            Text = Loc.GetString(textKey),
            ToolTip = Loc.GetString(tooltipKey, ("key", GetKeyName(ContentKeyFunctions.MappingCopy))),
        };
        button.StyleClasses.Add("ButtonSquare");
        return button;
    }

    private void UpdateButtonLocale()
    {
        if (_selectionButton != null)
        {
            _selectionButton.Text = Loc.GetString("mapping-selection");
            _selectionButton.ToolTip = Loc.GetString("mapping-selection-tooltip", ("key", GetKeyName(ContentKeyFunctions.MappingSelection)));
        }

        if (_copyButton != null)
        {
            _copyButton.Text = Loc.GetString("mapping-copy");
            _copyButton.ToolTip = Loc.GetString("mapping-copy-tooltip", ("key", GetKeyName(ContentKeyFunctions.MappingCopy)));
        }

        if (_pasteButton != null)
        {
            _pasteButton.Text = Loc.GetString("mapping-paste");
            _pasteButton.ToolTip = Loc.GetString("mapping-paste-tooltip", ("key", GetKeyName(ContentKeyFunctions.MappingPaste)));
        }

        if (_multiPasteCheckBox != null)
        {
            _multiPasteCheckBox.Text = Loc.GetString("mapping-multi-paste");
            _multiPasteCheckBox.ToolTip = Loc.GetString("mapping-multi-paste-tooltip");
        }

        if (_snapToTilesCheckBox != null)
        {
            _snapToTilesCheckBox.Text = Loc.GetString("mapping-snap-to-tiles");
            _snapToTilesCheckBox.ToolTip = Loc.GetString("mapping-snap-to-tiles-tooltip");
        }
    }

    private string GetKeyName(BoundKeyFunction function)
    {
        return _input.TryGetKeyBinding(function, out var binding) ? binding.GetKeyString() : string.Empty;
    }

    private static EntitySpawnWindow? FindEntitySpawnWindow(Control root)
    {
        if (root is EntitySpawnWindow spawnWindow)
            return spawnWindow;

        foreach (var child in root.Children)
        {
            if (FindEntitySpawnWindow(child) is { } found)
                return found;
        }

        return null;
    }

    private static Control? FindControlByName(Control root, string name)
    {
        if (root.Name == name)
            return root;

        foreach (var child in root.Children)
        {
            if (FindControlByName(child, name) is { } found)
                return found;
        }

        return null;
    }

    #endregion

    #region Selection / copy / paste

    private void OnSelectionToggled(BaseButton.ButtonToggledEventArgs args)
    {
        _selectionMode = args.Pressed;
        _selectionStart = null;
        _selectionCurrent = null;

        if (_selectionMode)
        {
            _placement.Clear();
            SetStatus(Loc.GetString("mapping-selection-mode", ("key", GetKeyName(ContentKeyFunctions.MappingSelection))));
        }
    }

    private bool HandleSelectionPlace(in PointerInputCmdArgs args)
    {
        return HandleSelectionDrag(args);
    }

    private bool HandleSelectionPlaceActive(in PointerInputCmdArgs args)
    {
        if (!_selectionMode)
            return false;

        return HandleSelectionDrag(args);
    }

    private bool HandleSelectionDrag(in PointerInputCmdArgs args)
    {
        if (args.State == BoundKeyState.Down)
        {
            if (!args.Coordinates.IsValid(EntityManager))
                return true;

            var start = _transform!.ToMapCoordinates(args.Coordinates);
            if (start.MapId == MapId.Nullspace)
                return true;

            _selectionStart = start;
            _selectionCurrent = start;
            SetStatus(Loc.GetString("mapping-selection-dragging"));
            return true;
        }

        if (args.State == BoundKeyState.Up)
        {
            if (_selectionStart is not { } start)
                return true;

            var end = start;
            if (args.Coordinates.IsValid(EntityManager))
            {
                var up = _transform!.ToMapCoordinates(args.Coordinates);
                if (up.MapId == start.MapId)
                    end = up;
            }
            else if (_selectionCurrent is { } current && current.MapId == start.MapId)
            {
                end = current;
            }

            _selectionStart = null;
            _selectionCurrent = null;

            _copyClient!.RequestSelection(
                EntityManager.GetNetCoordinates(_transform!.ToCoordinates(start)),
                EntityManager.GetNetCoordinates(_transform!.ToCoordinates(end)));

            SetStatus(Loc.GetString("mapping-selection-requested"));
            return true;
        }

        return true;
    }

    private void OnPlacementChanged(object? sender, EventArgs e)
    {
        _pastePreviewActive = false;
    }

    private bool HandlePasteRotate(in PointerInputCmdArgs args)
    {
        if (!_placement.IsActive || !_pastePreviewActive)
            return false;

        _placement.Direction = NextCardinal(_placement.Direction);
        return true;
    }

    private static Direction NextCardinal(Direction direction)
    {
        return direction switch
        {
            Direction.North => Direction.East,
            Direction.East => Direction.South,
            Direction.South => Direction.West,
            Direction.West => Direction.North,
            _ => Direction.South,
        };
    }

    private bool HandleMappingCopy(in PointerInputCmdArgs args)
    {
        return CopySelection();
    }

    private bool HandleMappingPaste(in PointerInputCmdArgs args)
    {
        return StartPaste();
    }

    private bool CopySelection()
    {
        if (_copyClient == null || _copyClient.SelectedEntities.Count == 0)
        {
            SetStatus(Loc.GetString("mapping-error-no-selection"));
            return false;
        }

        _copyClient.RequestCopy();
        SetStatus(Loc.GetString("mapping-copy-requested"));
        return true;
    }

    private bool StartPaste()
    {
        if (_copyClient == null || !_copyClient.HasCopyBuffer)
        {
            SetStatus(Loc.GetString("mapping-error-empty-buffer"));
            return false;
        }

        if (!_prototypeManager.TryIndex<EntityPrototype>(_copyClient.PreviewPrototype, out var prototype))
        {
            SetStatus(Loc.GetString("mapping-error-bad-preview"));
            return false;
        }

        // Leave selection mode and clear any current placement/eraser state, then start a normal hijacked preview.
        if (_selectionButton != null)
            _selectionButton.Pressed = false;
        _selectionMode = false;
        _selectionStart = null;
        _selectionCurrent = null;
        _placement.Clear();

        var placementOption = prototype.PlacementMode;
        if (_window != null)
        {
            var overrideId = _window.OverrideMenu.SelectedId;
            var allModes = _placement.AllModeNames;
            if (overrideId >= 0 && overrideId < allModes.Length)
            {
                var overrideMode = allModes[overrideId];
                if (overrideMode != IPlacementManager.DefaultModeName)
                    placementOption = overrideMode;
            }
        }

        // Sirius Add: checked keeps/snaps to tiles; unchecked allows arbitrary per-pixel positions.
        var snapToTiles = _snapToTilesCheckBox?.Pressed ?? true;
        if (!snapToTiles)
            placementOption = "PlaceFree";
        else if (placementOption == "PlaceFree")
            placementOption = "SnapgridCenter";

        var placement = new PlacementInformation
        {
            PlacementOption = placementOption,
            EntityType = prototype.ID,
            IsTile = false,
            Range = 2,
        };

        _placement.BeginPlacing(placement, new SiriusMappingPasteHijack(this));
        _pastePreviewActive = true; // Sirius Add: render magenta formation preview; event during transition resets, set after.
        SetStatus(Loc.GetString("mapping-paste-placement"));
        return true;
    }

    public bool RequestPaste(EntityCoordinates coordinates)
    {
        _copyClient?.RequestPaste(
            EntityManager.GetNetCoordinates(coordinates),
            _placement.Direction,
            _multiPasteCheckBox?.Pressed == true);
        return true;
    }

    private void OnSelectionChanged()
    {
        var count = _copyClient?.SelectedEntities.Count ?? 0;
        SetStatus(count == 0
            ? Loc.GetString("mapping-selection-empty")
            : Loc.GetString("mapping-selection-count", ("count", count)));
    }

    private void OnCopyCompleted(SiriusMappingCopyResultEvent ev)
    {
        SetStatus(Loc.GetString("mapping-copy-success",
            ("count", ev.EntityCount),
            ("roots", ev.RootCount)));
    }

    private void OnCopyFailed(SiriusMappingError error)
    {
        SetStatus(GetMappingErrorText(error));
    }

    private void OnPasteCompleted(SiriusMappingPasteResultEvent ev)
    {
        SetStatus(Loc.GetString("mapping-paste-success", ("count", ev.EntityCount)));

        if (ev.BufferAvailable)
            return;

        _copyClient?.ClearCopyBuffer();
        _placement.Clear();
    }

    private void OnPasteFailed(SiriusMappingError error)
    {
        SetStatus(GetMappingErrorText(error));

        if (error != SiriusMappingError.EmptyBuffer)
            return;

        _copyClient?.ClearCopyBuffer();
        _placement.Clear();
    }

    private void SetStatus(string text)
    {
        if (_statusLabel != null)
            _statusLabel.Text = text;
    }

    private static string GetMappingErrorText(SiriusMappingError error)
    {
        var key = error switch
        {
            SiriusMappingError.NoSelection => "mapping-error-no-selection",
            SiriusMappingError.TooManyEntities => "mapping-error-too-many",
            SiriusMappingError.SerializationFailed => "mapping-error-serialization",
            SiriusMappingError.EmptyBuffer => "mapping-error-empty-buffer",
            SiriusMappingError.InvalidCoordinates => "mapping-error-invalid-coordinates",
            SiriusMappingError.LoadFailed => "mapping-error-load",
            _ => "mapping-error-unknown",
        };

        return Loc.GetString(key);
    }

    #endregion

    private void UpdateSelectionDrag()
    {
        if (!_selectionMode || _selectionStart is not { } selectionStart || _selectionCurrent == null)
            return;

        if (!_input.IsKeyDown(Robust.Client.Input.Keyboard.Key.MouseLeft))
            return;

        var viewport = UIManager.CurrentlyHovered as IViewportControl;
        if (viewport == null || _input.MouseScreenPosition is not { IsValid: true } coords)
            return;

        var mapPos = viewport.PixelToMap(coords.Position);
        if (mapPos.MapId == selectionStart.MapId)
            _selectionCurrent = mapPos;
    }

    // Called by the selection overlay.
    public bool TryGetPastePreview(
        out MapId mapId,
        out Vector2 position,
        out Angle angle,
        out IReadOnlyList<Box2> boxes)
    {
        mapId = default;
        position = default;
        angle = default;
        boxes = Array.Empty<Box2>();

        if (_copyClient == null ||
            _copyClient.PastePreviewBoxes.Count == 0 ||
            _transform == null ||
            !_placement.IsActive ||
            !_pastePreviewActive ||
            _placement.CurrentMode is not { } currentMode)
        {
            return false;
        }

        var mouseCoords = currentMode.MouseCoords;
        if (!mouseCoords.IsValid(EntityManager))
            return false;

        var mapCoords = _transform.ToMapCoordinates(mouseCoords);
        if (mapCoords.MapId == MapId.Nullspace)
            return false;

        mapId = mapCoords.MapId;
        position = mapCoords.Position;
        angle = _placement.Direction.ToAngle();
        boxes = _copyClient.PastePreviewBoxes;
        return true;
    }

    public bool TryGetSelectionDrag(out MapId mapId, out Box2 box)
    {
        if (!_selectionMode ||
            _selectionStart is not { } start ||
            _selectionCurrent is not { } current ||
            start.MapId == MapId.Nullspace ||
            start.MapId != current.MapId)
        {
            mapId = default;
            box = default;
            return false;
        }

        mapId = start.MapId;
        box = new Box2(Vector2.Min(start.Position, current.Position), Vector2.Max(start.Position, current.Position));
        return true;
    }

    public IReadOnlyList<EntityUid> GetSelectedEntities() => _copyClient?.SelectedEntities ?? new List<EntityUid>();
}

public sealed class SiriusMappingPasteHijack : PlacementHijack
{
    private readonly SiriusMappingCopySandboxController _controller;

    public SiriusMappingPasteHijack(SiriusMappingCopySandboxController controller)
    {
        _controller = controller;
    }

    public override bool HijackPlacementRequest(EntityCoordinates coordinates)
    {
        _controller.RequestPaste(coordinates);
        return true;
    }
}
