using Content.Server.Body.Components;
using Content.Shared._Sirius.Metabolism;
using Robust.Shared.Timing;

namespace Content.Server._Sirius.Metabolism;

public sealed class SiriusMetabolismSystem : EntitySystem
{
    [Dependency] private readonly IGameTiming _timing = default!;

    public override void Initialize()
    {
        base.Initialize();
        // #Sirius Fix: Shared SiriusMetabolismSystem already subscribes to ComponentStartup/Shutdown.
        SubscribeLocalEvent<SiriusMetabolismComponent, ComponentInit>(OnInit);
        SubscribeLocalEvent<SiriusMetabolismComponent, ComponentRemove>(OnRemove);
    }

    private void OnInit(Entity<SiriusMetabolismComponent> ent, ref ComponentInit args)
    {
        ApplyChemMultiplier(ent.Owner, ent.Comp.ChemMetabolismMultiplier);
    }

    private void OnRemove(Entity<SiriusMetabolismComponent> ent, ref ComponentRemove args)
    {
        ApplyChemMultiplier(ent.Owner, 1f / MathF.Max(0.01f, ent.Comp.ChemMetabolismMultiplier));
    }

    private void ApplyChemMultiplier(EntityUid uid, float multiplier)
    {
        if (MathHelper.CloseTo(multiplier, 1f))
            return;

        if (!TryComp<MetabolizerComponent>(uid, out var metab))
            return;

        metab.UpdateInterval *= multiplier;
        if (multiplier < 1f)
            metab.NextUpdate = _timing.CurTime; // Sirius: fast metabolism acts immediately
        else
            metab.NextUpdate = _timing.CurTime + metab.UpdateInterval;
    }
}
