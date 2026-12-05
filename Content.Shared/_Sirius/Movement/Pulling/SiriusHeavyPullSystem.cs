// #Sirius Add: Strength-gated pulling for heavy, bulky and intentionally massive objects.
using Content.Shared._Misfits.Special;
using Content.Shared.Mech.Components;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Movement.Pulling.Events;
using Content.Shared.Popups;
using Content.Shared.Vehicles;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;

namespace Content.Shared._Sirius.Movement.Pulling;

/// <summary>
/// Makes heavy objects hard to drag and blocks pulling entirely when the puller's Strength is too low.
/// The load is based on fixture mass, hard AABB size and explicit <see cref="SiriusHeavyPullComponent"/> overrides.
/// </summary>
public sealed class SiriusHeavyPullSystem : EntitySystem
{
    [Dependency] private readonly SharedPhysicsSystem _physics = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly SharedSpecialSystem _special = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PullerComponent, PullAttemptEvent>(OnPullAttempt);
    }

    private void OnPullAttempt(Entity<PullerComponent> ent, ref PullAttemptEvent args)
    {
        // PullAttemptEvent is raised on both the puller and the pulled entity.
        if (ent.Owner != args.PullerUid)
            return;

        if (!TryComp<PhysicsComponent>(args.PulledUid, out var physics))
            return;

        if (!IsTooHeavy(args.PullerUid, args.PulledUid, physics, out _))
            return;

        args.Cancelled = true;
        _popup.PopupEntity(
            Loc.GetString("sirius-pull-too-heavy"),
            args.PullerUid,
            args.PullerUid,
            PopupType.SmallCaution);
    }


    /// <summary>
    /// Returns the movement multiplier caused by the weight of the entity being pulled.
    /// One means no penalty; the configured minimum is reached when the load equals the puller's capacity.
    /// </summary>
    public float GetHeavyPullSpeedMultiplier(EntityUid puller, EntityUid pulled, PhysicsComponent? physics = null)
    {
        if (!Resolve(pulled, ref physics, false))
            return 1f;

        var tuning = _special.GetTuning();
        var capacity = GetPullCapacity(puller);
        var ratio = GetPullLoad(pulled, physics) / capacity;

        var freeRatio = Math.Clamp(tuning.PullFreeLoadRatio, 0f, 0.95f);
        if (ratio <= freeRatio)
            return 1f;

        var strain = Math.Clamp((ratio - freeRatio) / (1f - freeRatio), 0f, 1f);
        return 1f + (tuning.PullHeavySpeedMultiplier - 1f) * strain;
    }

    private bool IsTooHeavy(EntityUid puller, EntityUid pulled, PhysicsComponent physics, out float capacity)
    {
        var strength = _special.GetEffective(puller, SpecialStat.Strength);
        capacity = GetPullCapacity(puller);

        if (TryComp<SiriusHeavyPullComponent>(pulled, out var heavy) && strength < heavy.MinStrength)
            return true;

        return GetPullLoad(pulled, physics) > capacity;
    }

    private float GetPullCapacity(EntityUid puller)
    {
        var tuning = _special.GetTuning();
        var strength = _special.GetEffective(puller, SpecialStat.Strength);

        // #Sirius Add: 5 Strength is the baseline; each point adds or removes carrying capacity.
        return MathF.Max(1f, tuning.PullBaseCapacity + (strength - 5) * tuning.PullCapacityPerStrength);
    }

    private float GetPullLoad(EntityUid pulled, PhysicsComponent physics)
    {
        var tuning = _special.GetTuning();
        var load = physics.FixturesMass;

        // #Sirius Add: oversized objects are hard to handle even when their mass is low.
        var size = _physics.GetHardAABB(pulled, body: physics).Size;
        var maxSize = MathF.Max(size.X, size.Y);
        if (maxSize > tuning.PullSizeFree)
            load += (maxSize - tuning.PullSizeFree) * tuning.PullSizeWeight;

        // #Sirius Add: vehicles and mechs carry pilots and heavy frames, so their fixture mass underestimates them.
        if (HasComp<VehicleComponent>(pulled))
            load = MathF.Max(load, tuning.PullVehicleWeight);

        if (HasComp<MechComponent>(pulled))
            load = MathF.Max(load, tuning.PullMechWeight);

        if (TryComp<SiriusHeavyPullComponent>(pulled, out var heavy) && heavy.PullWeight > 0f)
            load = MathF.Max(load, heavy.PullWeight);

        return load;
    }
}
