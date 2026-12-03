// #Sirius Add — regression coverage for worn weapon part destruction:
// non-stock failures spill the gun, a broken stock follows the saw edge to the
// NoStock prototype, a barrel burst injures the holder with its Fallout-calibre
// damage, and virtual magazine rounds survive being emptied by construction.
using System.Collections.Generic;
using System.Linq;
using Content.Server._Sirius.Construction.Completions;
using Content.Shared._Sirius.Weapons.Durability;
using Content.Shared.Damage;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Events;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Sirius.Weapons;

[TestFixture]
public sealed class WeaponDestructionRegressionTest
{
    private const string RifleProto = "N14WeaponRifle556M16A1Sirius";
    private const string NoStockProto = "N14WeaponRifle556M16A1SiriusNoStock";
    private const string HumanProto = "MobHuman";
    private const string MagazineProto = "N14MagazineAmerican180Drum";
    private const string CartridgeProto = "N14CartridgePistol22";

    private static List<(EntityUid Uid, WeaponPartDurabilityComponent Comp)> GetParts(
        IEntityManager entMan, EntityUid weapon)
    {
        var parts = new List<(EntityUid, WeaponPartDurabilityComponent)>();
        var manager = entMan.GetComponent<ContainerManagerComponent>(weapon);
        foreach (var container in manager.Containers.Values)
        {
            foreach (var contained in container.ContainedEntities)
            {
                if (entMan.TryGetComponent<WeaponPartDurabilityComponent>(contained, out var part))
                    parts.Add((contained, part));
            }
        }

        return parts;
    }

    private static void Shoot(IEntityManager entMan, EntityUid weapon)
    {
        entMan.EventBus.RaiseLocalEvent(weapon,
            new AmmoShotEvent { FiredProjectiles = new List<EntityUid>() });
    }

    [Test]
    public async Task BrokenStockSwapsToNoStockVariant()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entMan = server.ResolveDependency<IEntityManager>();

        EntityUid weapon = default;
        await server.WaitAssertion(() =>
        {
            weapon = entMan.SpawnEntity(RifleProto, map.GridCoords);
        });

        // Let ContainerFill seat the factory parts before touching them.
        await server.WaitRunTicks(2);

        await server.WaitAssertion(() =>
        {
            var stock = GetParts(entMan, weapon).First(p => p.Comp.Role == WeaponPartRole.Stock);
            stock.Comp.Current = 0f;
            Shoot(entMan, weapon);
        });

        await server.WaitRunTicks(2);

