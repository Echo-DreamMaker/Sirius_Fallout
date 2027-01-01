// #Sirius Add: entry point for content-side 4-layer tile rendering.
using System.Collections.Generic;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared;
using Robust.Shared.Configuration;
using Robust.Shared.GameObjects;
using Robust.Shared.IoC;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;

namespace Content.Client._Sirius.Tiles;

/// <summary>
/// #Sirius Add: owns the layered tile atlas and registers overlays that reproduce
/// the 4-layer tile visuals without patching Robust.Client.
/// </summary>
public sealed class LayeredTileSystem : EntitySystem
{
    [Dependency] private readonly IOverlayManager _overlays = default!;
    [Dependency] private readonly IPrototypeManager _protos = default!;
    [Dependency] private readonly IConfigurationManager _cfg = default!;
    [Dependency] private readonly ITileDefinitionManager _tileDefs = default!;
    [Dependency] private readonly IPlayerManager _player = default!;
    [Dependency] private readonly ILightManager _light = default!;

    public IPlayerManager Player => _player;
    public ILightManager Light => _light;

    public LayeredTileAtlas Atlas { get; } = new();
    public ShaderInstance? OccludedShader { get; private set; }

    public SharedMapSystem MapSystem => EntityManager.System<SharedMapSystem>();
    public SharedTransformSystem TransformSystem => EntityManager.System<SharedTransformSystem>();
    public EntityLookupSystem LookupSystem => EntityManager.System<EntityLookupSystem>();
    public ITileDefinitionManager TileDefs => _tileDefs;
    public IEntityManager EntManager => EntityManager;

    private List<Entity<MapGridComponent>> _grids = new();
    public ref List<Entity<MapGridComponent>> Grids => ref _grids;

    private LowerTileOverlay? _lowerOverlay;
    private SurfaceLayerGridOverlay? _surfaceOverlay;
    private RoofTileOverlay? _roofOverlay;

    public override void Initialize()
    {
        base.Initialize();

        IoCManager.InjectDependencies(Atlas);
        Atlas.Initialize();
        OccludedShader = _protos.Index<ShaderPrototype>("SiriusRoofOccluded").Instance();

        // #Sirius: disable engine edge pass; SurfaceLayerGridOverlay draws edges for all layers.
        _cfg.SetCVar(CVars.RenderTileEdges, false);

        _lowerOverlay = new LowerTileOverlay(this);
        _surfaceOverlay = new SurfaceLayerGridOverlay(this);
        _roofOverlay = new RoofTileOverlay(this);

        _overlays.AddOverlay(_lowerOverlay);
        _overlays.AddOverlay(_surfaceOverlay);
        _overlays.AddOverlay(_roofOverlay);
    }

    public override void Shutdown()
    {
        if (_lowerOverlay != null)
            _overlays.RemoveOverlay(_lowerOverlay);
        if (_surfaceOverlay != null)
            _overlays.RemoveOverlay(_surfaceOverlay);
        if (_roofOverlay != null)
            _overlays.RemoveOverlay(_roofOverlay);

        Atlas.Shutdown();
        base.Shutdown();
    }
}
