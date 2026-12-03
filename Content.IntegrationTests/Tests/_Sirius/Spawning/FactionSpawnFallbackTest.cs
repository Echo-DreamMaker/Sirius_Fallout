// #Sirius Add — when a role has no spawn point, use the nearest faction spawner
// by seniority: lower ranks first, then higher ranks.
using Content.Server.Spawners.Components;
using Content.Server.Station.Systems;
using Content.Shared.Preferences;
using Content.Shared.Roles.Jobs;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;

namespace Content.IntegrationTests.Tests._Sirius.Spawning;

[TestFixture]
public sealed class FactionSpawnFallbackTest
{
    [Test]
    public async Task MissingRoleUsesNearestLowerFactionSpawn()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entMan = server.ResolveDependency<IEntityManager>();

        await server.WaitAssertion(() =>
        {
            var lower = entMan.SpawnEntity(null, new MapCoordinates(10, 10, map.MapId));
            var lowerSpawn = entMan.EnsureComponent<SpawnPointComponent>(lower);
            lowerSpawn.SpawnType = SpawnPointType.Job;
            lowerSpawn.JobId = "NCRRangerMedic";

            var higher = entMan.SpawnEntity(null, new MapCoordinates(20, 20, map.MapId));
            var higherSpawn = entMan.EnsureComponent<SpawnPointComponent>(higher);
            higherSpawn.SpawnType = SpawnPointType.Job;
            higherSpawn.JobId = "NCRVeteranRanger";

            var ev = new PlayerSpawningEvent(
                new JobComponent { Prototype = "NCRRangerStandard" },
                HumanoidCharacterProfile.DefaultWithSpecies("Human"),
                null,
                SpawnPointType.Job);

            entMan.EventBus.RaiseEvent(EventSource.Local, ev);

            Assert.That(ev.SpawnResult, Is.Not.Null,
                "faction fallback should still produce a spawn");
            var pos = entMan.GetComponent<TransformComponent>(ev.SpawnResult!.Value).Coordinates;
            Assert.That(pos.Position.X, Is.EqualTo(10f).Within(0.5f),
                "the nearest lower-ranked faction spawner should win before higher-ranked ones");
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task MissingRoleFallsBackUpWhenNoLowerSpawnExists()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entMan = server.ResolveDependency<IEntityManager>();

        await server.WaitAssertion(() =>
        {
            var higher = entMan.SpawnEntity(null, new MapCoordinates(20, 20, map.MapId));
            var higherSpawn = entMan.EnsureComponent<SpawnPointComponent>(higher);
            higherSpawn.SpawnType = SpawnPointType.Job;
            higherSpawn.JobId = "NCRVeteranRanger";

            var ev = new PlayerSpawningEvent(
                new JobComponent { Prototype = "NCRRangerStandard" },
                HumanoidCharacterProfile.DefaultWithSpecies("Human"),
                null,
                SpawnPointType.Job);

            entMan.EventBus.RaiseEvent(EventSource.Local, ev);

            Assert.That(ev.SpawnResult, Is.Not.Null);
            var pos = entMan.GetComponent<TransformComponent>(ev.SpawnResult!.Value).Coordinates;
            Assert.That(pos.Position.X, Is.EqualTo(20f).Within(0.5f),
                "when no lower-ranked spawner exists, the nearest higher-ranked one should be used");
        });

        await pair.CleanReturnAsync();
    }
}
