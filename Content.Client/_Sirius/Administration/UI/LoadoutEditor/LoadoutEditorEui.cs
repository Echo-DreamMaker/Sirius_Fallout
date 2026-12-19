using Content.Client.Eui;
using Content.Shared._Sirius.Administration.LoadoutEditor;
using Content.Shared.Eui;
using Robust.Shared.Log;
using Robust.Shared.Prototypes;

namespace Content.Client._Sirius.Administration.UI.LoadoutEditor;

// #Sirius Add: client EUI for admin loadout editor.
public sealed class LoadoutEditorEui : BaseEui
{
    [Dependency] private readonly IPrototypeManager _proto = default!;
    [Dependency] private readonly ILogManager _log = default!;

    private ISawmill _sawmill = default!;
    private LoadoutEditorWindow? _window;
    private int _appliedRevision = -1;

    public LoadoutEditorEui()
    {
        _sawmill = _log.GetSawmill("loadout-editor");
    }

    public override void Opened()
    {
        base.Opened();
        _appliedRevision = -1;
        _window = new LoadoutEditorWindow(this);
        _window.OnClose += () => SendMessage(new CloseEuiMessage());
        _window.OpenCentered();
    }

    public override void Closed()
    {
        base.Closed();
        _window?.Close();
        _window = null;
    }

    public override void HandleState(EuiStateBase state)
    {
        if (state is not LoadoutEditorEuiState s || _window == null)
            return;

        // #Sirius Fix: apply the saved prototype to client-side prototypes as well. Lobby loadout UI
        // reads the client prototype manager, so server-only changes were invisible in the lobby.
        if (s.Revision != _appliedRevision || s.FullResync)
        {
            // #Sirius Change: startup restore/import replaces the delta, so mirror every loadout.
            if (s.FullResync)
                LoadoutEditorProtoSync.ApplyAll(_proto, _sawmill, s);
            else
                LoadoutEditorProtoSync.Apply(_proto, _sawmill, s);
            _appliedRevision = s.Revision;
        }

        _window.SetState(s);
    }

    public override void HandleMessage(EuiMessageBase msg)
    {
        base.HandleMessage(msg);

        // #Sirius Add: hand the exported YAML to the window so it can open a save dialog.
        if (msg is LoadoutEditorEuiMsg.ExportResult result)
            _window?.SetExportedYaml(result.Yaml);
    }

    public void RequestState() => SendMessage(new LoadoutEditorEuiMsg.RequestState());
    public void SendSave(LoadoutEditorEuiMsg.Save msg) => SendMessage(msg);
    public void SendDelete(string id) => SendMessage(new LoadoutEditorEuiMsg.Delete { Id = id });
    public void RequestExport() => SendMessage(new LoadoutEditorEuiMsg.RequestExport());
    public void SendImport(string yaml) => SendMessage(new LoadoutEditorEuiMsg.Import { Yaml = yaml });
}
