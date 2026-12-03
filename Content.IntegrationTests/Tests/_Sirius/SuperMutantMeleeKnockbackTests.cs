// #Sirius Add: regression test — super mutant melee knockback is halved and applied once.
using System.Collections.Generic;
using System.Numerics;
using Content.Shared.Damage;
using Content.Shared.Weapons.Melee.Components;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.GameObjects;
using Robust.Shared.Physics.Components;

namespace Content.IntegrationTests.Tests._Sirius;

[TestFixture]
public sealed class SuperMutantMeleeKnockbackTests
{
    [Test]
    public async Task SuperMutantMeleeKnockbackIsHalvedAndAppliedOnce()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();

        EntityUid attacker = default;
        EntityUid target = default;
        float knockbackSpeed = 0f;
        float thrownSpeed = 0f;
        float physicalSpeed = 0f;

        await server.WaitAssertion(() =>
        {
            attacker = entities.SpawnEntity("N14BaseMobSuperMutant", testMap.MapCoords);
            target = entities.SpawnEntity("MobHuman", testMap.MapCoords);

            Assert.That(entities.TryGetComponent<MeleeThrowOnHitComponent>(attacker, out var knockback), Is.True);
            knockbackSpeed = knockback.Speed;

            var hit = new MeleeHitEvent(new List<EntityUid> { target }, attacker, attacker, new DamageSpecifier(), Vector2.UnitX);
            entities.EventBus.RaiseLocalEvent(attacker, hit);

            Assert.That(entities.TryGetComponent<MeleeThrownComponent>(target, out var thrown), Is.True);
            Assert.That(entities.TryGetComponent<PhysicsComponent>(target, out var physics), Is.True);
            var thrownVelocity = thrown.Velocity;
            thrownSpeed = thrownVelocity.Length();
            var physicalVelocity = physics.LinearVelocity;
            physicalSpeed = physicalVelocity.Length();
        });

        Assert.Multiple(() =>
        {
            Assert.That(knockbackSpeed, Is.EqualTo(7.5f).Within(0.001f));
            Assert.That(thrownSpeed, Is.EqualTo(knockbackSpeed).Within(0.001f), "Knockback must not stack on itself.");
            Assert.That(physicalSpeed, Is.EqualTo(knockbackSpeed).Within(0.001f), "Only one impulse must be applied.");
        });

        await pair.CleanReturnAsync();
    }
}
