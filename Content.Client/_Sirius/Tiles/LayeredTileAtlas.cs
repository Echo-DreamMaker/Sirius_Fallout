// #Sirius Add: content-owned tile texture atlas for 4-layer tile rendering.
// Built from public ITileDefinitionManager / Texture APIs so Robust.Client stays untouched.
using System;
using System.Collections.Generic;
using System.Linq;
using Content.Shared.Maps;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.Utility;
using Robust.Shared.ContentPack;
using Robust.Shared.IoC;
using Robust.Shared.Log;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace Content.Client._Sirius.Tiles;

/// <summary>
/// #Sirius Add: mirrors ClydeTileDefinitionManager's atlas using only public APIs.
/// Provides tile and edge/corner UV regions for content-side layered tile overlays.
/// </summary>
public sealed class LayeredTileAtlas
{
    [Dependency] private readonly IResourceManager _resources = default!;
    [Dependency] private readonly IPrototypeManager _protos = default!;
    [Dependency] private readonly ITileDefinitionManager _tileDefs = default!;
    [Dependency] private readonly ILogManager _logManager = default!;

    public Texture Atlas { get; private set; } = Texture.Transparent;
    public Box2 ErrorRegion { get; private set; }

    private Dictionary<(int Id, Direction Direction), Box2[]> _regions = new();
    private ISawmill _sawmill = default!;

    public void Initialize()
    {
        _sawmill = _logManager.GetSawmill("sirius.tiles");
        _protos.PrototypesReloaded += OnPrototypesReloaded;
        Rebuild();
    }

    public void Shutdown()
    {
        _protos.PrototypesReloaded -= OnPrototypesReloaded;
    }

    private void OnPrototypesReloaded(PrototypesReloadedEventArgs args)
    {
        if (args.WasModified<ContentTileDefinition>())
            Rebuild();
    }

    public Box2[]? GetRegion(Tile tile) => GetRegion(tile.TypeId);

    public Box2[]? GetRegion(int tileType) => GetRegion(tileType, Direction.Invalid);

    public Box2[]? GetRegion(int tileType, Direction direction) =>
        _regions.TryGetValue((tileType, direction), out var region) ? region : null;

