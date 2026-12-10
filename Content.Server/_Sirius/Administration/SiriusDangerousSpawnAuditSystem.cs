using Content.Server.Administration.Logs;
using Content.Server._Sirius.Administration;
using Content.Shared.Database;

namespace Content.Server._Sirius.Administration;

/// <summary>
/// #Sirius Add: defense-in-depth audit for dangerous prototypes spawned through any Content.Server path.
/// This does not rely on admin-panel, console or placement filtering; it observes EntityManager directly.
/// </summary>
public sealed class SiriusDangerousSpawnAuditSystem : EntitySystem
{
    [Dependency] private readonly IAdminLogManager _adminLogs = default!;

    public override void Initialize()
    {
        base.Initialize();
        EntityManager.EntityAdded += OnEntityAdded;
    }

    public override void Shutdown()
    {
        EntityManager.EntityAdded -= OnEntityAdded;
        base.Shutdown();
    }

    private void OnEntityAdded(Entity<MetaDataComponent> ent)
    {
        var prototype = ent.Comp.EntityPrototype?.ID;
        if (!SiriusDangerousCommands.IsDangerousSpawnPrototype(prototype))
            return;

        _adminLogs.Add(LogType.EntitySpawn, LogImpact.Extreme,
            $"Dangerous prototype '{prototype}' spawned as {ToPrettyString(ent.Owner):subject}; source=EntityAdded");
    }
}
