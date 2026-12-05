namespace Content.Server._Sirius.Administration;

using Robust.Shared.Network;

/// <summary>
/// #Sirius Add: server-side guard lists for modified clients. Client UI hiding is not a permission check.
/// </summary>
public static class SiriusDangerousCommands
{
    /// <summary>
    /// Console commands that must never be executed by a normal player, even if a modified client
    /// tries to call them directly. Server console and properly permissioned admins are handled by
    /// the normal <see cref="Content.Server.Administration.Managers.AdminManager"/> checks.
    /// </summary>
    public static readonly HashSet<string> NonAdminBlocked = new(StringComparer.OrdinalIgnoreCase)
    {
        // Spawn / edit entities.
        "cspawn",
        "spawnentitylist",
        "addcomp",
        "removecomp",
        "deletecomponent",
        "deletecomp",
        "setoutfit",
        "setmind",
        "control",
        "possess",
        "remove",
        "removeentity",
        "del",
        "delete",
        "rm",

        // Admin / sandbox escalation.
        "aghost",
        "admin",
        "deadmin",
        "openpermissions",
        "permissions",
        "sudo",
        "csi",
        "scsi",
        "script",
        "eval",
        "exec",
        "cvar",

        // Map / round / server control.
        "mapping",
        "loadgrid",
        "loadmap",
        "savemap",
        "savegrid",
        "save",
        "shutdown",
        "restart",
        "restartround",
        "endround",
        "kick",
        "ban",
        "unban",
        "pardon",
    };

    /// <summary>Console commands that create entities.</summary>
    public static readonly HashSet<string> SpawnCommands = new(StringComparer.OrdinalIgnoreCase)
    {
        "spawn",
        "cspawn",
        "spawnentitylist",
    };

    public static bool IsBlockedForNonAdmin(string commandName) => NonAdminBlocked.Contains(commandName);

    public static bool IsSpawnCommand(string commandName) => SpawnCommands.Contains(commandName);

    /// <summary>#Sirius Add: raised by AdminManager for blocked dangerous commands; AdminLogSystem persists it.</summary>
    public static event Action<SiriusDangerousCommandAttempt>? DangerousCommandAttempt;

    public static void ReportDangerousCommandAttempt(string userName, NetUserId userId, string commandName, bool toolshed)
        => DangerousCommandAttempt?.Invoke(new SiriusDangerousCommandAttempt(userName, userId, commandName, toolshed));

    /// <summary>#Sirius Add: dangerous prototypes are always logged at Extreme impact.</summary>
    public static bool IsDangerousSpawnPrototype(string? prototypeId)
    {
        if (string.IsNullOrWhiteSpace(prototypeId))
            return false;

        return prototypeId.Contains("Tesla", StringComparison.OrdinalIgnoreCase)
               || prototypeId.Contains("Singularity", StringComparison.OrdinalIgnoreCase)
               || prototypeId.Contains("Nuke", StringComparison.OrdinalIgnoreCase);
    }
}

public sealed record SiriusDangerousCommandAttempt(string UserName, NetUserId UserId, string CommandName, bool Toolshed);
