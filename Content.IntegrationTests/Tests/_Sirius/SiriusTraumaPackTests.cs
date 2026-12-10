// #Sirius Add: trauma pack worn in the back slot, activation injects contents gradually (~1u/s).
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.FixedPoint;
using Content.Shared.Inventory;
using Content.Shared.Item.ItemToggle;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._Sirius;

[TestFixture]
public sealed class SiriusTraumaPackTests
{
    [Test]
    public async Task WornTraumaPackInjectsContentsGradually()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entMan = server.ResolveDependency<IEntityManager>();

        EntityUid human = default;
        EntityUid pack = default;

        await server.WaitPost(() =>
        {
            human = entMan.SpawnEntity("MobHuman", map.MapCoords);
            pack = entMan.SpawnEntity("N14Traumapack", map.MapCoords);

            var inventory = entMan.System<InventorySystem>();
            Assert.That(inventory.TryEquip(human, pack, "back"), Is.True, "trauma pack must be equippable in the back slot");
        });

        var toggle = entMan.System<ItemToggleSystem>();
        var solutions = entMan.System<SharedSolutionContainerSystem>();

        await server.WaitPost(() => Assert.That(toggle.TryActivate(pack), Is.True, "worn trauma pack must be activatable"));

        FixedPoint2 startVolume = default;
        await server.WaitAssertion(() =>
        {
            Assert.That(solutions.TryGetSolution(pack, "food", out _, out var solution), Is.True);
            startVolume = solution.Volume;
            Assert.That(startVolume, Is.EqualTo(FixedPoint2.New(30)));
        });

        // Run 5 seconds at the server tick rate.
        var seconds = 5;
        await pair.RunTicksSync(server.Timing.TickRate * seconds);

        await server.WaitAssertion(() =>
        {
            Assert.That(solutions.TryGetSolution(pack, "food", out _, out var solution), Is.True);
            var injected = startVolume - solution.Volume;
            // ~1 unit per second -> ~5 units injected in 5 seconds; allow slack for tick boundaries.
            Assert.That((float) injected, Is.EqualTo(seconds).Within(0.5f),
                $"expected ~{seconds}u injected in {seconds}s at 1u/s, got {injected}");
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task UnwornTraumaPackCannotBeActivated()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entMan = server.ResolveDependency<IEntityManager>();

        EntityUid pack = default;
        await server.WaitPost(() => pack = entMan.SpawnEntity("N14Traumapack", map.MapCoords));

        var toggle = entMan.System<ItemToggleSystem>();
        await server.WaitAssertion(() => Assert.That(toggle.TryActivate(pack), Is.False, "trauma pack must not activate while not worn"));

        await pair.CleanReturnAsync();
    }
}
