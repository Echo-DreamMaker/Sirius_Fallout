// #Sirius Add: injects tile layer + alpha controls into the engine tile spawn window.
// Robust.Client must not be patched, so the controls are appended from Content
// the same way SiriusTileVariationUIController appends the "Variations" checkbox.
using System;
using System.Linq;
using Robust.Client.Placement;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controllers;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;
using Robust.Shared.Map;
using Robust.Shared.Placement;

namespace Content.Client._Sirius.TileSpawning;

/// <summary>
/// Adds layer (Lower/Surface/OnSurface/Roof) and opacity selectors to <see cref="TileSpawnWindow"/>
/// and supplies the selection to tile placement requests.
/// </summary>
public sealed class SiriusTileLayerUIController : UIController
{
    private const string ContainerName = "SiriusTileLayerControls";

    [UISystemDependency] private readonly PlacementSystem _placement = default!;

    private byte _selectedLayer = (byte) TileLayer.Surface;
    private byte _selectedAlpha = byte.MaxValue;

    public override void Initialize()
    {
        base.Initialize();

        // Engine creates the tile spawn window lazily.
        UIManager.WindowRoot.OnChildAdded += OnWindowRootChildAdded;

        // Handle the case where the window was already opened before this controller initialized.
        foreach (var child in UIManager.WindowRoot.Children)
            AttachIfTileSpawnWindow(child);

        // Let the engine's RequestPlaceTilesEvent carry the content-side selection.
        RequestPlaceTilesEvent.CurrentPlacementSelection = () => (_selectedLayer, _selectedAlpha);
    }

    private void OnWindowRootChildAdded(Control child)
    {
        AttachIfTileSpawnWindow(child);
    }

    private void AttachIfTileSpawnWindow(Control child)
    {
        if (child is TileSpawnWindow window)
            AttachControls(window);
    }

    private void AttachControls(TileSpawnWindow window)
    {
        if (FindControlByName(window, ContainerName) != null)
            return;

        var content = window.Contents.Children.FirstOrDefault(child => child is BoxContainer) as BoxContainer;
        if (content == null)
            return;

        // Append to the window's main vertical container so the controls get full width
        // instead of squeezing the mirror/erase button row.
        var container = new BoxContainer
        {
            Name = ContainerName,
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            SeparationOverride = 4,
        };

        var layerRow = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            SeparationOverride = 4,
        };
        layerRow.AddChild(new Label
        {
            Text = Loc.GetString("tile-spawn-layer"),
            VerticalAlignment = Control.VAlignment.Center,
        });

        var layerButton = new OptionButton
        {
            HorizontalExpand = true,
            ToolTip = Loc.GetString("tile-spawn-layer-tooltip"),
        };
        layerButton.AddItem(Loc.GetString("tile-spawn-layer-lower"), (int) TileLayer.Lower);
        layerButton.AddItem(Loc.GetString("tile-spawn-layer-surface"), (int) TileLayer.Surface);
        layerButton.AddItem(Loc.GetString("tile-spawn-layer-on-surface"), (int) TileLayer.OnSurface);
        layerButton.AddItem(Loc.GetString("tile-spawn-layer-roof"), (int) TileLayer.Roof);
        layerButton.SelectId(_selectedLayer);
        layerButton.OnItemSelected += args =>
        {
            _selectedLayer = (byte) args.Id;
            layerButton.SelectId(args.Id);
            ApplyToCurrentPlacement();
        };
        layerRow.AddChild(layerButton);
        container.AddChild(layerRow);

        var alphaRow = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            SeparationOverride = 4,
        };
        alphaRow.AddChild(new Label
        {
            Text = Loc.GetString("tile-spawn-alpha"),
            VerticalAlignment = Control.VAlignment.Center,
        });

        var alphaSlider = new Slider
        {
            HorizontalExpand = true,
            ToolTip = Loc.GetString("tile-spawn-alpha-tooltip"),
            MinValue = 0,
            MaxValue = byte.MaxValue,
            Value = _selectedAlpha,
        };
        var alphaLabel = new Label
        {
            MinWidth = 36,
            Text = _selectedAlpha.ToString(),
        };
        alphaSlider.OnValueChanged += _ =>
        {
            _selectedAlpha = (byte) Math.Clamp((int) alphaSlider.Value, 0, byte.MaxValue);
            alphaLabel.Text = _selectedAlpha.ToString();
            ApplyToCurrentPlacement();
        };
        alphaRow.AddChild(alphaSlider);
        alphaRow.AddChild(alphaLabel);
        container.AddChild(alphaRow);

        content.AddChild(container);
    }

    private void ApplyToCurrentPlacement()
    {
        if (_placement.CurrentPermission is not { IsTile: true } permission)
            return;

        permission.TileLayer = _selectedLayer;
        permission.TileAlpha = _selectedAlpha;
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
}
