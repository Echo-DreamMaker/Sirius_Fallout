using Content.Shared.Teleportation.Components;
using Content.Shared.Teleportation.Systems;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Timing;

namespace Content.Server._N14.PortalAutoLink
{
    /// <summary>
    /// Pairs portals that share a <see cref="PortalAutoLinkComponent.LinkKey"/>.
    /// Runtime placement keeps the first portal pending until its partner is placed, so
    /// mappers only need to spawn two stairs instead of editing link keys by hand.
    /// </summary>
    public sealed partial class PortalAutoLinkSystem : EntitySystem
    {
        [Dependency] private readonly LinkedEntitySystem _linkedEntitySystem = default!;
        [Dependency] private readonly SharedMapSystem _maps = default!;
        [Dependency] private readonly IGameTiming _timing = default!;

        private readonly record struct PendingPortal(EntityUid Uid, TimeSpan? ExpiresAt);

        private readonly Dictionary<string, Queue<PendingPortal>> _pending = new();
        private readonly Dictionary<EntityUid, string> _queuedPortals = new();

        public override void Initialize()
        {
            base.Initialize();
            SubscribeLocalEvent<PortalAutoLinkComponent, MapInitEvent>(HandleMapInitialization);
            SubscribeLocalEvent<PortalAutoLinkComponent, ComponentShutdown>(HandleAutoLinkShutdown);
        }

        public override void Update(float frameTime)
        {
            base.Update(frameTime);

            // Keep scanning while queues exist so entries left behind by deleted or expired
            // portals are dropped even if no valid pending portal remains.
            if (_pending.Count == 0)
                return;

            var now = _timing.CurTime;
            foreach (var (key, queue) in _pending.ToArray())
            {
                if (queue.Count == 0)
                {
                    _pending.Remove(key);
                    continue;
                }

                // Rebuild the queue while dropping expired, deleted or already-linked portals.
                var count = queue.Count;
                for (var i = 0; i < count; i++)
                {
                    var pending = queue.Dequeue();
                    if (pending.ExpiresAt is { } expiry && expiry <= now)
                    {
                        _queuedPortals.Remove(pending.Uid);
                        if (Exists(pending.Uid) && LifeStage(pending.Uid) < EntityLifeStage.Terminating)
                            RemComp<PortalAutoLinkComponent>(pending.Uid);

                        continue;
                    }

                    if (!IsPendingValid(pending.Uid, key))
                    {
                        _queuedPortals.Remove(pending.Uid);
                        continue;
                    }

                    queue.Enqueue(pending);
                }

                if (queue.Count == 0)
                    _pending.Remove(key);
            }
        }

        private void HandleMapInitialization(Entity<PortalAutoLinkComponent> entity, ref MapInitEvent eventArgs)
        {
            PerformAutoLink(entity, out _);
        }

        private void HandleAutoLinkShutdown(Entity<PortalAutoLinkComponent> entity, ref ComponentShutdown eventArgs)
        {
            _queuedPortals.Remove(entity.Owner);
        }

        /// <summary>
        /// Links this portal to the oldest pending portal with the same key.
        /// A runtime-placed portal with no partner stays pending for the next placement.
        /// </summary>
        public bool PerformAutoLink(Entity<PortalAutoLinkComponent> entity, out EntityUid? linkedEntityId)
        {
            linkedEntityId = null;

            var owner = entity.Owner;

            // Portals that were already paired or left over no longer carry the component.
            if (!TryComp<PortalAutoLinkComponent>(owner, out var autoLink))
                return false;

            if (HasAnyLinks(owner))
            {
                RemComp<PortalAutoLinkComponent>(owner);
                return false;
            }

            // Avoid queueing the same entity twice if this is called manually.
            if (_queuedPortals.ContainsKey(owner))
                return false;

            var key = autoLink.LinkKey ?? string.Empty;
            var queue = GetQueue(key);

            while (queue.Count > 0)
            {
                var candidate = queue.Dequeue();
                if (!IsPendingValid(candidate.Uid, key))
                {
                    _queuedPortals.Remove(candidate.Uid);
                    continue;
                }

                if (!_linkedEntitySystem.TryLink(candidate.Uid, owner, false))
                {
                    _queuedPortals.Remove(candidate.Uid);
                    RemComp<PortalAutoLinkComponent>(candidate.Uid);
                    continue;
                }

                RemComp<PortalAutoLinkComponent>(candidate.Uid);
                RemComp<PortalAutoLinkComponent>(owner);
                _queuedPortals.Remove(candidate.Uid);
                linkedEntityId = candidate.Uid;
                return true;
            }

            // #Sirius Add: map-loaded portals only keep their pending slot briefly. Runtime
            // placements wait indefinitely, so a mapper can place the second stair later.
            TimeSpan? expiresAt = null;
            if (!_maps.IsInitialized(Transform(owner).MapID) && autoLink.MapLoadPairingTimeoutSeconds > 0f)
                expiresAt = _timing.CurTime + TimeSpan.FromSeconds(autoLink.MapLoadPairingTimeoutSeconds);

            queue.Enqueue(new PendingPortal(owner, expiresAt));
            _queuedPortals[owner] = key;
            return false;
        }

        private Queue<PendingPortal> GetQueue(string key)
        {
            if (!_pending.TryGetValue(key, out var queue))
            {
                queue = new Queue<PendingPortal>();
                _pending[key] = queue;
            }

            return queue;
        }

        private bool IsPendingValid(EntityUid uid, string key)
        {
            if (Deleted(uid) ||
                !TryComp<PortalAutoLinkComponent>(uid, out var autoLink) ||
                (autoLink.LinkKey ?? string.Empty) != key)
            {
                return false;
            }

            return !HasAnyLinks(uid);
        }

        private bool HasAnyLinks(EntityUid uid)
        {
            return TryComp<LinkedEntityComponent>(uid, out var link) && link.LinkedEntities.Count > 0;
        }
    }
}
