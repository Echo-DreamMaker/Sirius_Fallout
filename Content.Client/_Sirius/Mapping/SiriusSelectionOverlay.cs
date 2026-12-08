// #Sirius Add: world-space rendering for sandbox multi-entity selection.
using Robust.Client.Graphics;
using System.Numerics;
using Robust.Shared.Enums;
using Robust.Shared.GameObjects;
using Robust.Shared.IoC;
using Robust.Shared.Map;
using Robust.Shared.Maths;

namespace Content.Client._Sirius.Mapping;

public sealed class SiriusSelectionOverlay : Overlay
{
    private static readonly Color SelectionFill = Color.FromHex("#3FA7FF33");
    private static readonly Color SelectionBorder = Color.FromHex("#3FA7FFFF");
    private static readonly Color SelectionEntityBorder = Color.FromHex("#7FE3FFFF");
    private static readonly Color PastePreviewBorder = Color.FromHex("#FF00FFFF");

    [Dependency] private readonly IEntityManager _entities = default!;
    private readonly EntityLookupSystem _lookup;
    private readonly SiriusMappingCopySandboxController _state;

    public override OverlaySpace Space => OverlaySpace.WorldSpace;

    public SiriusSelectionOverlay(SiriusMappingCopySandboxController state)
    {
        IoCManager.InjectDependencies(this);
        _lookup = _entities.System<EntityLookupSystem>();
        _state = state;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        var handle = args.WorldHandle;

        if (_state.TryGetSelectionDrag(out var dragMap, out var dragBox) && dragMap == args.MapId)
        {
            handle.DrawRect(dragBox, SelectionFill);
            handle.DrawRect(dragBox, SelectionBorder, filled: false);
        }

        if (args.MapId == MapId.Nullspace)
            return;

        foreach (var uid in _state.GetSelectedEntities())
        {
            if (!_entities.TryGetComponent<TransformComponent>(uid, out var xform) ||
                xform.MapID != args.MapId)
            {
                continue;
            }

            handle.DrawRect(_lookup.GetWorldAABB(uid, xform), SelectionEntityBorder, filled: false);
        }

        // Magenta outlines preview every entity in the formation that Paste would create, including MMB rotation.
        if (_state.TryGetPastePreview(out var pasteMap, out var pastePosition, out var pasteAngle, out var pasteBoxes) &&
            pasteMap == args.MapId)
        {
            foreach (var box in pasteBoxes)
            {
                handle.DrawRect(RotateAabb(box, pasteAngle).Translated(pastePosition), PastePreviewBorder, filled: false);
            }
        }
    }

    private static Box2 RotateAabb(Box2 box, Angle angle)
    {
        var min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
        var max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);

        RotateCorner(box.BottomLeft, angle, ref min, ref max);
        RotateCorner(box.BottomRight, angle, ref min, ref max);
        RotateCorner(box.TopRight, angle, ref min, ref max);
        RotateCorner(box.TopLeft, angle, ref min, ref max);

        return new Box2(min, max);
    }

    private static void RotateCorner(Vector2 corner, Angle angle, ref Vector2 min, ref Vector2 max)
    {
        var rotated = angle.RotateVec(corner);
        min = Vector2.Min(min, rotated);
        max = Vector2.Max(max, rotated);
    }
}
