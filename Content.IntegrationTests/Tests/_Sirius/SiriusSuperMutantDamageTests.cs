// #Sirius Add: regression test — the species melee coefficient must apply once per attack.
using System.Collections.Generic;
using Content.Shared._Misfits.Special;
using Content.Shared._Misfits.Special.Components;
using Content.Shared.Damage;
using Content.Shared.FixedPoint;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._Sirius;

[TestFixture]
public sealed class SiriusSuperMutantDamageTests
{
    [Test]
    public async Task SpeciesMeleeModifierAppliedOnceForHeldWeapon()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var special = server.ResolveDependency<IEntitySystemManager>()
            .GetEntitySystem<SharedSpecialSystem>();

        EntityUid user = default;
        EntityUid weapon = default;
        FixedPoint2 total = default;

        await server.WaitAssertion(() =>
        {
            user = entities.SpawnEntity("N14BaseMobSuperMutant", testMap.MapCoords);
            weapon = entities.SpawnEntity("N14Gladius", testMap.MapCoords);

            var specialComponent = entities.EnsureComponent<SpecialComponent>(user);
            special.TrySetBase(user, SpecialStat.Strength, 5, specialComponent);

            var damage = new DamageSpecifier();
            damage.DamageDict["Slash"] = FixedPoint2.New(44);

            // SharedMeleeWeaponSystem.GetDamage raises this on the weapon and then on the user.
            // Before the fix, SuperMutantSystem applied its 1.5x coefficient on both passes.
            var ev = new GetMeleeDamageEvent(weapon, damage, new List<DamageModifierSet>(), user);
            entities.EventBus.RaiseLocalEvent(weapon, ref ev);
            entities.EventBus.RaiseLocalEvent(user, ref ev);

            total = DamageSpecifier.ApplyModifierSets(ev.Damage, ev.Modifiers).GetTotal();
        });

        Assert.That(total.Float(), Is.EqualTo(66f).Within(0.01f),
            "Gladius Slash 44 at ST5 must be 44 * 1.5, not 44 * 1.5 * 1.5.");

        await pair.CleanReturnAsync();
    }
}
