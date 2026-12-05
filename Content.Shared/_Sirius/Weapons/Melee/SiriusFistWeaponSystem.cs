using Content.Shared.Weapons.Melee;
using Content.Shared.Weapons.Melee.Events;

namespace Content.Shared._Sirius.Weapons.Melee;

/// <summary>
/// Sirius: applies unarmed trait bonuses (melee perks) to melee weapons.
/// Works with knuckles/castets and any other weapon equipped in a hand (hands slot),
/// not just <see cref="SiriusFistWeaponComponent"/> fist weapons.
/// #Sirius Change: perks now apply to all melee weapons, not only fist weapons.
/// </summary>
public sealed class SiriusFistWeaponSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();
        // #Sirius Fix: the engine allows one directed subscription per (component, event) pair.
        // SpecialAgilitySystem and SuperMutantSystem already own MeleeWeaponComponent melee events,
        // so perks subscribe on a marker added to every melee weapon instead.
        SubscribeLocalEvent<MeleeWeaponComponent, ComponentInit>(OnMeleeInit);
        SubscribeLocalEvent<SiriusMeleePerkComponent, GetMeleeDamageEvent>(OnGetDamage);
        SubscribeLocalEvent<SiriusMeleePerkComponent, GetMeleeAttackRateEvent>(OnGetAttackRate);
    }

    private void OnMeleeInit(Entity<MeleeWeaponComponent> ent, ref ComponentInit args)
    {
        EnsureComp<SiriusMeleePerkComponent>(ent);
    }

    private void OnGetDamage(Entity<SiriusMeleePerkComponent> ent, ref GetMeleeDamageEvent args)
    {
        // Only apply to the weapon itself, and only when it is a separate entity from the user.
        // The unarmed (self) case is already handled by TraitModifyUnarmed on the user's own
        // MeleeWeaponComponent; applying the bonus here too would double-count it.
        if (ent.Owner != args.Weapon)
            return;

        if (args.Weapon == args.User)
            return;

        if (!TryComp<SiriusUnarmedBonusComponent>(args.User, out var bonus))
            return;

        if (bonus.FlatDamageIncrease.Empty)
            return;

        args.Damage += bonus.FlatDamageIncrease;
    }

    private void OnGetAttackRate(Entity<SiriusMeleePerkComponent> ent, ref GetMeleeAttackRateEvent args)
    {
        if (ent.Owner != args.Weapon)
            return;

        // Unarmed (self) attack rate is already modified on the user's own MeleeWeaponComponent.
        if (args.Weapon == args.User)
            return;

        if (!TryComp<SiriusUnarmedBonusComponent>(args.User, out var bonus))
            return;

        if (MathHelper.CloseTo(bonus.AttackRateMultiplier, 1f))
            return;

        args.Multipliers *= bonus.AttackRateMultiplier;
    }
}
