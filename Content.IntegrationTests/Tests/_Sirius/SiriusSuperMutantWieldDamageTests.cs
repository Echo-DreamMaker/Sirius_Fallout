// #Sirius Add: regression test — super mutant wielded melee uses ordinary ~1.25x species bonus,
// not the removed wielded-weapon log curve (e.g. N14PoolCue was inflated ~5x when wielded).
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Weapons.Melee;
using Content.Shared.Wieldable;
using Content.Shared.Wieldable.Components;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._Sirius;

[TestFixture]
public sealed class SiriusSuperMutantWieldDamageTests
{
    [Test]
    public async Task SuperMutantWieldedPoolCueIsOrdinarySpeciesBonusNotLogCurve()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var systems = server.ResolveDependency<IEntitySystemManager>();
        var melee = systems.GetEntitySystem<SharedMeleeWeaponSystem>();
        var wieldable = systems.GetEntitySystem<WieldableSystem>();
        var hands = systems.GetEntitySystem<SharedHandsSystem>();

        float humanWielded = 0f;
        float humanUnwielded = 0f;
        float superMutantWielded = 0f;

        await server.WaitAssertion(() =>
        {
            var human = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            var superMutant = entities.SpawnEntity("N14BaseMobSuperMutant", testMap.MapCoords);
            const string proto = "N14PoolCue";

            var humanWeapon = entities.SpawnEntity(proto, testMap.MapCoords);
            hands.TryPickupAnyHand(human, humanWeapon, checkActionBlocker: false);
            humanUnwielded = melee.GetDamage(humanWeapon, human).GetTotal().Float();
            if (entities.TryGetComponent<WieldableComponent>(humanWeapon, out var humanWield))
                wieldable.TryWield(humanWeapon, humanWield, human);
            humanWielded = melee.GetDamage(humanWeapon, human).GetTotal().Float();

            var smWeapon = entities.SpawnEntity(proto, testMap.MapCoords);
            hands.TryPickupAnyHand(superMutant, smWeapon, checkActionBlocker: false);
            if (entities.TryGetComponent<WieldableComponent>(smWeapon, out var smWield))
                wieldable.TryWield(smWeapon, smWield, superMutant);
            superMutantWielded = melee.GetDamage(smWeapon, superMutant).GetTotal().Float();
        });

        await server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                // Wielding still adds its bonus for the human (sanity).
                Assert.That(humanWielded, Is.GreaterThan(humanUnwielded));
                // Super mutant wielded == human wielded * ordinary 1.25x species coefficient
                // (both at equal SPECIAL strength here). NOT ~5x from the removed log curve.
                Assert.That(superMutantWielded,
                    Is.EqualTo(humanWielded * 1.25f).Within(0.5f),
                    $"humanWielded={humanWielded} superMutantWielded={superMutantWielded}");
                Assert.That(superMutantWielded,
                    Is.LessThan(humanWielded * 2f),
                    $"wielded log-curve inflation regressed: {superMutantWielded} vs {humanWielded}");
            });
        });

        await pair.CleanReturnAsync();
    }
}
