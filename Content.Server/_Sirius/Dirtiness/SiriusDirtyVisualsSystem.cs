using Content.Shared._Sirius.Dirtiness;
using Content.Shared._Sirius.Wet;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;

namespace Content.Server._Sirius.Dirtiness;

// #Sirius Add: dirt and lather are separate child sprite entities so they draw above the mob and
// its clothes without touching the humanoid layer stack, which is rebuilt on appearance updates.
// The client picks the actual dirt frame from the networked state (see SiriusDirtyVisualSystem).
public sealed class SiriusDirtyVisualsSystem : EntitySystem
{
    private static readonly EntProtoId DirtOverlayProto = "SiriusDirtOverlay";
    private static readonly EntProtoId SoapOverlayProto = "SiriusSoapOverlay";

    [Dependency] private readonly SharedTransformSystem _transform = default!;

    public override void Initialize()
    {
        base.Initialize();

        // #Sirius Add: ComponentStartup can only have one subscriber per component, and
        // SiriusDirtySystem already owns it, so dirt overlays are spawned from there via EnsureDirtOverlay.
        SubscribeLocalEvent<SiriusDirtyComponent, ComponentShutdown>(OnDirtyShutdown);
        SubscribeLocalEvent<SiriusWashedComponent, ComponentStartup>(OnWashedStartup);
        SubscribeLocalEvent<SiriusWashedComponent, ComponentShutdown>(OnWashedShutdown);
    }

    /// <summary>
    /// #Sirius Add: spawn the dirt overlay child once per dirty mob. Called from SiriusDirtySystem.OnStartup.
    /// </summary>
    public void EnsureDirtOverlay(Entity<SiriusDirtyComponent> ent)
    {
        if (ent.Comp.DirtOverlay is { } overlay &&
            !Deleted(overlay) &&
            TryComp<TransformComponent>(overlay, out var overlayXform) &&
            overlayXform.ParentUid == ent.Owner)
        {
            return;
        }

        ReplaceOverlay(ref ent.Comp.DirtOverlay, DirtOverlayProto, ent.Owner);
    }

    private void OnDirtyShutdown(Entity<SiriusDirtyComponent> ent, ref ComponentShutdown args)
    {
        DeleteOverlay(ref ent.Comp.DirtOverlay);
        DeleteOverlay(ref ent.Comp.SoapOverlay);
    }

    private void OnWashedStartup(Entity<SiriusWashedComponent> ent, ref ComponentStartup args)
    {
        if (!TryComp<SiriusDirtyComponent>(ent.Owner, out var dirty))
            return;

        ReplaceOverlay(ref dirty.SoapOverlay, SoapOverlayProto, ent.Owner);
    }

    private void OnWashedShutdown(Entity<SiriusWashedComponent> ent, ref ComponentShutdown args)
    {
        if (TryComp<SiriusDirtyComponent>(ent.Owner, out var dirty))
            DeleteOverlay(ref dirty.SoapOverlay);
    }

    private void ReplaceOverlay(ref EntityUid? slot, EntProtoId proto, EntityUid parent)
    {
        DeleteOverlay(ref slot);

        if (!TryComp<TransformComponent>(parent, out var xform))
            return;

        var overlay = Spawn(proto, xform.Coordinates);
        _transform.SetParent(overlay, parent);
        // #Sirius Add: SetParent preserves world rotation, which would freeze the overlay's facing.
        // Keep the local rotation at zero so the child follows the mob and picks the same direction.
        _transform.SetLocalRotation(overlay, Angle.Zero);
        slot = overlay;
    }

    private void DeleteOverlay(ref EntityUid? slot)
    {
        if (slot is { } overlay && !Deleted(overlay))
            QueueDel(overlay);

        slot = null;
    }
}
