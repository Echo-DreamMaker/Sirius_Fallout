using Content.Shared.Hands.EntitySystems;
using Content.Shared.Inventory;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._Sirius;

// #Sirius Add: pressing Z (use in hand) on a cigarette equips it in the mask slot.
[TestFixture]
public sealed class SiriusCigaretteEquipTests
{
    [Test]
    public async Task CigaretteEquipsInMaskOnUseInHand()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var entMgr = server.ResolveDependency<IEntityManager>();
        var coordinates = testMap.GridCoords;

        await server.WaitAssertion(() =>
        {
            var invSystem = entMgr.System<InventorySystem>();
            var handsSystem = entMgr.System<SharedHandsSystem>();

            var player = entMgr.SpawnEntity("MobHuman", coordinates);
            var cigarette = entMgr.SpawnEntity("N14Cigarette", coordinates);

            Assert.That(handsSystem.TryPickup(player, cigarette), Is.True, "pickup");

            // Z = ActivateItemInHand -> UseInHandInteraction
            Assert.That(handsSystem.TryUseItemInHand(player), Is.True, "Z press handled");

            Assert.That(invSystem.TryGetSlotEntity(player, "mask", out var maskItem), Is.True, "mask slot filled");
            Assert.That(maskItem, Is.EqualTo(cigarette));
        });
        await pair.CleanReturnAsync();
    }

}
