using System.Numerics;
using Content.Shared.Ghost;
using Content.Shared.Light.Components;
using Content.Shared.Light.EntitySystems;
using Robust.Client.Graphics;
using Robust.Client.Map;
using Robust.Client.Player;
using Robust.Shared.Enums;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;

namespace Content.Client.Light;

public sealed class RoofOverlay : Overlay
{
    private readonly IEntityManager _entManager;
    [Dependency] private readonly IOverlayManager _overlay = default!;
    [Dependency] private readonly IPlayerManager _player = default!;
    [Dependency] private readonly ITileDefinitionManager _tileDefManager = default!;

    private readonly EntityLookupSystem _lookup;
    private readonly SharedMapSystem _mapSystem;
    private readonly SharedRoofSystem _roof = default!;
    private readonly SharedTransformSystem _xformSystem;

    private List<Entity<MapGridComponent>> _grids = new();

    // Sirius: RoofComponent darkens the lighting buffer; roof tiles are drawn only on FOV-occluded pixels.
    public override OverlaySpace Space => OverlaySpace.BeforeLighting | OverlaySpace.WorldSpaceAboveFOV;

    public const int ContentZIndex = BeforeLightTargetOverlay.ContentZIndex + 1;

    public RoofOverlay(IEntityManager entManager)
    {
        _entManager = entManager;
        IoCManager.InjectDependencies(this);

        _lookup = _entManager.System<EntityLookupSystem>();
        _mapSystem = _entManager.System<SharedMapSystem>();
        _roof = _entManager.System<SharedRoofSystem>();
        _xformSystem = _entManager.System<SharedTransformSystem>();

        ZIndex = ContentZIndex;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        if (args.Viewport.Eye == null)
            return;

        // Sirius: ghosts that ignore occlusion (FOV off) should not see roof tiles.
        // When a ghost switches display to player-like (FOV on), roof is rendered the same way as for a player.
        if (_entManager.HasComponent<GhostComponent>(_player.LocalEntity) &&
            !args.Viewport.Eye.DrawFov)
        {
            return;
        }

        if (args.Space == OverlaySpace.BeforeLighting)
        {
            DrawRoofDarkening(args);
        }
        else if (args.Space == OverlaySpace.WorldSpaceAboveFOV)
        {
            DrawRoofTiles(args);
        }
    }

    private void DrawRoofDarkening(in OverlayDrawArgs args)
    {
        var viewport = args.Viewport;
        var eye = viewport.Eye!;
        var worldHandle = args.WorldHandle;
        var lightoverlay = _overlay.GetOverlay<BeforeLightTargetOverlay>();
        var bounds = lightoverlay.EnlargedBounds;
        var target = lightoverlay.EnlargedLightTarget;

        _grids.Clear();
        _mapSystem.FindGridsIntersecting(args.MapId, bounds, ref _grids);

        for (var i = _grids.Count - 1; i >= 0; i--)
        {
            if (!_entManager.HasComponent<RoofComponent>(_grids[i].Owner))
                _grids.RemoveAt(i);
        }

        if (_grids.Count == 0)
            return;

        var lightScale = viewport.LightRenderTarget.Size / (Vector2) viewport.Size;
        var scale = viewport.RenderScale / (Vector2.One / lightScale);

        worldHandle.RenderInRenderTarget(target, () =>
        {
            foreach (var grid in _grids)
            {
                if (!_entManager.TryGetComponent(grid.Owner, out RoofComponent? roof))
                    continue;

                var invMatrix = target.GetWorldToLocalMatrix(eye, scale);
                var gridMatrix = _xformSystem.GetWorldMatrix(grid.Owner);
                var matty = Matrix3x2.Multiply(gridMatrix, invMatrix);

                worldHandle.SetTransform(matty);

                var tileEnumerator = _mapSystem.GetTilesEnumerator(grid.Owner, grid, bounds);
                var roofEnt = (grid.Owner, grid.Comp, roof);

                // Due to stencilling we essentially draw on unrooved tiles
                while (tileEnumerator.MoveNext(out var tileRef))
                {
                    if (!_roof.IsRooved(roofEnt, tileRef.GridIndices))
                        continue;

                    var local = _lookup.GetLocalBounds(tileRef, grid.Comp.TileSize);
                    worldHandle.DrawRect(local, roof.Color);
                }
            }
        }, null);

        worldHandle.SetTransform(Matrix3x2.Identity);
    }

