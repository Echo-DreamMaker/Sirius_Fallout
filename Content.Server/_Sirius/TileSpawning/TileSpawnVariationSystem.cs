// #Sirius Add: server side of the tile spawn window "Variations" toggle.
// Tiles placed by a session that enabled variations get a random sprite variant
// instead of the hardcoded variant 0 used by the engine placement manager.
using Content.Server.Administration.Managers;
using Content.Shared._Sirius.TileSpawning;
using Content.Shared.Administration;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Network;
using Robust.Shared.Placement;
using Robust.Shared.Player;
using Robust.Shared.Random;

namespace Content.Server._Sirius.TileSpawning;

/// <summary>
/// Tracks which sessions enabled the "Variations" checkbox and re-sets tiles they
/// place with a random variant out of the tile's sprite list.
/// </summary>
public sealed class TileSpawnVariationSystem : EntitySystem
{
    [Dependency] private readonly IAdminManager _adminManager = default!;
    [Dependency] private readonly IRobustRandom _random = default!;
    [Dependency] private readonly ITileDefinitionManager _tileDefinitions = default!;
    [Dependency] private readonly SharedMapSystem _maps = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;

    private readonly HashSet<NetUserId> _enabledSessions = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeNetworkEvent<TileSpawnVariationMessage>(OnVariationToggled);
        SubscribeLocalEvent<PlacementTileEvent>(OnTilePlaced);
        SubscribeLocalEvent<PlayerDetachedEvent>(OnPlayerDetached);
    }

    private void OnVariationToggled(TileSpawnVariationMessage msg, EntitySessionEventArgs args)
    {
        // The checkbox only exists in the admin tile spawn panel, which requires the spawn flag.
        if (!_adminManager.HasAdminFlag(args.SenderSession, AdminFlags.Spawn))
            return;

        if (msg.Enabled)
            _enabledSessions.Add(args.SenderSession.UserId);
        else
            _enabledSessions.Remove(args.SenderSession.UserId);
    }

    private void OnPlayerDetached(PlayerDetachedEvent args)
    {
        _enabledSessions.Remove(args.Player.UserId);
    }

    private void OnTilePlaced(PlacementTileEvent ev)
    {
        if (ev.PlacerNetUserId is not { } userId || !_enabledSessions.Contains(userId))
            return;

        if (ev.TileType == 0)
            return;

        if (!_tileDefinitions.TryGetDefinition(ev.TileType, out var definition) || definition.Variants <= 1)
            return;

        // Mirror the placement manager: use the grid the coordinates belong to, otherwise
        // look one up (the engine creates a fresh grid when placing onto empty space).
        EntityUid gridUid;
        MapGridComponent? grid;
        if (ev.Coordinates.EntityId.IsValid() && TryComp(ev.Coordinates.EntityId, out grid))
        {
            gridUid = ev.Coordinates.EntityId;
        }
        else
        {
            var mapCoordinates = _transform.ToMapCoordinates(ev.Coordinates);
            if (mapCoordinates.MapId == MapId.Nullspace ||
                !_maps.TryFindGridAt(mapCoordinates, out gridUid, out grid))
            {
                return;
            }
        }

        var indices = _maps.LocalToTile(gridUid, grid, ev.Coordinates);
        var current = _maps.GetTileRef(gridUid, grid, indices).Tile;

        // The tile may have been replaced by something else in the same tick; leave it alone.
        if (current.TypeId != ev.TileType)
            return;

        var variant = _random.NextByte(definition.Variants);
        if (current.Variant == variant)
            return;

        // Preserve the placement flags and the rotation/mirroring chosen in the panel.
        _maps.SetTile(gridUid, grid, indices,
            new Tile(current.TypeId, current.Flags, variant, current.RotationMirroring));
    }
}
