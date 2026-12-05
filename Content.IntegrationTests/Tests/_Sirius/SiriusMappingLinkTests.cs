// #Sirius Add: regression tests for runtime placement pairing of stairs and ladders.
using System.Numerics;
using Content.Server.Warps;
using Content.Shared.Teleportation.Components;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._Sirius;

[TestFixture]
public sealed class SiriusMappingLinkTests
{
    [Test]
    public async Task StairsPairWithNextPlacedStair()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();

        EntityUid first = default;
        EntityUid second = default;

        await server.WaitAssertion(() =>
        {
            first = entities.SpawnEntity("StairsBase", testMap.GridCoords);
            second = entities.SpawnEntity("StairsBase", testMap.GridCoords.Offset(new Vector2(1f, 0f)));
        });

        await server.WaitAssertion(() =>
        {
            Assert.That(entities.TryGetComponent<LinkedEntityComponent>(first, out var firstLink), Is.True);
            Assert.That(entities.TryGetComponent<LinkedEntityComponent>(second, out var secondLink), Is.True);
            Assert.Multiple(() =>
            {
                Assert.That(firstLink!.LinkedEntities, Does.Contain(second));
                Assert.That(secondLink!.LinkedEntities, Does.Contain(first));
            });
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task LadderTopAndBottomPairOnPlacement()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();

        EntityUid top = default;
        EntityUid bottom = default;

        await server.WaitAssertion(() =>
        {
            top = entities.SpawnEntity("LadderTop", testMap.GridCoords);

            Assert.That(entities.TryGetComponent<WarperComponent>(top, out var topWarper), Is.True);
            Assert.That(entities.TryGetComponent<WarpPointComponent>(top, out _), Is.True);
            Assert.That(topWarper!.ID, Is.Empty);
        });

        await server.WaitAssertion(() =>
        {
            bottom = entities.SpawnEntity("LadderBottom", testMap.GridCoords.Offset(new Vector2(0f, 1f)));

            var topWarper = entities.GetComponent<WarperComponent>(top);
            var bottomWarper = entities.GetComponent<WarperComponent>(bottom);
            var topPoint = entities.GetComponent<WarpPointComponent>(top);
            var bottomPoint = entities.GetComponent<WarpPointComponent>(bottom);

            Assert.Multiple(() =>
            {
                Assert.That(topPoint.ID, Is.Not.Empty);
                Assert.That(bottomPoint.ID, Is.Not.Empty);
                Assert.That(topWarper.ID, Is.EqualTo(bottomPoint.ID));
                Assert.That(bottomWarper.ID, Is.EqualTo(topPoint.ID));
            });
        });

        await pair.CleanReturnAsync();
    }
}
