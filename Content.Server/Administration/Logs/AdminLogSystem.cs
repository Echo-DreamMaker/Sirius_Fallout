using Content.Server.GameTicking;
using Content.Server.GameTicking.Events;
using Content.Server.Administration.Managers;
using Content.Server._Sirius.Administration;
using Content.Shared.Database;
using Robust.Server.Player;
using Robust.Shared.Console;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Content.Server.Administration.Logs;

/// <summary>
///     For system events that the manager needs to know about.
///     <see cref="IAdminLogManager"/> for admin log usage.
/// </summary>
public sealed class AdminLogSystem : EntitySystem
{
    [Dependency] private readonly IAdminLogManager _adminLogs = default!;
    [Dependency] private readonly IAdminManager _admins = default!;
    [Dependency] private readonly IConsoleHost _console = default!;
    [Dependency] private readonly IPlayerManager _players = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<RoundStartingEvent>(ev => _adminLogs.RoundStarting(ev.Id));
        SubscribeLocalEvent<GameRunLevelChangedEvent>(ev => _adminLogs.RunLevelChanged(ev.New));
        _console.AnyCommandExecuted += OnCommandExecuted;
        SiriusDangerousCommands.DangerousCommandAttempt += OnDangerousCommandAttempt;
    }

    private void OnCommandExecuted(IConsoleShell shell, string commandName, string commandLine, string[] args)
    {
        try
        {
            if (shell.Player is not { } actor)
                return;

            var isAdmin = _admins.IsAdmin(actor);
            var isSpawnCommand = SiriusDangerousCommands.IsSpawnCommand(commandName);

            // #Sirius Add: dangerous spawns are logged even for non-admins; blocked attempts are
            // separately logged by AdminManager. Normal admin commands keep the existing audit path.
            if (!isAdmin && !isSpawnCommand)
                return;
            if (isAdmin && !_admins.IsAdminCommand(commandName) && !isSpawnCommand)
                return;

            // Record the command even when its implementation does not log itself. A digest
            // correlates repeated invocations without persisting private notes or script bodies.
            var digest = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(commandLine)))[..12];
            var dangerousPrototype = isSpawnCommand
                ? args.FirstOrDefault(SiriusDangerousCommands.IsDangerousSpawnPrototype)
                : null;
            var impact = dangerousPrototype is not null ? LogImpact.Extreme : LogImpact.Medium;
            var prototypeSuffix = dangerousPrototype is null ? string.Empty : $"; prototype: {dangerousPrototype}";

            if (args.Length > 0 && _players.TryGetSessionByUsername(args[0], out var target))
                _adminLogs.Add(LogType.AdminAudit, impact,
                    $"{actor:actor} ran admin command {commandName} targeting {target:subject} (arguments: {args.Length}, digest: {digest}{prototypeSuffix})");
            else
                _adminLogs.Add(LogType.AdminAudit, impact,
                    $"{actor:actor} ran admin command {commandName} (arguments: {args.Length}, digest: {digest}{prototypeSuffix})");
        }
        catch (Exception e)
        {
            Log.Error($"Failed to audit admin command {commandName}: {e}");
        }
    }


    private void OnDangerousCommandAttempt(SiriusDangerousCommandAttempt attempt)
    {
        var kind = attempt.Toolshed ? "Toolshed" : "console";
        _adminLogs.Add(LogType.AdminAudit, LogImpact.Extreme,
            $"{attempt.UserName} ({attempt.UserId}) tried to run blocked {kind} command '{attempt.CommandName}' without admin permissions");
    }

    public override void Update(float frameTime)
    {
        _adminLogs.Update();
    }

    public override void Shutdown()
    {
        _console.AnyCommandExecuted -= OnCommandExecuted;
        SiriusDangerousCommands.DangerousCommandAttempt -= OnDangerousCommandAttempt;
        base.Shutdown();
        _adminLogs.Shutdown();
    }
}
