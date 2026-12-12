// #Sirius Add: internal-magazine construction must start empty and return every loaded round.
using System.Collections.Generic;
using Content.Server.Power.Components;
using Content.Shared._Sirius.WeaponAssemblyStation;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Weapons.Ranged.Components;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._Sirius.Weapons;

[TestFixture]
public sealed class InternalMagazineAssemblyStationTests
{
    private const string StationPrototype = "N14WeaponAssemblyStation";
    private const string FramePrototype = "N14WeaponPartFrameTribal";
    private const string WeaponPrototype = "N14WeaponSniper762Tribal";
    private const string AmmoPrototype = "N14Cartridge762Rifle";
    private const string ChamberSlot = "gun_chamber";
    private const string MagazineSlot = "gun_magazine";

    [Test]
    public async Task InternalMagazineWeaponAssemblesEmptyAndDisassemblyReturnsAllRounds()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entMan = server.ResolveDependency<IEntityManager>();
        var containers = entMan.System<SharedContainerSystem>();
        var itemSlots = entMan.System<ItemSlotsSystem>();

        var station = EntityUid.Invalid;
        var user = EntityUid.Invalid;
        var frame = EntityUid.Invalid;
        var stagedRound = EntityUid.Invalid;

        await server.WaitPost(() =>
        {
            station = entMan.SpawnEntity(StationPrototype, map.GridCoords);
            user = entMan.SpawnEntity("MobHuman", map.GridCoords);
            frame = entMan.SpawnEntity(FramePrototype, map.GridCoords);

            var comp = entMan.GetComponent<WeaponAssemblyStationComponent>(station);
            comp.Powered = true;
            comp.IsBusy = false;
            comp.IsBolted = false;
            comp.AssembleFuelCost = 0;
            comp.DisassembleDelay = 0f;
            comp.AssembleDelay = 0f;

            var power = entMan.GetComponent<ApcPowerReceiverComponent>(station);
            power.NeedsPower = false;
            power.Powered = true;
            power.Recalculate = true;

            Assert.That(containers.Insert(frame, comp.MainContainer), Is.True, "could not insert frame");
            Assert.That(containers.Insert(entMan.SpawnEntity("N14WeaponPartBarrel762Standard", map.GridCoords), comp.Part1Container), Is.True, "could not insert barrel");
            Assert.That(containers.Insert(entMan.SpawnEntity("N14WeaponPartBoltRecoil", map.GridCoords), comp.Part2Container), Is.True, "could not insert bolt");
            Assert.That(containers.Insert(entMan.SpawnEntity("N14WeaponPartGrip", map.GridCoords), comp.Part3Container), Is.True, "could not insert grip");
            Assert.That(containers.Insert(entMan.SpawnEntity("N14WeaponPartStockWooden", map.GridCoords), comp.Part4Container), Is.True, "could not insert stock");

            comp.IsBusy = false;
            comp.Powered = true;
            RaiseButton(entMan, station, comp, user, WeaponAssemblyUiButton.Assemble);
        });

        await server.WaitRunTicks(4);

        EntityUid assembled = EntityUid.Invalid;
        await server.WaitAssertion(() =>
        {
            assembled = FindEntity(entMan, WeaponPrototype);
            Assert.That(assembled.IsValid(), Is.True, "assembly did not produce the tribal rifle");

            var provider = entMan.GetComponent<BallisticAmmoProviderComponent>(assembled);
            Assert.That(provider.UnspawnedCount, Is.Zero, "assembled internal magazine contains virtual rounds");
            Assert.That(provider.Container.Count, Is.Zero, "assembled internal magazine contains spawned rounds");
            Assert.That(provider.SpawnedCountPredict, Is.Zero, "assembled internal magazine predicts loaded rounds");

            if (itemSlots.TryGetSlot(assembled, ChamberSlot, out var chamber))
                Assert.That(chamber.HasItem, Is.False, "assembled weapon has a chambered round");

            if (itemSlots.TryGetSlot(assembled, MagazineSlot, out var magazine))
                Assert.That(magazine.HasItem, Is.False, "assembled weapon has a detachable magazine");
        });

        var cartridgesBeforeDisassembly = CollectEntities(entMan, AmmoPrototype);

        await server.WaitPost(() =>
        {
            var provider = entMan.GetComponent<BallisticAmmoProviderComponent>(assembled);
            provider.UnspawnedCount = 3;

            stagedRound = entMan.SpawnEntity(AmmoPrototype, map.GridCoords);
            Assert.That(containers.Insert(stagedRound, provider.Container), Is.True, "could not materialize a loaded round");
            provider.SpawnedCountPredict = provider.Container.Count;

            var comp = entMan.GetComponent<WeaponAssemblyStationComponent>(station);
            comp.IsBusy = false;
            comp.IsBolted = true;
            comp.Powered = true;
            itemSlots.SetLock(station, WeaponAssemblyStationComponent.MainSlotId, true);

            RaiseButton(entMan, station, comp, user, WeaponAssemblyUiButton.Disassemble);
        });

        await server.WaitRunTicks(4);

        await server.WaitAssertion(() =>
        {
            var newlyDropped = CollectEntities(entMan, AmmoPrototype);
            newlyDropped.ExceptWith(cartridgesBeforeDisassembly);

            Assert.That(newlyDropped, Does.Contain(stagedRound));
            Assert.That(newlyDropped.Count, Is.EqualTo(4),
                "all three virtual rounds and the materialized round must be returned");
        });

        await pair.CleanReturnAsync();
    }

    private static void RaiseButton(
        IEntityManager entMan,
        EntityUid station,
        WeaponAssemblyStationComponent comp,
        EntityUid user,
        WeaponAssemblyUiButton button)
    {
        var message = new WeaponAssemblyUiButtonPressedMessage(button) { Actor = user };
        entMan.EventBus.RaiseLocalEvent(station, (object)message, true); // BoundUserInterface uses this dispatch.
    }

    private static HashSet<EntityUid> CollectEntities(IEntityManager entMan, string prototype)
    {
        var result = new HashSet<EntityUid>();
        var query = entMan.AllEntityQueryEnumerator<MetaDataComponent>();
        while (query.MoveNext(out var uid, out var meta))
        {
            if (meta.EntityPrototype?.ID == prototype)
                result.Add(uid);
        }

        return result;
    }

    private static EntityUid FindEntity(IEntityManager entMan, string prototype)
    {
        var query = entMan.AllEntityQueryEnumerator<MetaDataComponent>();
        while (query.MoveNext(out var uid, out var meta))
        {
            if (meta.EntityPrototype?.ID == prototype)
                return uid;
        }

        return EntityUid.Invalid;
    }
}
