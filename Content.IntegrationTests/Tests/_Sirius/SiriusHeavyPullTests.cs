// #Sirius Add: regression tests for Strength-gated pulling of heavy objects.
using System.Numerics;
using Content.Shared._Misfits.Special;
using Content.Shared._Misfits.Special.Components;
using Content.Shared._Sirius.Movement.Pulling;
using Content.Shared.Movement.Pulling.Components;
using Content.Shared.Movement.Pulling.Systems;
using Robust.Shared.GameObjects;
using Robust.Shared.Physics.Components;

namespace Content.IntegrationTests.Tests._Sirius;

[TestFixture]
public sealed class SiriusHeavyPullTests
{
    [Test]
    public async Task HeavyPullRespectsStrength()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var systems = server.ResolveDependency<IEntitySystemManager>();
        var special = systems.GetEntitySystem<SharedSpecialSystem>();
        var pulling = systems.GetEntitySystem<PullingSystem>();
        var heavyPull = systems.GetEntitySystem<SiriusHeavyPullSystem>();

        EntityUid puller = default;
        EntityUid target = default;

        await server.WaitAssertion(() =>
        {
            puller = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            target = entities.SpawnEntity("MobHuman", testMap.MapCoords.Offset(new Vector2(0.5f, 0f)));

            var specialComp = entities.EnsureComponent<SpecialComponent>(puller);
            special.TrySetBase(puller, SpecialStat.Strength, 10, specialComp);
        });

        await server.WaitAssertion(() =>
        {
            var heavy = entities.EnsureComponent<SiriusHeavyPullComponent>(target);

            // 1000 kg is beyond a 10 Strength character's 850 kg capacity.
            heavy.PullWeight = 1000f;
            heavy.MinStrength = 0;
            Assert.That(pulling.TryStartPull(puller, target), Is.False);

            // 500 kg is heavy but within capacity.
            heavy.PullWeight = 500f;
            Assert.That(pulling.TryStartPull(puller, target), Is.True);

            var pullable = entities.GetComponent<PullableComponent>(target);
            Assert.That(pulling.TryStopPull(target, pullable), Is.True);
        });

        await server.WaitAssertion(() =>
        {
            var specialComp = entities.GetComponent<SpecialComponent>(puller);
            special.TrySetBase(puller, SpecialStat.Strength, 5, specialComp);

            var heavy = entities.GetComponent<SiriusHeavyPullComponent>(target);
            heavy.PullWeight = 0f;
            heavy.MinStrength = 8;

            // Even a light object can require a minimum Strength.
            Assert.That(pulling.TryStartPull(puller, target), Is.False);
        });

        await server.WaitAssertion(() =>
        {
            var heavy = entities.GetComponent<SiriusHeavyPullComponent>(target);
            heavy.PullWeight = 100f;

            var specialComp = entities.GetComponent<SpecialComponent>(puller);
            special.TrySetBase(puller, SpecialStat.Strength, 10, specialComp);

            var physics = entities.GetComponent<PhysicsComponent>(target);
            Assert.That(heavyPull.GetHeavyPullSpeedMultiplier(puller, target, physics),
                Is.EqualTo(1f).Within(0.01f));
        });

        await pair.CleanReturnAsync();
    }
}
