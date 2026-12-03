// #Sirius Add — regression coverage for open barrels.
//
// An open barrel is both RefillableSolution and DrainableSolution, so clicking an
// empty bucket on it used to run the "pour into target" branch of
// SolutionTransferSystem and transfer zero: barrels could be filled but never
// emptied. These tests pin both directions.
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.FixedPoint;
using Content.Shared.Interaction;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Sirius.Fluids;

[TestFixture]
public sealed class BarrelTransferRegressionTest
{
    private const string BucketProto = "Bucket";
    private const string FullBarrelProto = "N14BlueBarrelFull";
    private const string EmptyBarrelProto = "N14BlueBarrelOpen";
    private const string HumanProto = "MobHuman";

    [Test]
    public async Task EmptyBucketDrainsOpenBarrel()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entMan = server.ResolveDependency<IEntityManager>();
        var solutions = entMan.System<SharedSolutionContainerSystem>();

        await server.WaitAssertion(() =>
        {
            var user = entMan.SpawnEntity(HumanProto, map.GridCoords);
            var bucket = entMan.SpawnEntity(BucketProto, map.GridCoords);
            var barrel = entMan.SpawnEntity(FullBarrelProto, map.GridCoords);

            Assert.That(solutions.TryGetSolution(bucket, "bucket", out _, out var bucketSolution), Is.True);
            Assert.That(solutions.TryGetSolution(barrel, "barrel", out _, out var barrelSolution), Is.True);
            Assert.That(barrelSolution.Volume, Is.EqualTo(FixedPoint2.New(500)),
                "the full barrel prototype must start with 500u of water");

            entMan.EventBus.RaiseLocalEvent(bucket,
                new AfterInteractEvent(user, bucket, barrel, map.GridCoords, true));

            Assert.That(bucketSolution.Volume, Is.EqualTo(FixedPoint2.New(250)),
                "an empty bucket clicked on a full barrel must take as much water as it can hold");
            Assert.That(barrelSolution.Volume, Is.EqualTo(FixedPoint2.New(250)),
                "the barrel must lose exactly the water the bucket took");

            // A full bucket must still pour back into a barrel (normal transfer behaviour),
            // rather than the two directions fighting over repeated clicks.
            entMan.EventBus.RaiseLocalEvent(bucket,
                new AfterInteractEvent(user, bucket, barrel, map.GridCoords, true));

            Assert.That(bucketSolution.Volume, Is.EqualTo(FixedPoint2.New(150)),
                "a filled bucket must pour its transfer amount back into the barrel");
            Assert.That(barrelSolution.Volume, Is.EqualTo(FixedPoint2.New(350)),
                "the barrel must gain the water poured back from the bucket");
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task FilledBucketRefillsOpenBarrel()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entMan = server.ResolveDependency<IEntityManager>();
        var solutions = entMan.System<SharedSolutionContainerSystem>();

        await server.WaitAssertion(() =>
        {
            var user = entMan.SpawnEntity(HumanProto, map.GridCoords);
            var bucket = entMan.SpawnEntity(BucketProto, map.GridCoords);
            var barrel = entMan.SpawnEntity(EmptyBarrelProto, map.GridCoords);

            Assert.That(solutions.TryGetSolution(bucket, "bucket", out var bucketEnt, out var bucketSolution), Is.True);
            Assert.That(solutions.TryGetSolution(barrel, "barrel", out _, out var barrelSolution), Is.True);
            Assert.That(barrelSolution.Volume, Is.EqualTo(FixedPoint2.Zero),
                "the empty barrel prototype must start dry");

            var water = new Solution();
            water.AddReagent("Water", FixedPoint2.New(100));
            Assert.That(solutions.TryAddSolution(bucketEnt.Value, water), Is.True);

            entMan.EventBus.RaiseLocalEvent(bucket,
                new AfterInteractEvent(user, bucket, barrel, map.GridCoords, true));

            Assert.That(barrelSolution.Volume, Is.EqualTo(FixedPoint2.New(100)),
                "a filled bucket must still be able to pour into an open barrel");
            Assert.That(bucketSolution.Volume, Is.EqualTo(FixedPoint2.Zero),
                "the bucket must be emptied by pouring into the barrel");
        });

        await pair.CleanReturnAsync();
    }
}
