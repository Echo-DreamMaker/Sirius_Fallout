// #Sirius Add: regression test — the hand-crafting recipe needs a metal rod stack plus cloth,
// not a steel sheet. Documents the correct material chain for the weapon-cleaning rod.
using Content.Server.Construction;
using Content.Shared._Misfits.Special;
using Content.Shared._Misfits.Special.Components;
using Content.Shared.Hands.EntitySystems;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._Sirius;

[TestFixture]
public sealed class SiriusWeaponCleaningRodCraftTests
{
    [Test]
    public async Task CraftCleaningRodFromRodAndCloth()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();

        EntityUid user = default;
        Task<bool> task = null!; // #Sirius: tests have nullable disabled.

        await server.WaitPost(() =>
        {
            user = entities.SpawnEntity("MobHuman", map.MapCoords);

            // Real players get SpecialComponent when they confirm SPECIAL in the lobby.
            var comp = entities.EnsureComponent<SpecialComponent>(user);
            entities.System<SharedSpecialSystem>().TrySetBase(user, SpecialStat.Intelligence, 5, comp);

            // MetalRod/Cloth are stack prototypes; their spawn entities are what lives in hands.
            var rod = entities.SpawnEntity("PartRodMetal1", map.MapCoords);
            var cloth = entities.SpawnEntity("MaterialCloth1", map.MapCoords);
            var hands = entities.System<SharedHandsSystem>();
            Assert.That(hands.TryPickupAnyHand(user, rod), Is.True);
            Assert.That(hands.TryPickupAnyHand(user, cloth), Is.True);

            task = entities.System<ConstructionSystem>()
                .TryStartItemConstruction("N14WeaponCleaningRodRecipe", user);
        });

        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(60);
        while (task == null || !task.IsCompleted)
        {
            if (DateTime.UtcNow > deadline)
                Assert.Fail("Cleaning rod crafting never completed");

            await pair.RunTicksSync(1);
        }

#pragma warning disable RA0004 // Task is known completed by the loop above.
        Assert.That(task.Result, Is.True,
            "1x MetalRod (metal rod) + 1x Cloth must produce the weapon cleaning rod");
#pragma warning restore RA0004

        await pair.CleanReturnAsync();
    }
}
