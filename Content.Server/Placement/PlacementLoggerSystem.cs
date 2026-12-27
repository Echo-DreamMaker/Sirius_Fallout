using Content.Server.Administration.Logs;
using Content.Server._Sirius.Administration;
using Content.Shared.Database;
using Robust.Shared.Map;
using Robust.Shared.Placement;
using Robust.Shared.Player;

namespace Content.Server.Placement;

public sealed class PlacementLoggerSystem : EntitySystem
{
    [Dependency] private readonly IAdminLogManager _adminLogger = default!;
    [Dependency] private readonly ITileDefinitionManager _tileDefinitionManager = default!;
    [Dependency] private readonly ISharedPlayerManager _player = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<PlacementEntityEvent>(OnEntityPlacement);
        SubscribeLocalEvent<PlacementTileEvent>(OnTilePlacement);
    }

    private void OnEntityPlacement(PlacementEntityEvent ev)
    {
        if (ev.PlacementEventAction == PlacementEventAction.Erase)
            return;

        _player.TryGetSessionById(ev.PlacerNetUserId, out var actor);
        var actorEntity = actor?.AttachedEntity;

        var logType = ev.PlacementEventAction switch
        {
            PlacementEventAction.Create => LogType.EntitySpawn,
            _ => LogType.Action
        };

        foreach (var change in ev.Entities)
        {
            // #Sirius Add: dangerous entity spawns are always Extreme, not just High.
            string? prototype = null;
            if (change.Entity.Valid)
                prototype = MetaData(change.Entity).EntityPrototype?.ID;
            var impact = SiriusDangerousCommands.IsDangerousSpawnPrototype(prototype)
                ? LogImpact.Extreme
                : LogImpact.High;

            if (actorEntity != null)
                _adminLogger.Add(logType, impact,
                    $"{ToPrettyString(actorEntity.Value):actor} used placement system to {ev.PlacementEventAction.ToString().ToLower()} {ToPrettyString(change.Entity):subject} at {change.Coordinates}");
            else if (actor != null)
                _adminLogger.Add(logType, impact,
                    $"{actor:actor} used placement system to {ev.PlacementEventAction.ToString().ToLower()} {ToPrettyString(change.Entity):subject} at {change.Coordinates}");
            else
                _adminLogger.Add(logType, impact,
                    $"Placement system {ev.PlacementEventAction.ToString().ToLower()}ed {ToPrettyString(change.Entity):subject} at {change.Coordinates}");
        }
    }

    private void OnTilePlacement(PlacementTileEvent ev)
    {
        _player.TryGetSessionById(ev.PlacerNetUserId, out var actor);
        var actorEntity = actor?.AttachedEntity;
        var tileName = _tileDefinitionManager[ev.Tile.TypeId].Name;

        foreach (var grid in ev.Grids)
        {
            foreach (var index in grid.Indices)
            {
                if (actorEntity != null)
                    _adminLogger.Add(LogType.Tile, LogImpact.Medium,
                        $"{ToPrettyString(actorEntity.Value):actor} used placement system to set tile {tileName} at {grid.Grid}/{index}");
                else if (actor != null)
                    _adminLogger.Add(LogType.Tile, LogImpact.Medium,
                        $"{actor} used placement system to set tile {tileName} at {grid.Grid}/{index}");
                else
                    _adminLogger.Add(LogType.Tile, LogImpact.Medium,
                        $"Placement system set tile {tileName} at {grid.Grid}/{index}");
            }
        }
    }
}
