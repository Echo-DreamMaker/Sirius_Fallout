using Content.Server.Kitchen.Components;
using Content.Server.Power.Components;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Kitchen;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._Sirius;

// #Sirius Add: manual mode on a grinder without power must start work.
[TestFixture]
public sealed class SiriusReagentGrinderManualTests
{
    [Test]
    public async Task ManualGrindStartsOnUnpoweredGrinder()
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

            // N14 mortar & pestle reagent grinder: no ApcPowerReceiver at all.
            var grinder = entMgr.SpawnEntity("N14MortarpestleGrinder", coordinates);
            var apple = entMgr.SpawnEntity("FoodApple", coordinates);
            var beaker = entMgr.SpawnEntity("Beaker", coordinates);

            var input = containerSystem.EnsureContainer<Container>(grinder, SharedReagentGrinder.InputContainerId);
            Assert.That(containerSystem.Insert(apple, input), Is.True, "insert apple");
            Assert.That(itemSlotsSystem.TryInsert(grinder, SharedReagentGrinder.BeakerSlotId, beaker, null), Is.True, "insert beaker");

            var comp = entMgr.GetComponent<ReagentGrinderComponent>(grinder);
            Assert.That(comp.AutoMode, Is.EqualTo(GrinderAutoMode.Off), "manual mode");
            Assert.That(entMgr.HasComponent<ApcPowerReceiverComponent>(grinder), Is.False, "no power receiver");

            // Pressing the manual Grind button sends ReagentGrinderStartMessage.
            entMgr.EventBus.RaiseLocalEvent(grinder, new ReagentGrinderStartMessage(GrinderProgram.Grind), true);

            Assert.That(entMgr.HasComponent<ActiveReagentGrinderComponent>(grinder), Is.True, "grinder started in manual mode");
        });
        await pair.CleanReturnAsync();
    }
}
