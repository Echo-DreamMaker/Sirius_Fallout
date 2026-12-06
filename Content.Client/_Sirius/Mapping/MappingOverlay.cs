using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Enums;
using Robust.Shared.Prototypes;
using static Content.Client.Mapping.MappingState;

namespace Content.Client.Mapping;

public sealed class MappingOverlay : Overlay
{
    private static readonly ProtoId<ShaderPrototype> UnshadedShader = "unshaded";
    [Dependency] private readonly IEntityManager _entities = default!;
    [Dependency] private readonly IPrototypeManager _prototypes = default!;
    private readonly SpriteSystem _sprite;
    private readonly EntityLookupSystem _lookup;
    private readonly SharedTransformSystem _transform;
    private readonly Dictionary<EntityUid, Color> _oldColors = new();

    private static readonly Color SelectionFill = Color.FromHex("#3FA7FF33");
    private static readonly Color SelectionBorder = Color.FromHex("#3FA7FFFF");
    private static readonly Color SelectionEntityBorder = Color.FromHex("#7FE3FFFF");

    private readonly MappingState _state;
    private readonly ShaderInstance _shader;

    public override OverlaySpace Space => OverlaySpace.WorldSpace;

    public MappingOverlay(MappingState state)
    {
        IoCManager.InjectDependencies(this);

        _sprite = _entities.System<SpriteSystem>();
        _lookup = _entities.System<EntityLookupSystem>();
        _transform = _entities.System<SharedTransformSystem>();

        _state = state;
        _shader = _prototypes.Index(UnshadedShader).Instance();
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        foreach (var (id, color) in _oldColors)
        {
            if (_entities.TryGetComponent(id, out SpriteComponent? sprite))
                _sprite.SetColor((id, sprite), color);
        }
        _oldColors.Clear();

        var handle = args.WorldHandle;
        handle.UseShader(_shader);

        switch (_state.Meta.State)
        {
            case CursorState.Tile:
                {
                    if (_state.GetHoveredTileBox2() is { } box)
                        args.WorldHandle.DrawRect(box, _state.Meta.Color);

                    break;
                }
            case CursorState.Entity:
                {
                    if (_state.GetHoveredEntity() is { } entity &&
                        _entities.TryGetComponent(entity, out SpriteComponent? sprite))
                    {
                        _oldColors[entity] = sprite.Color;
                        _sprite.SetColor((entity, sprite), _state.Meta.Color);
                    }

                    break;
                }
            case CursorState.EntityOrTile:
                {
                    if (_state.GetHoveredEntity() is { } entity &&
                        _entities.TryGetComponent(entity, out SpriteComponent? sprite))
                    {
                        _oldColors[entity] = sprite.Color;
                        _sprite.SetColor((entity, sprite), _state.Meta.Color);
                    }
                    else if (_state.GetHoveredTileBox2() is { } box)
                    {
                        args.WorldHandle.DrawRect(box, _state.Meta.SecondColor ?? _state.Meta.Color);
                    }

                    break;
                }
        }

        // Sirius edit start - multi-entity selection feedback
        if (_state.TryGetSelectionDrag(out var dragMap, out var dragBox) && dragMap == args.MapId)
        {
            handle.DrawRect(dragBox, SelectionFill);
            handle.DrawRect(dragBox, SelectionBorder, filled: false);
        }

        if (args.MapId != Robust.Shared.Map.MapId.Nullspace)
        {
            foreach (var uid in _state.GetSelectedEntities())
            {
                if (!_entities.TryGetComponent<TransformComponent>(uid, out var xform) ||
                    xform.MapID != args.MapId)
                {
                    continue;
                }

                handle.DrawRect(_lookup.GetWorldAABB(uid, xform), SelectionEntityBorder, filled: false);
            }
        }
        // Sirius edit end

        handle.UseShader(null);
    }
}
