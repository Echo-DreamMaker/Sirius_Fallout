using Content.Shared.Projectiles;
using Content.Shared.Stunnable;
using Content.Shared.Throwing;

namespace Content.Shared._N14.SlowOnCollide;

/// <summary>
/// #Sirius Add: applies slowdown on projectile/throw hit when <see cref="SlowOnCollideComponent"/> is present.
/// </summary>
public sealed class SlowOnCollideSystem : EntitySystem
{
    [Dependency] private readonly SharedStunSystem _stun = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<SlowOnCollideComponent, ProjectileHitEvent>(OnProjectileHit);
        SubscribeLocalEvent<SlowOnCollideComponent, ThrowDoHitEvent>(OnThrowHit);
    }

    private void OnProjectileHit(EntityUid uid, SlowOnCollideComponent component, ref ProjectileHitEvent args)
    {
        ApplySlow(args.Target, component);
    }

    private void OnThrowHit(EntityUid uid, SlowOnCollideComponent component, ThrowDoHitEvent args)
    {
        if (!args.Handled)
            ApplySlow(args.Target, component);
    }

    private void ApplySlow(EntityUid target, SlowOnCollideComponent component)
    {
        // Uses SharedStunSystem.TrySlowdown (same pattern as StunOnCollide/flash/vomit).
        // Note: TrySlowdown multiplies modifiers on repeated application; for this projectile
        // we keep a moderate multiplier and 10s refresh so hits refresh the slow window.
        _stun.TrySlowdown(target, component.SlowTime, refresh: true,
            walkSpeedMultiplier: component.WalkSpeedModifier,
            runSpeedMultiplier: component.SprintSpeedModifier);
    }
}
