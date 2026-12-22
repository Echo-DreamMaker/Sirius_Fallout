// Sirius-Edit-Start
// Grants the area map action to ghosted observers so they can view the
// currently loaded game map while spectating. The MobObserver entity carries
// WastelandMapComponent + UserInterfaceComponent (added in observer.yml), and
// the texture/bounds/title are resolved at runtime from the active MapId via
// WastelandMapSystem.ResolveMapConfig — no hardcoded Wendover values.
using Content.Server.GameTicking;
using Content.Shared._Misfits.WastelandMap;
// Sirius-Edit-End
using Content.Shared.Actions;
using Content.Shared.Ghost;
using Robust.Shared.GameObjects;

namespace Content.Server._Misfits.WastelandMap;

public sealed partial class MisfitsGhostWastelandMapSystem : EntitySystem // Sirius-Edit
{
    [Dependency] private SharedActionsSystem _actions = default!; // Sirius-Edit

    public override void Initialize()
    {
        base.Initialize();
        // Subscribe to ComponentStartup instead of MapInitEvent — the event bus
        // only permits one system per (component, event) pair and GhostSystem
        // already owns <GhostComponent, MapInitEvent>. ComponentStartup fires
        // at the same logical moment for this purpose and is unclaimed server-side.
        SubscribeLocalEvent<GhostComponent, ComponentStartup>(OnGhostMapInit);
        SubscribeLocalEvent<PostGameMapLoad>(OnPostGameMapLoad); // Sirius
        SubscribeLocalEvent<WastelandMapComponent, EntParentChangedMessage>(OnGhostMapParentChanged); // Sirius
    }

    private void OnGhostMapInit(EntityUid uid, GhostComponent component, ComponentStartup args)
    {
        // Use a local ref — the spawned action entity is owned by the ghost and
        // will be cleaned up automatically when the ghost entity is deleted.
        EntityUid? mapActionEntity = null;
        _actions.AddAction(uid, ref mapActionEntity, "ActionGhostViewWastelandMap");
        ApplyGhostMapConfig(uid); // Sirius
    }
    // Sirius-Start
    private void OnPostGameMapLoad(PostGameMapLoad ev)
    {
        // #Misfits Add - existing ghosts should pick up the new map's config
        var query = EntityQueryEnumerator<GhostComponent, WastelandMapComponent>();
        while (query.MoveNext(out var uid, out _, out _))
            ApplyGhostMapConfig(uid);
    }

    private void ApplyGhostMapConfig(EntityUid uid)
    {
        if (!TryComp<WastelandMapComponent>(uid, out var map))
            return;

        map.MapTexturePath = null;
        map.WorldBounds = default;
        map.MapConfigId = null;
        map.AutoResolvedTitle = false;

        var mapId = Transform(uid).MapID;
        var mapSystem = EntityManager.System<WastelandMapSystem>();
        mapSystem.ApplyResolvedTitle(map, mapId);

        Dirty(uid, map);
    }
    private void OnGhostMapParentChanged(EntityUid uid, WastelandMapComponent component, ref EntParentChangedMessage args)
    {
        if (!HasComp<GhostComponent>(uid))
            return;
        ApplyGhostMapConfig(uid);
    }
    // Sirius-End
}
