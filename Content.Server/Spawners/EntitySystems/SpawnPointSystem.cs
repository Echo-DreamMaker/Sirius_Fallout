using Content.Server.GameTicking;
using Content.Server.Spawners.Components;
using Content.Server.Station.Systems;
using Content.Shared.Roles;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server.Spawners.EntitySystems;

public sealed class SpawnPointSystem : EntitySystem
{
    [Dependency] private readonly GameTicker _gameTicker = default!;
    [Dependency] private readonly IPrototypeManager _prototypeManager = default!;
    [Dependency] private readonly IRobustRandom _random = default!;
    [Dependency] private readonly StationSystem _stationSystem = default!;
    [Dependency] private readonly StationSpawningSystem _stationSpawning = default!;

    public override void Initialize()
    {
        SubscribeLocalEvent<PlayerSpawningEvent>(OnPlayerSpawning);
    }

    private void OnPlayerSpawning(PlayerSpawningEvent args)
    {
        if (args.SpawnResult != null)
            return;

        // TODO: Cache all this if it ends up important.
        var points = EntityQueryEnumerator<SpawnPointComponent, TransformComponent>();
        var possiblePositions = new List<EntityCoordinates>();
        var jobId = args.Job?.Prototype?.Id;
        var hasRoleSpawnPoint = false;

        while (points.MoveNext(out var uid, out var spawnPoint, out var xform))
        {
            if (args.Station != null && _stationSystem.GetOwningStation(uid, xform) != args.Station)
                continue;

            // #Sirius Add - a faction fallback is only allowed when this exact
            // job has no usable spawner on the station.
            if (jobId != null && MatchesRolePoint(uid, spawnPoint, xform, args, jobId))
                hasRoleSpawnPoint = true;

            // Delta-V: Allow setting a desired SpawnPointType
            if (args.DesiredSpawnPointType != SpawnPointType.Unset)
            {
                var isMatchingJob = spawnPoint.SpawnType == SpawnPointType.Job &&
                    (args.Job == null || spawnPoint.JobId == jobId);

                switch (args.DesiredSpawnPointType)
                {
                    case SpawnPointType.Job when isMatchingJob:
                    case SpawnPointType.LateJoin when spawnPoint.SpawnType == SpawnPointType.LateJoin:
                    case SpawnPointType.Observer when spawnPoint.SpawnType == SpawnPointType.Observer:
                        possiblePositions.Add(xform.Coordinates);
                        break;
                    default:
                        continue;
                }
            }

            if (_gameTicker.RunLevel == GameRunLevel.InRound && spawnPoint.SpawnType == SpawnPointType.LateJoin)
            {
                possiblePositions.Add(xform.Coordinates);
            }

            if (_gameTicker.RunLevel != GameRunLevel.InRound &&
                spawnPoint.SpawnType == SpawnPointType.Job &&
                (args.Job == null || spawnPoint.JobId == jobId))
            {
                possiblePositions.Add(xform.Coordinates);
            }
        }

        // #Sirius Add - departments are authored highest rank first. When a job
        // has no spawner of its own, walk down the faction ladder to the nearest
        // lower rank, then back up past it to the nearest higher rank.
        if (!hasRoleSpawnPoint && jobId != null
            && TryFactionFallback(args, jobId, out var factionPositions))
        {
            possiblePositions = factionPositions;
        }

        if (possiblePositions.Count == 0)
        {
            // Ok we've still not returned, but we need to put them /somewhere/.
            // TODO: Refactor gameticker spawning code so we don't have to do this!
            var points2 = EntityQueryEnumerator<SpawnPointComponent, TransformComponent>();

            if (points2.MoveNext(out _, out var xform))
            {
                possiblePositions.Add(xform.Coordinates);
            }
            else
            {
                Log.Error("No spawn points were available!");
                return;
            }
        }

        var spawnLoc = _random.Pick(possiblePositions);

        args.SpawnResult = _stationSpawning.SpawnPlayerMob(
            spawnLoc,
            args.Job,
            args.HumanoidCharacterProfile,
            args.Station);
    }

    /// <summary>
    ///     Collects spawners of the nearest available job in the same faction.
    ///     Lower ranks are tried first, then higher ranks.
    /// </summary>
    private bool TryFactionFallback(PlayerSpawningEvent args, string jobId, out List<EntityCoordinates> positions)
    {
        positions = new List<EntityCoordinates>();

        foreach (var department in _prototypeManager.EnumeratePrototypes<DepartmentPrototype>())
        {
            var index = department.Roles.FindIndex(role => role.Id == jobId);
            if (index < 0)
                continue;

            for (var i = index + 1; i < department.Roles.Count; i++)
            {
                if (CollectRoleSpawners(args, department.Roles[i].Id, positions))
                    return true;
            }

            for (var i = index - 1; i >= 0; i--)
            {
                if (CollectRoleSpawners(args, department.Roles[i].Id, positions))
                    return true;
            }
        }

        return false;
    }

    private bool CollectRoleSpawners(PlayerSpawningEvent args, string jobId, List<EntityCoordinates> positions)
    {
        var found = false;
        var points = EntityQueryEnumerator<SpawnPointComponent, TransformComponent>();

        while (points.MoveNext(out var uid, out var spawnPoint, out var xform))
        {
            if (!MatchesRolePoint(uid, spawnPoint, xform, args, jobId))
                continue;

            positions.Add(xform.Coordinates);
            found = true;
        }

        return found;
    }

    /// <summary>
    ///     Applies the same station, desired-type and round-level filters as the
    ///     normal spawn pass, but requires the point to belong to <paramref name="jobId"/>.
    /// </summary>
    private bool MatchesRolePoint(
        EntityUid uid,
        SpawnPointComponent spawnPoint,
        TransformComponent xform,
        PlayerSpawningEvent args,
        string jobId)
    {
        if (args.Station != null && _stationSystem.GetOwningStation(uid, xform) != args.Station)
            return false;

        if (spawnPoint.JobId != jobId)
            return false;

        switch (args.DesiredSpawnPointType)
        {
            case SpawnPointType.Job:
                return spawnPoint.SpawnType == SpawnPointType.Job;
            case SpawnPointType.LateJoin:
                return spawnPoint.SpawnType == SpawnPointType.LateJoin;
            case SpawnPointType.Observer:
                return false;
            default:
                return _gameTicker.RunLevel == GameRunLevel.InRound
                    ? spawnPoint.SpawnType == SpawnPointType.LateJoin
                    : spawnPoint.SpawnType == SpawnPointType.Job;
        }
    }
}
