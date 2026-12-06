using System.Linq;
using System.Numerics;
using Content.Server.Administration.Managers;
using Content.Shared._Sirius.Mapping;
using Content.Shared.Administration;
using Content.Shared.CCVar;
using Robust.Shared.Configuration;
using Robust.Shared.EntitySerialization;
using Robust.Shared.EntitySerialization.Components;
using Robust.Shared.EntitySerialization.Systems;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;
using Robust.Shared.Player;
using Robust.Shared.Serialization.Markdown.Mapping;

namespace Content.Server._Sirius.Mapping;

/// <summary>
/// Server-authoritative selection, copy and paste for the mapping editor.
/// </summary>
public sealed class SiriusMappingCopySystem : EntitySystem
{
    [Dependency] private readonly IAdminManager _admin = default!;
    [Dependency] private readonly IConfigurationManager _cfg = default!;
    [Dependency] private readonly EntityLookupSystem _lookup = default!;
    [Dependency] private readonly MapLoaderSystem _mapLoader = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;

    private readonly Dictionary<ICommonSession, SiriusMappingSession> _sessions = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeNetworkEvent<SiriusMappingSelectRequestEvent>(OnSelectRequest);
        SubscribeNetworkEvent<SiriusMappingCopyRequestEvent>(OnCopyRequest);
        SubscribeNetworkEvent<SiriusMappingPasteRequestEvent>(OnPasteRequest);
        SubscribeLocalEvent<PlayerDetachedEvent>(OnPlayerDetached);
    }

    private void OnPlayerDetached(PlayerDetachedEvent args)
    {
        if (args.Player is { } session)
            _sessions.Remove(session);
    }

    private bool TryGetSession(EntitySessionEventArgs args, out ICommonSession session)
    {
        session = args.SenderSession;

        if (!_admin.HasAdminFlag(session, AdminFlags.Mapping))
            return false;

        return true;
    }

    private void OnSelectRequest(SiriusMappingSelectRequestEvent ev, EntitySessionEventArgs args)
    {
        if (!TryGetSession(args, out var session))
            return;

        var start = GetCoordinates(ev.Start);
        var end = GetCoordinates(ev.End);

        if (!start.EntityId.IsValid() || !end.EntityId.IsValid())
            return;

        var startMap = _transform.ToMapCoordinates(start);
        var endMap = _transform.ToMapCoordinates(end);

        if (startMap.MapId == MapId.Nullspace || startMap.MapId != endMap.MapId)
            return;

        var min = Vector2.Min(startMap.Position, endMap.Position);
        var max = Vector2.Max(startMap.Position, endMap.Position);
        var box = new Box2(min, max);

        var found = _lookup.GetEntitiesIntersecting(startMap.MapId, box, LookupFlags.Uncontained);
        var selected = new List<EntityUid>(found.Count);
        var attached = session.AttachedEntity;

        foreach (var uid in found)
        {
            if (uid == attached)
                continue;

            if (HasComp<MapComponent>(uid) || HasComp<MapGridComponent>(uid))
                continue;

            if (!TryComp<MetaDataComponent>(uid, out var meta) || meta.EntityPrototype == null)
                continue;

            selected.Add(uid);
        }

        var state = GetOrCreateSession(session);
        state.Selection.Clear();
        state.Selection.AddRange(selected);

        var netEntities = new List<NetEntity>(selected.Count);
        foreach (var uid in selected)
            netEntities.Add(GetNetEntity(uid));

        RaiseNetworkEvent(new SiriusMappingSelectResultEvent(SiriusMappingError.None, netEntities), session);
    }

    private void OnCopyRequest(SiriusMappingCopyRequestEvent ev, EntitySessionEventArgs args)
    {
        if (!TryGetSession(args, out var session))
            return;

        var state = GetOrCreateSession(session);
        state.Selection.RemoveAll(uid => !Exists(uid));

        if (state.Selection.Count == 0)
        {
            ReplyCopyError(session, SiriusMappingError.NoSelection);
            return;
        }

        var selected = state.Selection.ToHashSet();
        var roots = new HashSet<EntityUid>();

        foreach (var uid in selected)
        {
            var xform = Transform(uid);
            if (xform.ParentUid.IsValid() && selected.Contains(xform.ParentUid))
                continue;

            roots.Add(uid);
        }

        if (roots.Count == 0)
        {
            ReplyCopyError(session, SiriusMappingError.NoSelection);
            return;
        }

        var maxEntities = _cfg.GetCVar(CCVars.CopyMaxEntities);
        var count = CountEntities(roots);
        if (count > maxEntities)
        {
            ReplyCopyError(session, SiriusMappingError.TooManyEntities);
            return;
        }

        MappingDataNode data;
        try
        {
            (data, _) = _mapLoader.SerializeEntitiesRecursive(roots, new SerializationOptions
            {
                MissingEntityBehaviour = MissingEntityBehaviour.Ignore,
                ErrorOnOrphan = false,
            });
        }
        catch (Exception e)
        {
            Log.Error($"Sirius mapping copy failed while serializing entities: {e}");
            ReplyCopyError(session, SiriusMappingError.SerializationFailed);
            return;
        }

        var preview = GetAnchorPrototype(roots);

        state.Buffer = data;
        state.BufferRoots = roots.Count;
        state.BufferEntities = count;
        state.PreviewPrototype = preview;

        RaiseNetworkEvent(new SiriusMappingCopyResultEvent(
            SiriusMappingError.None,
            roots.Count,
            count,
            preview), session);
    }

    private void OnPasteRequest(SiriusMappingPasteRequestEvent ev, EntitySessionEventArgs args)
    {
        if (!TryGetSession(args, out var session))
            return;

        var state = GetOrCreateSession(session);

        if (state.Buffer == null)
        {
            RaiseNetworkEvent(new SiriusMappingPasteResultEvent(SiriusMappingError.EmptyBuffer, 0, false), session);
            return;
        }

        var target = GetCoordinates(ev.Target);
        if (!target.EntityId.IsValid() || !IsFinite(target.Position))
        {
            RaiseNetworkEvent(new SiriusMappingPasteResultEvent(SiriusMappingError.InvalidCoordinates, 0, state.Buffer != null), session);
            return;
        }

        var targetMap = _transform.ToMapCoordinates(target);
        if (targetMap.MapId == MapId.Nullspace)
        {
            RaiseNetworkEvent(new SiriusMappingPasteResultEvent(SiriusMappingError.InvalidCoordinates, 0, state.Buffer != null), session);
            return;
        }

        var loadOptions = new MapLoadOptions
        {
            DeserializationOptions = new DeserializationOptions
            {
                StoreYamlUids = true,
                LogInvalidEntities = false,
                LogOrphanedGrids = false,
            },
        };

        LoadResult? result;
        try
        {
            if (!_mapLoader.TryLoadGeneric(state.Buffer, "mapping clipboard", out result, loadOptions) || result == null)
            {
                RaiseNetworkEvent(new SiriusMappingPasteResultEvent(SiriusMappingError.LoadFailed, 0, true), session);
                return;
            }
        }
        catch (Exception e)
        {
            Log.Error($"Sirius mapping paste failed while loading entities: {e}");
            RaiseNetworkEvent(new SiriusMappingPasteResultEvent(SiriusMappingError.LoadFailed, 0, true), session);
            return;
        }

        var roots = result.RootNodes.Where(Exists).ToList();
        if (roots.Count == 0)
        {
            DeleteLoaded(result);
            RaiseNetworkEvent(new SiriusMappingPasteResultEvent(SiriusMappingError.LoadFailed, 0, true), session);
            return;
        }

        var anchor = GetFormationAnchor(roots);
        var angle = ev.Direction.ToAngle();

        try
        {
            foreach (var uid in roots)
            {
                var xform = Transform(uid);
                var wasAnchored = xform.Anchored;
                var offset = xform.LocalPosition - anchor;
                var rotated = angle.RotateVec(offset);
                var newCoords = new EntityCoordinates(target.EntityId, target.Position + rotated);
                var newRotation = xform.LocalRotation + angle;

                _transform.SetCoordinates(uid, xform, newCoords, rotation: newRotation);

                if (wasAnchored)
                    _transform.AnchorEntity(uid);
            }
        }
        catch (Exception e)
        {
            Log.Error($"Sirius mapping paste failed while placing entities: {e}");
            DeleteLoaded(result);
            RaiseNetworkEvent(new SiriusMappingPasteResultEvent(SiriusMappingError.LoadFailed, 0, true), session);
            return;
        }

        foreach (var uid in result.Entities)
            RemComp<YamlUidComponent>(uid);

        var pasted = result.Entities.Count;
        var multiPaste = _cfg.GetCVar(CCVars.CopyMultiPaste);

        if (!multiPaste)
        {
            state.Buffer = null;
            state.BufferRoots = 0;
            state.BufferEntities = 0;
            state.PreviewPrototype = string.Empty;
        }

        RaiseNetworkEvent(new SiriusMappingPasteResultEvent(
            SiriusMappingError.None,
            pasted,
            multiPaste || state.Buffer != null), session);
    }

    private SiriusMappingSession GetOrCreateSession(ICommonSession session)
    {
        if (_sessions.TryGetValue(session, out var state))
            return state;

        state = new SiriusMappingSession();
        _sessions.Add(session, state);
        return state;
    }

    private void ReplyCopyError(ICommonSession session, SiriusMappingError error)
    {
        RaiseNetworkEvent(new SiriusMappingCopyResultEvent(error, 0, 0, string.Empty), session);
    }

    private int CountEntities(HashSet<EntityUid> roots)
    {
        var counted = new HashSet<EntityUid>();
        var stack = new Stack<EntityUid>(roots);

        while (stack.TryPop(out var uid))
        {
            if (!counted.Add(uid))
                continue;

            if (!TryComp<TransformComponent>(uid, out var xform))
                continue;

            var children = xform.ChildEnumerator;
            while (children.MoveNext(out var child))
                stack.Push(child);
        }

        return counted.Count;
    }

    private string GetAnchorPrototype(HashSet<EntityUid> roots)
    {
        EntityUid? best = null;
        var bestPos = new Vector2(float.PositiveInfinity, float.NegativeInfinity);

        foreach (var uid in roots)
        {
            var pos = Transform(uid).LocalPosition;
            if (pos.X < bestPos.X || (MathHelper.CloseTo(pos.X, bestPos.X) && pos.Y > bestPos.Y))
            {
                best = uid;
                bestPos = pos;
            }
        }

        if (best is { } anchor &&
            TryComp<MetaDataComponent>(anchor, out var meta) &&
            meta.EntityPrototype != null)
        {
            return meta.EntityPrototype.ID;
        }

        return string.Empty;
    }

    private Vector2 GetFormationAnchor(IReadOnlyList<EntityUid> roots)
    {
        var minX = float.PositiveInfinity;
        var maxY = float.NegativeInfinity;

        foreach (var uid in roots)
        {
            var pos = Transform(uid).LocalPosition;
            minX = MathF.Min(minX, pos.X);
            maxY = MathF.Max(maxY, pos.Y);
        }

        return new Vector2(minX, maxY);
    }

    private void DeleteLoaded(LoadResult result)
    {
        foreach (var uid in result.Entities)
        {
            if (Exists(uid))
                Del(uid);
        }
    }

    private static bool IsFinite(Vector2 value)
    {
        return float.IsFinite(value.X) && float.IsFinite(value.Y);
    }

    private sealed class SiriusMappingSession
    {
        public readonly List<EntityUid> Selection = new();
        public MappingDataNode? Buffer;
        public int BufferRoots;
        public int BufferEntities;
        public string PreviewPrototype = string.Empty;
    }
}
