using Content.Server.Kitchen.Components;
using Content.Server.Kitchen.EntitySystems;
using Content.Server.Power.Components;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Kitchen;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._Sirius;

// #Sirius Add: manual mode on a reagent grinder must start work.
[TestFixture]
public sealed class SiriusReagentGrinderManualTests
{
    [Test]
    public async Task ManualGrindStartsOnPoweredGrinder()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var entMgr = server.ResolveDependency<IEntityManager>();
        var coordinates = testMap.GridCoords;

        await server.WaitAssertion(() =>
        {
            var containerSystem = entMgr.System<SharedContainerSystem>();
            var itemSlotsSystem = entMgr.System<ItemSlotsSystem>();

            var grinder = entMgr.SpawnEntity("KitchenReagentGrinder", coordinates);
            var apple = entMgr.SpawnEntity("FoodApple", coordinates);
            var beaker = entMgr.SpawnEntity("Beaker", coordinates);

            var input = containerSystem.EnsureContainer<Container>(grinder, SharedReagentGrinder.InputContainerId);
            Assert.That(containerSystem.Insert(apple, input), Is.True, "insert apple");
            Assert.That(itemSlotsSystem.TryInsert(grinder, SharedReagentGrinder.BeakerSlotId, beaker, null), Is.True, "insert beaker");

            var comp = entMgr.GetComponent<ReagentGrinderComponent>(grinder);
            Assert.That(comp.AutoMode, Is.EqualTo(GrinderAutoMode.Off), "manual mode"); // default; only ReagentGrinderSystem writes it

            var receiver = entMgr.GetComponent<ApcPowerReceiverComponent>(grinder);
            receiver.Powered = true;

            // Pressing the manual Grind button sends ReagentGrinderStartMessage.
            entMgr.EventBus.RaiseLocalEvent(grinder, new ReagentGrinderStartMessage(GrinderProgram.Grind), true);

            Assert.That(entMgr.HasComponent<ActiveReagentGrinderComponent>(grinder), Is.True, "grinder started in manual mode");
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task PoweredCheckAcceptsMissingReceiver()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var entMgr = server.ResolveDependency<IEntityManager>();

        await server.WaitAssertion(() =>
        {
            var system = entMgr.System<ReagentGrinderSystem>();
            var method = typeof(ReagentGrinderSystem).GetMethod(
                "IsPoweredOrUnpowered",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            Assert.That(method, Is.Not.Null, "helper exists");

            // No ApcPowerReceiverComponent at all.
            var bare = entMgr.SpawnEntity("MobHuman", testMap.GridCoords);
            Assert.That(entMgr.HasComponent<ApcPowerReceiverComponent>(bare), Is.False, "no receiver");
            Assert.That((bool) method!.Invoke(system, new object[] { bare })!, Is.True, "no receiver counts as powered");

            var kitchen = entMgr.SpawnEntity("KitchenReagentGrinder", testMap.GridCoords);
            entMgr.GetComponent<ApcPowerReceiverComponent>(kitchen).Powered = true;
            Assert.That((bool) method!.Invoke(system, new object[] { kitchen })!, Is.True, "powered receiver counts");

            entMgr.GetComponent<ApcPowerReceiverComponent>(kitchen).Powered = false;
            Assert.That((bool) method!.Invoke(system, new object[] { kitchen })!, Is.False, "unpowered receiver blocks");
        });
        await pair.CleanReturnAsync();
    }
}
