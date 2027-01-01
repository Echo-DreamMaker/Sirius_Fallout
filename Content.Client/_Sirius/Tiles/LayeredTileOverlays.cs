// #Sirius Add: world overlays for 4-layer tile rendering.
using System.Numerics;
using Content.Shared.Ghost;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Enums;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;

namespace Content.Client._Sirius.Tiles;

/// <summary>
/// #Sirius Add: draws the Lower layer underneath grid surface tiles.
/// </summary>
public sealed class LowerTileOverlay : Overlay
{
    private readonly LayeredTileSystem _system;

    public override OverlaySpace Space => OverlaySpace.WorldSpaceBelowWorld;

    public LowerTileOverlay(LayeredTileSystem system)
    {
        _system = system;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        var bounds = args.WorldAABB.Enlarged(1.5f);
        _system.Grids.Clear();
        _system.MapSystem.FindGridsIntersecting(args.MapId, bounds, ref _system.Grids);

        foreach (var grid in _system.Grids)
        {
            args.WorldHandle.SetTransform(_system.TransformSystem.GetWorldMatrix(grid.Owner));
            LayeredTileRenderer.DrawLayer(args.WorldHandle, _system.Atlas, _system.TileDefs,
                _system.MapSystem, _system.LookupSystem, grid.Owner, grid.Comp, bounds,
                TileLayer.Lower, drawMainTiles: true, roofEdgeMode: false);
        }

        args.WorldHandle.SetTransform(Matrix3x2.Identity);
    }
}

/// <summary>
/// #Sirius Add: draws Surface layer edges and the OnSurface layer right after the engine's
/// chunk mesh (and before entities), replacing Clyde's per-layer edge/vertex-alpha pass.
/// </summary>
public sealed class SurfaceLayerGridOverlay : GridOverlay
{
    private readonly LayeredTileSystem _system;

    public SurfaceLayerGridOverlay(LayeredTileSystem system)
    {
        _system = system;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        var bounds = args.WorldAABB.Enlarged(1.5f);
        args.WorldHandle.SetTransform(_system.TransformSystem.GetWorldMatrix(Grid.Owner));

        LayeredTileRenderer.DrawLayer(args.WorldHandle, _system.Atlas, _system.TileDefs,
            _system.MapSystem, _system.LookupSystem, Grid.Owner, Grid.Comp, bounds,
            TileLayer.Surface, drawMainTiles: false, roofEdgeMode: false);

        LayeredTileRenderer.DrawLayer(args.WorldHandle, _system.Atlas, _system.TileDefs,
            _system.MapSystem, _system.LookupSystem, Grid.Owner, Grid.Comp, bounds,
            TileLayer.OnSurface, drawMainTiles: true, roofEdgeMode: false);

        args.WorldHandle.SetTransform(Matrix3x2.Identity);
        RequiresFlush = true;
    }
}

/// <summary>
/// #Sirius Add: draws Roof layer tiles only on FOV-occluded pixels, using a stencil shader.
/// Replaces the engine's WorldSpaceAboveFOV overlay space without changing Robust.Client.
/// </summary>
public sealed class RoofTileOverlay : Overlay
{
    private readonly LayeredTileSystem _system;

    public override OverlaySpace Space => OverlaySpace.WorldSpace;

    public RoofTileOverlay(LayeredTileSystem system)
    {
        _system = system;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        var eye = args.Viewport.Eye;
        if (eye == null || _system.OccludedShader == null)
            return;

        // #Sirius: ghosts that ignore occlusion (FOV off) should not see roof tiles.
        if (_system.EntManager.HasComponent<GhostComponent>(_system.Player.LocalEntity) &&
            !eye.DrawFov)
        {
            return;
        }

        // ApplyFovToBuffer must have populated the stencil buffer for this frame.
        if (!_system.Light.Enabled || !_system.Light.DrawHardFov || !eye.DrawLight || !eye.DrawFov)
            return;

        var mapUid = _system.MapSystem.GetMap(args.MapId);
        if (!_system.EntManager.TryGetComponent(mapUid, out MapComponent? mapComp) ||
            !mapComp.LightingEnabled)
        {
            return;
        }

        var handle = args.WorldHandle;
        handle.UseShader(_system.OccludedShader);
        try
        {
            var bounds = args.WorldAABB.Enlarged(1.5f);
            _system.Grids.Clear();
            _system.MapSystem.FindGridsIntersecting(args.MapId, bounds, ref _system.Grids);

            foreach (var grid in _system.Grids)
            {
                handle.SetTransform(_system.TransformSystem.GetWorldMatrix(grid.Owner));
                LayeredTileRenderer.DrawLayer(handle, _system.Atlas, _system.TileDefs,
                    _system.MapSystem, _system.LookupSystem, grid.Owner, grid.Comp, bounds,
                    TileLayer.Roof, drawMainTiles: true, roofEdgeMode: true);
            }
        }
        finally
        {
            handle.SetTransform(Matrix3x2.Identity);
            handle.UseShader(null);
        }
    }
}
