using Content.Server.Warps;
using Robust.Shared.Map;
using Robust.Shared.Timing;

namespace Content.Server._Sirius.Mapping;

/// <summary>
/// Pairs ladder tops and bottoms automatically. Every ladder already carries both a
/// <see cref="WarpPointComponent"/> and a <see cref="WarperComponent"/>; this system only
/// assigns the two IDs once the opposite endpoint is placed.
/// </summary>
public sealed class SiriusLadderAutoLinkSystem : EntitySystem
{
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly SharedMapSystem _maps = default!;
    [Dependency] private readonly WarpPointSystem _warpPoints = default!;

    private readonly record struct PendingLadder(EntityUid Uid, TimeSpan? ExpiresAt);

    private readonly Dictionary<LadderSide, Queue<PendingLadder>> _pending = new();
    private readonly Dictionary<EntityUid, LadderSide> _queued = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<SiriusLadderAutoLinkComponent, MapInitEvent>(OnLadderMapInit);
        SubscribeLocalEvent<SiriusLadderAutoLinkComponent, ComponentShutdown>(OnLadderShutdown);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        // Keep scanning while queues exist so entries left behind by deleted or expired
        // ladders are dropped even if no valid pending ladder remains.
        if (_pending.Count == 0)
            return;

        var now = _timing.CurTime;
        foreach (var (side, queue) in _pending.ToArray())
        {
            if (queue.Count == 0)
            {
                _pending.Remove(side);
                continue;
            }

            var count = queue.Count;
            for (var i = 0; i < count; i++)
            {
                var pending = queue.Dequeue();
                if (pending.ExpiresAt is { } expiry && expiry <= now)
                {
                    _queued.Remove(pending.Uid);
                    if (Exists(pending.Uid) && LifeStage(pending.Uid) < EntityLifeStage.Terminating)
                        RemComp<SiriusLadderAutoLinkComponent>(pending.Uid);

                    continue;
                }

                if (!IsPendingValid(pending.Uid, side))
                {
                    _queued.Remove(pending.Uid);
                    continue;
                }

                queue.Enqueue(pending);
            }

            if (queue.Count == 0)
                _pending.Remove(side);
        }
    }

    private void OnLadderMapInit(Entity<SiriusLadderAutoLinkComponent> ent, ref MapInitEvent args)
    {
        var side = ent.Comp.Side;
        if (side is not (LadderSide.Top or LadderSide.Bottom))
        {
            // Middle segments are not paired with a single opposite endpoint.
            RemComp<SiriusLadderAutoLinkComponent>(ent);
            return;
        }

        if (!TryComp<WarperComponent>(ent, out var warper) ||
            !TryComp<WarpPointComponent>(ent, out _))
        {
            return;
        }

        // Manually configured ladders (all shipped maps) must not be repainted.
        if (!string.IsNullOrEmpty(warper.ID))
        {
            RemComp<SiriusLadderAutoLinkComponent>(ent);
            return;
        }

        if (_queued.ContainsKey(ent.Owner))
            return;

        var opposite = side == LadderSide.Top ? LadderSide.Bottom : LadderSide.Top;
        var queue = GetQueue(opposite);

        while (queue.Count > 0)
        {
            var candidate = queue.Dequeue();
            if (!IsPendingValid(candidate.Uid, opposite))
            {
                _queued.Remove(candidate.Uid);
                continue;
            }

            if (!TryLinkLadders(ent.Owner, candidate.Uid))
            {
                _queued.Remove(candidate.Uid);
                RemComp<SiriusLadderAutoLinkComponent>(candidate.Uid);
                continue;
            }

            _queued.Remove(candidate.Uid);
            return;
        }

        // #Sirius Add: map-loaded ladders only wait briefly for a partner. Runtime
        // placements wait indefinitely so the mapper can place the other end later.
        TimeSpan? expiresAt = null;
        if (!_maps.IsInitialized(Transform(ent.Owner).MapID) && ent.Comp.MapLoadPairingTimeoutSeconds > 0f)
            expiresAt = _timing.CurTime + TimeSpan.FromSeconds(ent.Comp.MapLoadPairingTimeoutSeconds);

        GetQueue(side).Enqueue(new PendingLadder(ent.Owner, expiresAt));
        _queued[ent.Owner] = side;
    }

    private void OnLadderShutdown(Entity<SiriusLadderAutoLinkComponent> ent, ref ComponentShutdown args)
    {
        _queued.Remove(ent.Owner);
    }

    private bool TryLinkLadders(EntityUid first, EntityUid second)
    {
        if (!TryComp<WarperComponent>(first, out var firstWarper) ||
            !TryComp<WarperComponent>(second, out var secondWarper) ||
            !TryComp<WarpPointComponent>(first, out var firstPoint) ||
            !TryComp<WarpPointComponent>(second, out var secondPoint))
        {
            return false;
        }

        // Either side already has a destination: leave the existing setup alone.
        if (!string.IsNullOrEmpty(firstWarper.ID) || !string.IsNullOrEmpty(secondWarper.ID))
            return false;

        if (string.IsNullOrEmpty(firstPoint.ID))
            firstPoint.ID = GenerateWarpId();

        if (string.IsNullOrEmpty(secondPoint.ID))
            secondPoint.ID = GenerateWarpId();

        firstWarper.ID = secondPoint.ID;
        secondWarper.ID = firstPoint.ID;

        RemComp<SiriusLadderAutoLinkComponent>(first);
        RemComp<SiriusLadderAutoLinkComponent>(second);
        return true;
    }

    private bool IsPendingValid(EntityUid uid, LadderSide side)
    {
        if (Deleted(uid) ||
            !TryComp<SiriusLadderAutoLinkComponent>(uid, out var autoLink) ||
            autoLink.Side != side)
        {
            return false;
        }

        if (!TryComp<WarperComponent>(uid, out var warper) ||
            !string.IsNullOrEmpty(warper.ID) ||
            !HasComp<WarpPointComponent>(uid))
        {
            return false;
        }

        return true;
    }

    private string GenerateWarpId()
    {
        string id;
        do
        {
            id = $"sirius_ladder_{Guid.NewGuid():N}";
        } while (_warpPoints.FindWarpPoint(id) != null);

        return id;
    }

    private Queue<PendingLadder> GetQueue(LadderSide side)
    {
        if (!_pending.TryGetValue(side, out var queue))
        {
            queue = new Queue<PendingLadder>();
            _pending[side] = queue;
        }

        return queue;
    }
}
