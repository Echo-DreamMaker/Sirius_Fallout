// #Sirius Add: batched quad rendering for 4-layer tiles, edges and corners.
using System;
using System.Collections.Generic;
using System.Numerics;
using Robust.Client.Graphics;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;

namespace Content.Client._Sirius.Tiles;

/// <summary>
/// #Sirius Add: builds textured quads with per-vertex alpha, matching Clyde's chunk mesh
/// geometry (rotation/mirroring, UVs and triangle winding) via public drawing APIs.
/// </summary>
public sealed class TileQuadBatch
{
    private const int MaxVertices = 65532; // ushort indices: 16383 quads per draw call.

    private readonly DrawingHandleWorld _handle;
    private readonly Texture _texture;
    private readonly List<DrawVertexUV2DColor> _vertices = new();
    private readonly List<ushort> _indices = new();

    public TileQuadBatch(DrawingHandleWorld handle, Texture texture)
    {
        _handle = handle;
        _texture = texture;
    }

    public void AddQuad(Box2 local, Box2 uv, Color color, int rotationMirroring = 0)
    {
        if (_vertices.Count + 4 > MaxVertices)
            Flush();

        var (rLeftBottom, rRightBottom, rRightTop, rLeftTop) = RotateUv(uv, rotationMirroring);

        var baseIndex = (ushort) _vertices.Count;
        _vertices.Add(new DrawVertexUV2DColor(local.BottomLeft, new Vector2(rLeftBottom.Item1, rLeftBottom.Item2), color));
        _vertices.Add(new DrawVertexUV2DColor(local.BottomRight, new Vector2(rRightBottom.Item1, rRightBottom.Item2), color));
        _vertices.Add(new DrawVertexUV2DColor(local.TopRight, new Vector2(rRightTop.Item1, rRightTop.Item2), color));
        _vertices.Add(new DrawVertexUV2DColor(local.TopLeft, new Vector2(rLeftTop.Item1, rLeftTop.Item2), color));

        _indices.Add(baseIndex);
        _indices.Add((ushort) (baseIndex + 1));
        _indices.Add((ushort) (baseIndex + 2));
        _indices.Add(baseIndex);
        _indices.Add((ushort) (baseIndex + 2));
        _indices.Add((ushort) (baseIndex + 3));
    }

    public void Flush()
    {
        if (_vertices.Count == 0)
            return;

        // DrawPrimitives with DrawVertexUV2DColor is a direct cast to Clyde's Vertex2D.
        _handle.DrawPrimitives(DrawPrimitiveTopology.TriangleList, _texture,
            _indices.ToArray(), _vertices.ToArray());

        _vertices.Clear();
        _indices.Clear();
    }

    private static ((float, float) LeftBottom, (float, float) RightBottom, (float, float) RightTop, (float, float) LeftTop)
        RotateUv(Box2 region, int rotationMirroring)
    {
        var rLeftBottom = (region.Left, region.Bottom);
        var rRightBottom = (region.Right, region.Bottom);
        var rRightTop = (region.Right, region.Top);
        var rLeftTop = (region.Left, region.Top);

        // The vertices must be changed if there's any rotation or mirroring to the tile
        if (rotationMirroring != 0)
        {
            // Rotate the tile
            for (var r = 0; r < rotationMirroring % 4; r++)
                (rLeftBottom, rRightBottom, rRightTop, rLeftTop) =
                    (rLeftTop, rLeftBottom, rRightBottom, rRightTop);

            // Mirror on the x-axis
            if (rotationMirroring >= 4)
            {
                if (rotationMirroring % 2 == 0)
                {
                    rLeftBottom = (rLeftBottom.Item1.Equals(region.Left) ? region.Right : region.Left, rLeftBottom.Item2);
                    rRightBottom = (rRightBottom.Item1.Equals(region.Left) ? region.Right : region.Left, rRightBottom.Item2);
                    rRightTop = (rRightTop.Item1.Equals(region.Left) ? region.Right : region.Left, rRightTop.Item2);
                    rLeftTop = (rLeftTop.Item1.Equals(region.Left) ? region.Right : region.Left, rLeftTop.Item2);
                }
                else
                {
                    rLeftBottom = (rLeftBottom.Item1, rLeftBottom.Item2.Equals(region.Bottom) ? region.Top : region.Bottom);
                    rRightBottom = (rRightBottom.Item1, rRightBottom.Item2.Equals(region.Bottom) ? region.Top : region.Bottom);
                    rRightTop = (rRightTop.Item1, rRightTop.Item2.Equals(region.Bottom) ? region.Top : region.Bottom);
                    rLeftTop = (rLeftTop.Item1, rLeftTop.Item2.Equals(region.Bottom) ? region.Top : region.Bottom);
                }
            }
        }

        return (rLeftBottom, rRightBottom, rRightTop, rLeftTop);
    }
}

