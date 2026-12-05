// #Sirius Add: regression tests for Strength/Endurance health threshold contributions.
using Content.Shared._Misfits.Special;
using Content.Shared._Misfits.Special.Components;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._Sirius;

[TestFixture]
public sealed class SiriusSpecialHealthThresholdTests
{
    [Test]
    public async Task StrengthAndEnduranceSetHumanHealthThresholds()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var systems = server.ResolveDependency<IEntitySystemManager>();
        var special = systems.GetEntitySystem<SharedSpecialSystem>();
        var thresholds = systems.GetEntitySystem<MobThresholdSystem>();

        EntityUid low = default;
        EntityUid high = default;

        await server.WaitAssertion(() =>
        {
            low = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            var lowSpecial = entities.EnsureComponent<SpecialComponent>(low);
            special.TrySetBase(low, SpecialStat.Strength, 1, lowSpecial);
            special.TrySetBase(low, SpecialStat.Endurance, 1, lowSpecial);

            high = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            var highSpecial = entities.EnsureComponent<SpecialComponent>(high);
            special.TrySetBase(high, SpecialStat.Strength, 10, highSpecial);
            special.TrySetBase(high, SpecialStat.Endurance, 10, highSpecial);
        });

        await server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                // 100 base - 4 STR - 16 END = 80.
                Assert.That(thresholds.GetThresholdForState(low, MobState.Critical).Float(),
                    Is.EqualTo(80f).Within(0.01f));
                // 100 base + 5 STR + 20 END = 125.
                Assert.That(thresholds.GetThresholdForState(high, MobState.Critical).Float(),
                    Is.EqualTo(125f).Within(0.01f));
            });
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task SuperMutantDoublesStrengthHealthContribution()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var systems = server.ResolveDependency<IEntitySystemManager>();
        var special = systems.GetEntitySystem<SharedSpecialSystem>();
        var thresholds = systems.GetEntitySystem<MobThresholdSystem>();

        EntityUid superMutant = default;

        await server.WaitAssertion(() =>
        {
            superMutant = entities.SpawnEntity("N14BaseMobSuperMutant", testMap.MapCoords);
            var component = entities.EnsureComponent<SpecialComponent>(superMutant);
            special.TrySetBase(superMutant, SpecialStat.Strength, 10, component);
        });

        await server.WaitAssertion(() =>
        {
            // 200 base + (10 - 5) * 1 * 2 = 210. Endurance stays neutral at 5.
            Assert.That(thresholds.GetThresholdForState(superMutant, MobState.Critical).Float(),
                Is.EqualTo(210f).Within(0.01f));
        });

        await pair.CleanReturnAsync();
    }
}
