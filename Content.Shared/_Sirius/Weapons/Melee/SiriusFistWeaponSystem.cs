using Content.Shared.Weapons.Melee.Events;

namespace Content.Shared._Sirius.Weapons.Melee;

/// <summary>
/// Sirius: applies unarmed trait bonuses to fist weapons (castets/knuckles).
/// </summary>
public sealed class SiriusFistWeaponSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<SiriusFistWeaponComponent, GetMeleeDamageEvent>(OnGetDamage);
        SubscribeLocalEvent<SiriusFistWeaponComponent, GetMeleeAttackRateEvent>(OnGetAttackRate);
    }

    private void OnGetDamage(Entity<SiriusFistWeaponComponent> ent, ref GetMeleeDamageEvent args)
    {
        if (!TryComp<SiriusUnarmedBonusComponent>(args.User, out var bonus))
            return;

        if (bonus.FlatDamageIncrease.Empty)
            return;

        args.Damage += bonus.FlatDamageIncrease;
    }

    private void OnGetAttackRate(Entity<SiriusFistWeaponComponent> ent, ref GetMeleeAttackRateEvent args)
    {
        if (!TryComp<SiriusUnarmedBonusComponent>(args.User, out var bonus))
            return;

        if (MathHelper.CloseTo(bonus.AttackRateMultiplier, 1f))
            return;

        args.Multipliers *= bonus.AttackRateMultiplier;
    }
}