/// <summary>
/// #Sirius Add: draws one tile layer (and its edges/corners) for a grid using the content atlas.
/// </summary>
public static class LayeredTileRenderer
{
    public static void DrawLayer(
        DrawingHandleWorld handle,
        LayeredTileAtlas atlas,
        ITileDefinitionManager tileDefs,
        SharedMapSystem maps,
        EntityLookupSystem lookup,
        EntityUid gridUid,
        MapGridComponent grid,
        Box2 bounds,
        TileLayer layer,
        bool drawMainTiles,
        bool roofEdgeMode)
    {
        var batch = new TileQuadBatch(handle, atlas.Atlas);
        var enlarged = bounds.Enlarged(1.5f);

        if (drawMainTiles)
        {
            var tileEnumerator = maps.GetTilesIntersecting(gridUid, grid, enlarged);
            while (tileEnumerator.MoveNext(out var tileRef))
            {
                var data = GetLayerData(maps, gridUid, grid, tileRef.GridIndices, layer);
                if (data.IsEmpty)
                    continue;

                var tile = data.ToTile();
                var regionMaybe = atlas.GetRegion(tile);
                var region = regionMaybe != null && regionMaybe.Length > tile.Variant
                    ? regionMaybe[tile.Variant]
                    : atlas.ErrorRegion;

                var rotationMirroring = tileDefs.TryGetDefinition(tile.TypeId, out var tileDef) && tileDef.AllowRotationMirror
                    ? tile.RotationMirroring
                    : 0;

                batch.AddQuad(lookup.GetLocalBounds(tileRef, grid.TileSize), region,
                    Color.White.WithAlpha(data.Alpha / 255f), rotationMirroring);
            }
        }

        // Edges and corners against neighbors on the same layer.
        var edgeEnumerator = maps.GetTilesIntersecting(gridUid, grid, enlarged, ignoreEmpty: false);
        while (edgeEnumerator.MoveNext(out var tileRef))
        {
            var own = GetLayerData(maps, gridUid, grid, tileRef.GridIndices, layer);
            tileDefs.TryGetDefinition(own.TypeId, out var ownDef);

            for (var nx = -1; nx <= 1; nx++)
            {
                for (var ny = -1; ny <= 1; ny++)
                {
                    if (nx == 0 && ny == 0)
                        continue;

                    var neighbor = GetLayerData(maps, gridUid, grid, tileRef.GridIndices + new Vector2i(nx, ny), layer);
                    var direction = new Vector2i(nx, ny).AsDirection().GetOpposite();

                    int edgeTypeId;
                    if (neighbor.IsEmpty)
                    {
                        // #Sirius: roof tiles draw their own edge/corner where they meet empty roof.
                        if (!roofEdgeMode || own.IsEmpty || ownDef == null || ownDef.EdgeSprites.Count == 0)
                            continue;

                        edgeTypeId = own.TypeId;
                    }
                    else
                    {
                        if (!tileDefs.TryGetDefinition(neighbor.TypeId, out var neighborDef) ||
                            neighborDef.EdgeSprites.Count == 0 ||
                            ownDef == null ||
                            neighborDef.EdgeSpritePriority <= ownDef.EdgeSpritePriority)
                            continue;

                        edgeTypeId = neighbor.TypeId;
                    }

                    var edgeRegions = atlas.GetRegion(edgeTypeId, direction);
                    if (edgeRegions == null || edgeRegions.Length == 0)
                        continue;

                    batch.AddQuad(lookup.GetLocalBounds(tileRef, grid.TileSize), edgeRegions[0],
                        Color.White.WithAlpha(own.Alpha / 255f));
                }
            }
        }

        batch.Flush();
    }

    private static TileLayerData GetLayerData(
        SharedMapSystem maps,
        EntityUid gridUid,
        MapGridComponent grid,
        Vector2i indices,
        TileLayer layer)
    {
        if (layer == TileLayer.Surface)
        {
            var alpha = maps.GetTileLayer(gridUid, grid, indices, TileLayer.Surface).Alpha;
            return maps.TryGetTileRef(gridUid, grid, indices, out var tileRef)
                ? new TileLayerData(tileRef.Tile, alpha)
                : TileLayerData.Empty;
        }

        return maps.GetTileLayer(gridUid, grid, indices, layer);
    }
}
