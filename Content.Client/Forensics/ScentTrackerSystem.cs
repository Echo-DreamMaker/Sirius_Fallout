using Content.Shared.Forensics;
using Robust.Shared.Random;
using Robust.Shared.Timing;
using Robust.Client.Player;

namespace Content.Client.Forensics
{
    public sealed class ScentTrackerSystem : EntitySystem
    {
        [Dependency] private readonly IGameTiming _timing = default!;
        [Dependency] private readonly IRobustRandom _random = default!;
        [Dependency] private readonly SharedTransformSystem _transform = default!;
        [Dependency] private readonly IPlayerManager _playerManager = default!;

        public override void Update(float frameTime)
        {
            base.Update(frameTime);

            // #Sirius Perf: resolve the scent tracker once, not once per entity; skip the scan entirely if inactive.
            if (!TryComp<ScentTrackerComponent>(_playerManager.LocalEntity, out var scentcomp)
                || scentcomp.Scent == string.Empty)
                return;

            var scent = scentcomp.Scent;
            var now = _timing.CurTime;

            var query = AllEntityQuery<ForensicsComponent>();
            while (query.MoveNext(out var uid, out var comp))
                if (scent == comp.Scent
                    && now > comp.TargetTime)
                {
                    comp.TargetTime = now + TimeSpan.FromSeconds(1.0f);
                    Spawn("ScentTrackEffect", _transform.GetMapCoordinates(uid).Offset(_random.NextVector2(0.25f)));
                }
        }
    }
}