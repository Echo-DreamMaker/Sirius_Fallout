// #Sirius Add: regression test — super mutants are not restricted to special clothing in the face slot.
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._Sirius;

[TestFixture]
public sealed class SuperMutantFaceSlotTests
{
    [Test]
    public async Task FaceSlotAcceptsRegularMask()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var inventory = server.ResolveDependency<IEntitySystemManager>().GetEntitySystem<Content.Shared.Inventory.InventorySystem>();

        await server.WaitAssertion(() =>
        {
            var supermutant = entities.SpawnEntity("N14BaseMobSuperMutant", testMap.MapCoords);
            var mask = entities.SpawnEntity("ClothingMaskGas", testMap.MapCoords);

            var canEquip = inventory.CanEquip(supermutant, mask, "mask", out var reason, bypassAccessCheck: true);

            Assert.That(canEquip, Is.True, reason);
        });

        await pair.CleanReturnAsync();
    }
}
