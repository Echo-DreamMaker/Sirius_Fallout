// #Sirius Add: injects a "Variations" checkbox into the engine tile spawn window.
// The window itself lives in RobustToolbox, so the checkbox is appended from Content
// the same way the admin spawn panel already gets custom controls.
using Content.Shared._Sirius.TileSpawning;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controllers;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;
using Robust.Shared.Network;

namespace Content.Client._Sirius.TileSpawning;

/// <summary>
/// Adds an opt-in "Variations" checkbox to <see cref="TileSpawnWindow"/>.
/// When enabled, the server assigns a random sprite variant to each tile placed
/// by this session instead of always using variant 0.
/// </summary>
public sealed class SiriusTileVariationUIController : UIController
{
    private const string CheckBoxName = "SiriusTileVariationsCheckBox";

    [Dependency] private readonly IEntityNetworkManager _entityNet = default!;
    [Dependency] private readonly IClientNetManager _net = default!;

    private bool _enabled;

    public override void Initialize()
    {
        base.Initialize();

        // The engine controller creates the window lazily, so wait for it to be added
        // to the window root instead of scanning the UI tree every frame.
        UIManager.WindowRoot.OnChildAdded += OnWindowRootChildAdded;

        // #Sirius Fix: don't send during handshake/Connected; serializer/network state may not be ready.
        // The window open/toggle paths below will resync when relevant.

        // Handle the case where the window was already opened before this controller initialized.
        foreach (var child in UIManager.WindowRoot.Children)
        {
            if (child is TileSpawnWindow window)
                AttachCheckBox(window);
        }
    }

    private void OnWindowRootChildAdded(Control child)
    {
        if (child is TileSpawnWindow window)
            AttachCheckBox(window);
    }

    private void AttachCheckBox(TileSpawnWindow window)
    {
        if (FindControlByName(window, CheckBoxName) != null)
            return;

        // Append to the window's main vertical container so the checkbox gets the full
        // width instead of squeezing the mirror/erase button row.
        var container = FindContentContainer(window);

        if (container == null)
            return;

        var checkBox = new CheckBox
        {
            Name = CheckBoxName,
            Text = Loc.GetString("tile-spawn-variations"),
            ToolTip = Loc.GetString("tile-spawn-variations-tooltip"),
            Pressed = _enabled,
        };

        checkBox.OnToggled += args =>
        {
            _enabled = args.Pressed;
            SendState();
        };

        container.AddChild(checkBox);

        // Keep the server in sync on every open (reconnects, window recreated, etc.).
        window.OnOpen += () => SendState();
        SendState();
    }

    private void SendState()
    {
        // No server to talk to while in the local mapping editor.
        if (!_net.IsConnected)
            return;

        _entityNet.SendSystemNetworkMessage(new TileSpawnVariationMessage(_enabled));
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

    private static BoxContainer? FindContentContainer(DefaultWindow window)
    {
        return window.Contents.Children.FirstOrDefault(child => child is BoxContainer) as BoxContainer;
    }
}