        await server.WaitAssertion(() =>
        {
            var prototypes = server.ResolveDependency<IPrototypeManager>();
            var swapped = false;
            var query = entMan.EntityQueryEnumerator<WeaponDurabilityComponent, MetaDataComponent>();
            while (query.MoveNext(out _, out _, out var meta))
            {
                if (meta.EntityPrototype?.ID == NoStockProto)
                    swapped = true;
            }

            Assert.That(swapped, Is.True,
                "a destroyed stock must follow the saw edge to the stockless variant");
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task BrokenBoltDestroysWeaponAndSpillsContents()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entMan = server.ResolveDependency<IEntityManager>();

        EntityUid weapon = default;
        EntityUid grip = default;
        EntityUid magazine = default;
        EntityUid chambered = default;
        await server.WaitAssertion(() =>
        {
            weapon = entMan.SpawnEntity(RifleProto, map.GridCoords);
        });

        // Let ContainerFill and the ItemSlots' starting items settle before reading
        // the containers; the weapon is only fully assembled after map init.
        await server.WaitRunTicks(2);

        await server.WaitAssertion(() =>
        {
            var manager = entMan.GetComponent<ContainerManagerComponent>(weapon);
            magazine = manager.Containers["gun_magazine"].ContainedEntities.Single();
            chambered = manager.Containers["gun_chamber"].ContainedEntities.Single();

            var parts = GetParts(entMan, weapon);
            grip = parts.First(p => p.Comp.Role == WeaponPartRole.Grip).Uid;
            parts.First(p => p.Comp.Role == WeaponPartRole.Bolt).Comp.Current = 0f;
            Shoot(entMan, weapon);
        });

        await server.WaitRunTicks(2);

        await server.WaitAssertion(() =>
        {
            // #Sirius Fix - a receiver missing a vital part must not survive as a
            // phantom gun that keeps predicting shots.
            Assert.That(entMan.Deleted(weapon), Is.True,
                "a weapon that lost a vital part must be deleted");

            foreach (var (item, name) in new[]
                     {
                         (grip, "a surviving part"),
                         (magazine, "the magazine"),
                         (chambered, "the chambered round"),
                     })
            {
                Assert.That(entMan.Deleted(item), Is.False,
                    $"{name} must not be deleted with the destroyed receiver");
                Assert.That(entMan.GetComponent<TransformComponent>(item).ParentUid, Is.Not.EqualTo(weapon),
                    $"{name} must be reparented out of the destroyed receiver");
            }
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task BarrelBurstDamagesHolderDirectly()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entMan = server.ResolveDependency<IEntityManager>();
        var hands = entMan.System<SharedHandsSystem>();

        EntityUid user = default;
        EntityUid weapon = default;
        EntityUid magazine = default;
        float before = 0f;

        await server.WaitAssertion(() =>
        {
            user = entMan.SpawnEntity(HumanProto, map.GridCoords);
            weapon = entMan.SpawnEntity(RifleProto, map.GridCoords);
        });

        // Let ContainerFill seat the factory parts before touching them.
        await server.WaitRunTicks(2);

        await server.WaitAssertion(() =>
        {
            Assert.That(hands.TryPickupAnyHand(user, weapon, checkActionBlocker: false), Is.True);

            var manager = entMan.GetComponent<ContainerManagerComponent>(weapon);
            magazine = manager.Containers["gun_magazine"].ContainedEntities.Single();

            var barrel = GetParts(entMan, weapon).First(p => p.Comp.Role == WeaponPartRole.Barrel);
            barrel.Comp.BurstDamage = 13f;
            barrel.Comp.Current = 0f;
            before = entMan.GetComponent<DamageableComponent>(user).TotalDamage.Float();
            Shoot(entMan, weapon);
        });

        await server.WaitRunTicks(2);

        await server.WaitAssertion(() =>
        {
            var after = entMan.GetComponent<DamageableComponent>(user).TotalDamage.Float();
            Assert.That(after - before, Is.EqualTo(13f).Within(0.01f),
                "the shooter must take the barrel's deterministic Piercing damage once");

            // The burst receiver is gone, and what was inside it landed on the floor
            // instead of staying tucked inside the player who was holding it.
            Assert.That(entMan.Deleted(weapon), Is.True,
                "a burst barrel must delete the receiver");
            Assert.That(entMan.Deleted(magazine), Is.False,
                "the magazine must survive the receiver it was fitted to");
            Assert.That(entMan.GetComponent<TransformComponent>(magazine).ParentUid, Is.Not.EqualTo(weapon));
            Assert.That(entMan.GetComponent<TransformComponent>(magazine).ParentUid, Is.Not.EqualTo(user),
                "spilled contents must drop to the floor, not stay on the holder");
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task EmptyBallisticAmmoSpawnsVirtualRounds()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entMan = server.ResolveDependency<IEntityManager>();

        await server.WaitAssertion(() =>
        {
            var magazine = entMan.SpawnEntity(MagazineProto, map.GridCoords);
            var provider = entMan.GetComponent<BallisticAmmoProviderComponent>(magazine);
            provider.UnspawnedCount = 5;

            new EmptyBallisticAmmo().PerformAction(magazine, null, entMan);

            Assert.That(provider.UnspawnedCount, Is.EqualTo(0),
                "the virtual rounds must be materialized before the magazine is emptied");
        });

        await server.WaitRunTicks(2);

        await server.WaitAssertion(() =>
        {
            var cartridges = 0;
            var query = entMan.EntityQueryEnumerator<MetaDataComponent>();
            while (query.MoveNext(out _, out var meta))
            {
                if (meta.EntityPrototype?.ID == CartridgeProto)
                    cartridges++;
            }

            Assert.That(cartridges, Is.GreaterThanOrEqualTo(5),
                "all virtual rounds must exist as loose cartridges after deconstruction");
        });

        await pair.CleanReturnAsync();
    }
}