    private void DrawRoofTiles(in OverlayDrawArgs args)
    {
        // Sirius: this pass is stencil-clipped by the engine to FOV-occluded pixels (stencil == 1),
        // so roof tiles appear only where the occluder hides them and vanish together with it.
        var clydeTile = _tileDefManager as IClydeTileDefinitionManager;
        if (clydeTile == null)
            return;

        var worldHandle = args.WorldHandle;
        var bounds = args.WorldAABB.Enlarged(1.5f);

        _grids.Clear();
        _mapSystem.FindGridsIntersecting(args.MapId, bounds, ref _grids);
        if (_grids.Count == 0)
            return;

        foreach (var grid in _grids)
        {
            worldHandle.SetTransform(_xformSystem.GetWorldMatrix(grid.Owner));
            var tileEnumerator = _mapSystem.GetTilesEnumerator(grid.Owner, grid, bounds);

            while (tileEnumerator.MoveNext(out var tileRef))
            {
                var roofTile = _mapSystem.GetTileLayer(grid.Owner, grid.Comp, tileRef.GridIndices, TileLayer.Roof);
                if (roofTile.IsEmpty)
                    continue;

                var local = _lookup.GetLocalBounds(tileRef, grid.Comp.TileSize);
                var alpha = Color.White.WithAlpha(roofTile.Alpha / 255f);
                var tile = roofTile.ToTile();
                var regionMaybe = clydeTile.TileAtlasRegion(tile);
                if (regionMaybe != null && regionMaybe.Length > tile.Variant)
                {
                    DrawAtlasRegion(worldHandle, clydeTile.TileTextureAtlas, regionMaybe[tile.Variant], local, alpha);
                }

                _tileDefManager.TryGetDefinition(roofTile.TypeId, out var roofDef);

                // Sirius: draw edges/corners of roof tiles, including contact with space (empty roof layer).
                for (var nx = -1; nx <= 1; nx++)
                {
                    for (var ny = -1; ny <= 1; ny++)
                    {
                        if (nx == 0 && ny == 0)
                            continue;

                        var neighborIndices = tileRef.GridIndices + new Vector2i(nx, ny);
                        var neighbor = _mapSystem.GetTileLayer(grid.Owner, grid.Comp, neighborIndices, TileLayer.Roof);
                        var direction = new Vector2i(nx, ny).AsDirection().GetOpposite();

                        int edgeTypeId;
                        if (neighbor.IsEmpty)
                        {
                            // Contact with space: draw our own roof tile's edge/corner sprite.
                            if (roofDef == null || roofDef.EdgeSprites.Count == 0)
                                continue;

                            edgeTypeId = roofTile.TypeId;
                        }
                        else
                        {
                            if (roofTile.TypeId == neighbor.TypeId ||
                                !_tileDefManager.TryGetDefinition(neighbor.TypeId, out var neighborDef) ||
                                neighborDef.EdgeSprites.Count == 0 ||
                                roofDef == null ||
                                neighborDef.EdgeSpritePriority <= roofDef.EdgeSpritePriority)
                            {
                                continue;
                            }

                            edgeTypeId = neighbor.TypeId;
                        }

                        var edgeRegionMaybe = clydeTile.TileAtlasRegion(edgeTypeId, direction);
                        if (edgeRegionMaybe == null)
                            continue;

                        DrawAtlasRegion(worldHandle, clydeTile.TileTextureAtlas, edgeRegionMaybe[0], local, alpha);
                    }
                }
            }
        }

        worldHandle.SetTransform(Matrix3x2.Identity);
    }

    private static void DrawAtlasRegion(DrawingHandleWorld handle, Texture atlas, Box2 uv, Box2 local, Color color)
    {
        var subRegion = new UIBox2(
            uv.Left * atlas.Width,
            atlas.Height - uv.Top * atlas.Height,
            uv.Right * atlas.Width,
            atlas.Height - uv.Bottom * atlas.Height);

        handle.DrawTextureRectRegion(atlas, local, color, subRegion);
    }
}
