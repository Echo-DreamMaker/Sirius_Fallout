using Content.Server.Administration;
using Content.Server.EUI;
using Content.Shared.Administration;
using Robust.Shared.Console;

namespace Content.Server._Sirius.Administration.Commands;

// #Sirius Add: opens the admin loadout editor EUI.
[AdminCommand(AdminFlags.Admin)]
public sealed class LoadoutEditorCommand : LocalizedCommands
{
    [Dependency] private readonly EuiManager _eui = default!;

    public override string Command => "loadouteditor";

    public override void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (shell.Player is not { } player)
        {
            shell.WriteError("This command can only be run by a player.");
            return;
        }

        _eui.OpenEui(new UI.LoadoutEditorEui(), player);
    }
}