    public void Rebuild()
    {
        var tileRegs = new Dictionary<(int Id, Direction Direction), Box2[]>();
        Atlas = Texture.Transparent;

        var defList = _tileDefs.Where(t => t.Sprite != null).ToList();
        if (defList.Count <= 0)
        {
            _regions = tileRegs;
            return;
        }

        const int tileSize = EyeManager.PixelsPerMeter;

        var tileCount = defList.Sum(x => x.Variants + x.EdgeSprites.Count) + 1;
        var dimensionX = (int) Math.Ceiling(Math.Sqrt(tileCount));
        var dimensionY = (int) Math.Ceiling((float) tileCount / dimensionX);

        var imgWidth = dimensionX * tileSize;
        var imgHeight = dimensionY * tileSize;
        var sheet = new Image<Rgba32>(imgWidth, imgHeight);
        var w = (float) sheet.Width;
        var h = (float) sheet.Height;

        // Tile 0: missing tile texture.
        {
            ErrorRegion = Box2.FromDimensions(
                0, (h - tileSize) / h,
                tileSize / w, tileSize / h);

            using var stream = _resources.ContentFileRead("/Textures/noTile.png");
            var image = Image.Load<Rgba32>(stream);
            image.Blit(new UIBox2i(0, 0, tileSize, tileSize), sheet, Vector2i.Zero);
        }

        if (imgWidth >= 2048 || imgHeight >= 2048)
            _sawmill.Warning($"Layered tile atlas is ({imgWidth} x {imgHeight}), larger than 2048 x 2048.");

        var column = 1;
        var row = 0;

        foreach (var def in defList)
        {
            var path = def.Sprite!.Value;
            using (var stream = _resources.ContentFileRead(path))
            {
                var image = Image.Load<Rgba32>(stream);

                if (image.Width != tileSize * def.Variants || image.Height != tileSize)
                    throw new NotSupportedException(
                        $"Unable to load {path}, due to being unable to use tile texture with a dimension other than {tileSize}x({tileSize} * Variants).");

                var regionList = new Box2[def.Variants];
                for (var j = 0; j < def.Variants; j++)
                {
                    var point = new Vector2i(column * tileSize, row * tileSize);
                    var box = new UIBox2i(0, 0, tileSize, tileSize).Translated(new Vector2i(j * tileSize, 0));
                    image.Blit(box, sheet, point);

                    regionList[j] = RegionFromPoint(point, tileSize, w, h);
                    BumpColumn(ref row, ref column, dimensionX);
                }

                tileRegs[(def.TileId, Direction.Invalid)] = regionList;
            }

            if (def.EdgeSprites.Count <= 0)
                continue;

            foreach (var direction in DirectionExtensions.AllDirections)
            {
                if (!def.EdgeSprites.TryGetValue(direction, out var edge))
                    continue;

                using var stream = _resources.ContentFileRead(edge);
                var image = Image.Load<Rgba32>(stream);

                if (image.Width != tileSize || image.Height != tileSize)
                    throw new NotSupportedException(
                        $"Unable to load {edge}, due to being unable to use tile texture with a dimension other than {tileSize}x{tileSize}.");

                // #Sirius Fix: mirror ImageSharp's Rotate(-angle) with allowed pixel-span APIs,
                // as ImageSharp.Processing is not whitelisted in the content sandbox.
                var quarterTurns = direction switch
                {
                    Direction.NorthEast or Direction.East => 1,
                    Direction.NorthWest or Direction.North => 2,
                    Direction.SouthWest or Direction.West => 3,
                    _ => 0
                };

                var point = new Vector2i(column * tileSize, row * tileSize);
                if (quarterTurns == 0)
                    image.Blit(new UIBox2i(0, 0, tileSize, tileSize), sheet, point);
                else
                    BlitRotated(image, sheet, point, tileSize, quarterTurns);

                tileRegs[(def.TileId, direction)] = [RegionFromPoint(point, tileSize, w, h)];
                BumpColumn(ref row, ref column, dimensionX);
            }
        }

        _regions = tileRegs;
        Atlas = Texture.LoadFromImage(sheet, "Layered Tile Atlas");
        _sawmill.Debug($"Layered tile atlas rebuilt ({imgWidth} x {imgHeight}, {tileRegs.Count} regions)");
    }

    /// <summary>
    /// #Sirius Fix: copy a tile-sized image into the atlas rotated counter-clockwise by
    /// quarterTurns * 90°, matching ImageSharp's Mutate(o => o.Rotate(-angle.Degrees)).
    /// </summary>
    private static void BlitRotated(
        Image<Rgba32> source,
        Image<Rgba32> sheet,
        Vector2i point,
        int tileSize,
        int quarterTurns)
    {
        var src = source.GetPixelSpan();
        var dst = sheet.GetPixelSpan();
        var last = tileSize - 1;

        for (var y = 0; y < tileSize; y++)
        {
            for (var x = 0; x < tileSize; x++)
            {
                var (sx, sy) = quarterTurns switch
                {
                    1 => (last - y, x),
                    2 => (last - x, last - y),
                    3 => (y, last - x),
                    _ => (x, y)
                };

                dst[(point.Y + y) * sheet.Width + point.X + x] = src[sy * tileSize + sx];
            }
        }
    }

    private static Box2 RegionFromPoint(Vector2i point, int tileSize, float w, float h) =>
        Box2.FromDimensions(point.X / w, (h - point.Y - tileSize) / h, tileSize / w, tileSize / h);

    private static void BumpColumn(ref int row, ref int column, int dimensionX)
    {
        column++;
        if (column >= dimensionX)
        {
            column = 0;
            row++;
        }
    }
}
