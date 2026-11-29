using Content.Shared.Nutrition.Components;

namespace Content.Shared._Sirius.Metabolism;

public sealed class SiriusMetabolismSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<SiriusMetabolismComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<SiriusMetabolismComponent, ComponentShutdown>(OnShutdown);
    }

    private void OnStartup(Entity<SiriusMetabolismComponent> ent, ref ComponentStartup args)
    {
        ApplyNeedDecay(ent, ent.Comp.NeedDecayMultiplier);
    }

    private void OnShutdown(Entity<SiriusMetabolismComponent> ent, ref ComponentShutdown args)
    {
        ApplyNeedDecay(ent, 1f);
    }

    private void ApplyNeedDecay(Entity<SiriusMetabolismComponent> ent, float desired)
    {
        if (desired <= 0f)
            desired = 1f;

        var previous = ent.Comp.AppliedNeedDecayMultiplier <= 0f ? 1f : ent.Comp.AppliedNeedDecayMultiplier;
        if (MathHelper.CloseTo(desired, previous))
            return;

        var ratio = desired / previous;

        if (TryComp<HungerComponent>(ent.Owner, out var hunger))
        {
            hunger.BaseDecayRate *= ratio;
            hunger.ActualDecayRate *= ratio;
            Dirty(ent.Owner, hunger);
        }

        if (TryComp<ThirstComponent>(ent.Owner, out var thirst))
        {
            thirst.BaseDecayRate *= ratio;
            thirst.ActualDecayRate *= ratio;
            Dirty(ent.Owner, thirst);
        }

        ent.Comp.AppliedNeedDecayMultiplier = desired;
        Dirty(ent);
    }
}
