// License granted by JerryImMouse to Corvax Forge.
// Non-exclusive, non-transferable, perpetual license to use, distribute, and modify.
// All other rights reserved by JerryImMouse.
using System.Numerics;
using Content.Shared._NC.CameraFollow.Components;
using Content.Shared._NC.CameraFollow.Events;
using Content.Shared.Damage;
using Content.Shared.FixedPoint;
using Content.Shared.Mobs.Systems;
using Content.Shared._Misfits.Special;
using Content.Shared._Misfits.Special.Prototypes;
using Content.Shared._Misfits.SpecialStats;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Input;
using Robust.Client.Player;
using Robust.Shared.Timing;

namespace Content.Client._NC.CameraFollow;

/// <summary>
/// Use to make camera follow for player's mouse, uses Lerp() func. to follow player's mouse
/// </summary>
public sealed class CameraFollowSystem : EntitySystem
{
    /// <summary>
    /// Nominal cruise speed of the aim camera (tiles per second). The camera accelerates
    /// up to this speed after entering aim mode, then tapers to a stop as it nears the
    /// aim target.
    /// </summary>
    // #Sirius Change: faster cruise so aiming feels responsive; smooth exponential ramp below keeps it from snapping.
    private const float AimMaxMoveSpeed = 14f;

    /// <summary>
    /// Distance from the aim target (world units) below which the camera is considered
    /// to have arrived and snaps exactly onto it.
    /// </summary>
    private const float AimArrivalEpsilon = 1e-3f;

    /// <summary>
    /// Psycho reagent (DamageModifyingMixture). While its timeline is active the
    /// aim shake is suppressed entirely.
    /// </summary>
    private const string PsychoReagentId = "DamageModifyingMixture";

    /// <summary>Idle (not aiming) shake is this fraction of the full aim-mode shake.</summary>
    private const float IdleShakeScale = 0.5f;

    // #Sirius Perf: aim-camera networked sync is throttled instead of fired every rendered frame.
    // The rendered eye is already smoothed per-frame on the client, so flooding the server with a
    // predictive ChangeCamOffsetEvent + Dirty every frame only adds CPU/network churn, PVS rebuilds
    // and offset echo jitter. We sync at most this often, and only when the offset actually moved.
    // #Sirius Change: raised from 15Hz to 30Hz to reduce visible sawtooth correction on other clients
    // while still avoiding per-frame network/Dirty spam.
    private const float CamSyncInterval = 1f / 30f;       // seconds between networked syncs
    private const float CamSyncEpsilonSq = 1e-4f;         // squared world units; ignore tiny changes

    private readonly Dictionary<EntityUid, Vector2> _velocities = new();

    /// <summary>Seconds accumulated since the last networked camera-offset sync.</summary>
    private float _syncAccum;

    /// <summary>Last offset pushed to the shared/networked <see cref="CameraFollowComponent.Offset"/>.</summary>
    private Vector2 _lastSyncedOffset;

    /// <summary>
    /// Shake displacement currently sitting on the rendered eye. Both aim (absolute
    /// write) and idle (relative write) modes keep it in sync, so switching modes
    /// never double-applies or jumps. In aim mode it is also folded back out of the
    /// cursor-to-character aim line so the camera keeps tracking the real mouse
    /// position instead of chasing its own tremor.
    /// </summary>
    private Vector2 _lastAppliedShake;

    /// <summary>
    /// Accumulated render time driving the pseudo-random shake wobble. Accumulating
    /// instead of sampling wall time keeps the phase frozen while the game is paused.
    /// </summary>
    private float _shakeElapsed;

    [Dependency] private readonly IInputManager _input = default!;
    [Dependency] private readonly IPlayerManager _player = default!;
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly IEyeManager _manager = default!;
    [Dependency] private readonly TransformSystem _transform = default!;
    [Dependency] private readonly MobThresholdSystem _mobThreshold = default!;
    [Dependency] private readonly MobStateSystem _mobState = default!; // Sirius Change: disable shake for dead characters
    [Dependency] private readonly SharedSpecialSystem _special = default!;

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        if (!_timing.IsFirstTimePredicted)
        {
            _lastAppliedShake = Vector2.Zero;
            return;
        }

        var player = _player.LocalSession?.AttachedEntity;

        if (player == null)
        {
            _velocities.Clear();
            _lastAppliedShake = Vector2.Zero;
            return;
        }

        // Not aiming: the camera belongs to the recoil/eye systems, only the passive
        // half-strength tremor is layered on top of the rendered eye.
        if (!TryComp<CameraFollowComponent>(player.Value, out var followComponent)
            || !followComponent.Enabled)
        {
            _velocities.Remove(player.Value);
            // #Sirius Perf: reset throttled sync so re-entering aim mode syncs immediately.
            _syncAccum = CamSyncInterval;
            _lastSyncedOffset = Vector2.Zero;
            ApplyIdleShake(player.Value, frameTime);
            return;
        }
        if (!TryComp<EyeComponent>(player.Value, out var eyeComponent))
        {
            _velocities.Remove(player.Value);
            _lastAppliedShake = Vector2.Zero;
            return;
        }

        // Check if mouse position is valid
        if (!_input.MouseScreenPosition.IsValid)
            return;

        // Get player map position
        var xform = Transform(player.Value);
        var playerPos = _transform.GetMapCoordinates(xform).Position;

        // Get cursor position on the map. The view matrix already folds the current eye
        // offset into this result, so subtract it back out: the aim vector then measures
        // the cursor relative to the character independently of where the camera drifted,
        // which keeps the aim point fixed while the player holds the mouse still.
        var cursorWorld = _manager.PixelToMap(_input.MouseScreenPosition).Position;
        if (cursorWorld == Vector2.Zero)
            return;

        // The rendered eye still carries last frame's visual shake, so PixelToMap above
        // returns the cursor shifted by exactly that shake. Undo it before anchoring the
        // aim line, otherwise the shake would feed back into the chase target.
        cursorWorld -= _lastAppliedShake;

        // Aim shake is a cosmetic Eye-only offset: damage+Strength drive its magnitude
        // and Psycho zeroes it. It never touches the networked eye/camera offsets.
        var shake = ComputeShake(player.Value, frameTime, 1f);
        _lastAppliedShake = shake;

        var aimLine = cursorWorld - playerPos - eyeComponent.Offset;

        // Desired offset: stretch the view along the cursor->character line, scaled by the
        // aim range (weapon profile / Perception / scopes, networked in MaxDistance). The
        // camera never jumps past the character: short cursor distances yield small offsets.
        var max = followComponent.MaxDistance.X;
        var length = aimLine.Length();
        var desired = length < 0.01f ? Vector2.Zero : aimLine / length * MathF.Min(max, length);

        var remaining = desired - followComponent.Offset;
        var dist = remaining.Length();

        // Arrived: land exactly on the aim target and stop. The tremor is still applied
        // on top of the settled view so the shake keeps working while holding aim.
        if (dist < AimArrivalEpsilon)
        {
            _velocities.Remove(player.Value);
            var arrivedEye = _manager.CurrentEye;
            if (arrivedEye != null)
                arrivedEye.Offset = eyeComponent.Offset - followComponent.Offset + desired + shake;
            // #Sirius Change: keep local shared offset in sync and only push network when we actually moved.
            if (dist > 0f && (desired - followComponent.Offset).LengthSquared() > 1e-6f)
            {
                followComponent.Offset = desired;
                SyncCamOffset(player.Value, desired, frameTime, force: true);
            }
            return;
        }

        var dir = remaining / dist;

        // Ease-out: once within a fraction of the range the target speed is tapered off
        // with a smoothstep, so the camera glides to a stop instead of slamming into the
        // aim position.
        var stopDist = MathF.Max(0.75f, max * 0.35f);
        var targetSpeed = AimMaxMoveSpeed * SmoothStep(0f, stopDist, dist);

        // Ease-in: the velocity itself ramps exponentially toward the target speed, so
        // entering aim mode accelerates smoothly from a standstill and the deceleration
        // above is smooth as well. The BackStrength tuning (aimCameraChaseRate) controls
        // how quickly the speed ramps.
        // #Sirius Change: floor the ramp rate so aiming never feels frozen/laggy at low BackStrength values.
        var chaseRate = MathF.Max(followComponent.BackStrength, 8f);
        var blend = 1f - MathF.Exp(-frameTime * chaseRate);
        var velocity = Vector2.Lerp(GetVelocity(player.Value), dir * targetSpeed, blend);
        _velocities[player.Value] = velocity;

        var offset = followComponent.Offset + velocity * frameTime;

        // Guard against crossing the aim target: snap onto it instead.
        if (Vector2.Dot(offset - desired, remaining) >= 0f)
            offset = desired;

        // Apply the aim offset to the rendered eye every frame so the view glides
        // smoothly at render rate instead of stepping at the 30Hz tick rate of the
        // shared recoil system - stepping reads as jitter while the character moves.
        // Only the visual Eye is touched (via the render manager, which the engine lets
        // any code write without dirtying the networked component): the shared tick
        // system keeps re-applying the networked Offset, this override is cosmetic.
        var currentEye = _manager.CurrentEye;
        if (currentEye != null)
            currentEye.Offset = eyeComponent.Offset - followComponent.Offset + offset + shake;

        if ((offset - followComponent.Offset).LengthSquared() < 1e-6f)
            return;

        // #Sirius Change: keep the local shared offset in sync every frame so GetEyeOffsetEvent/tick
        // reconciliation uses the current position (prevents 15Hz sawtooth "freeze" stutter), but only
        // send the predictive network event on a throttle to avoid per-frame Dirty/network spam.
        followComponent.Offset = offset;
        SyncCamOffset(player.Value, offset, frameTime, force: false);
    }

    /// <summary>
    /// #Sirius Perf: pushes the camera offset to the shared/networked
    /// <see cref="CameraFollowComponent.Offset"/> at most every <see cref="CamSyncInterval"/>
    /// seconds and only when it moved more than <see cref="CamSyncEpsilonSq"/>. Rendering is
    /// already smoothed per-frame on the client, so this only keeps server PVS/eye offset
    /// roughly in sync without flooding the network or re-dirtying every frame.
    /// </summary>
    private void SyncCamOffset(EntityUid player, Vector2 offset, float frameTime, bool force)
    {
        _syncAccum += frameTime;

        if (!force)
        {
            if (_syncAccum < CamSyncInterval)
                return;
            if ((offset - _lastSyncedOffset).LengthSquared() < CamSyncEpsilonSq)
                return;
        }

        _syncAccum = 0f;
        _lastSyncedOffset = offset;
        RaisePredictiveEvent(new ChangeCamOffsetEvent { Offset = offset });
    }

    /// <summary>
    /// Computes the camera shake displacement for this frame, scaled to the current mode
    /// (<see cref="IdleShakeScale"/> while not aiming, 1 while aiming). The shake ramps
    /// in with damage (starts at
    /// <see cref="SpecialTuningPrototype.AimCameraShakeDamageLowRatio"/> of the death
    /// threshold, saturates at the high ratio), is damped by Strength (STR 10 =
    /// none, STR 1 = full) and is suppressed entirely while Psycho's dose timeline is
    /// active or the character is dead. Returns the displacement only; caller applies it to the rendered Eye.
    /// </summary>
    private Vector2 ComputeShake(EntityUid player, float frameTime, float amplitudeScale)
    {
        // Sirius Change: no shake when the character is dead.
        if (_mobState.IsDead(player))
            return Vector2.Zero;

        // Psycho's timeline lives for the whole dose and cancels the tremor.
        if (TryComp<DrugSpecialTimelineComponent>(player, out var timeline)
            && timeline.ReagentId == PsychoReagentId)
            return Vector2.Zero;

        var tuning = _special.GetTuning();

        var damageRatio = 0f;
        if (TryComp<DamageableComponent>(player, out var damageable)
            && _mobThreshold.TryGetDeadThreshold(player, out var deadThreshold))
        {
            var dead = deadThreshold.Value;
            if (dead > FixedPoint2.Zero && damageable.TotalDamage > FixedPoint2.Zero)
                damageRatio = (float)(damageable.TotalDamage / dead);
        }

        var damageFactor = SmoothStep(
            tuning.AimCameraShakeDamageLowRatio,
            tuning.AimCameraShakeDamageHighRatio,
            damageRatio);

        // GetEffective is already clamped to 1..10 (SpecialProfile).
        var strength = _special.GetEffective(player, SpecialStat.Strength);
        var strengthDampening = (SpecialProfile.Maximum - strength) / 9f;

        // Sirius Change: make Strength reduce shake more strongly at STR 5+ (~1.75x effect).
        if (strength >= 5)
            strengthDampening = MathF.Pow(strengthDampening, 1.75f);

        // Sirius Change: ~1.5x larger shake radius.
        return ShakeWobble(frameTime)
               * tuning.AimCameraShakeMaxAmplitude
               * 1.5f
               * amplitudeScale
               * damageFactor
               * strengthDampening;
    }

    /// <summary>
    /// Half-strength tremor applied while the player is NOT in aim mode. Uses a relative
    /// (delta) write so the recoil/camera systems keep full control of the eye base and
    /// only the wobble displacement is layered on top of whatever offset they set.
    /// </summary>
    private void ApplyIdleShake(EntityUid player, float frameTime)
    {
        var shake = ComputeShake(player, frameTime, IdleShakeScale);
        var currentEye = _manager.CurrentEye;
        if (currentEye == null)
        {
            _lastAppliedShake = Vector2.Zero;
            return;
        }

        currentEye.Offset += shake - _lastAppliedShake;
        _lastAppliedShake = shake;
    }

    /// <summary>
    /// Organic pseudo-noise direction vector inside the unit square, built from a sum of
    /// incommensurate sines so the jitter reads as uneven, non-repeating tremor.
    /// </summary>
    private Vector2 ShakeWobble(float frameTime)
    {
        _shakeElapsed += frameTime;
        // Sirius Change: ~1.5x smoother/slower wobble progression.
        var t = _shakeElapsed / 1.5f;
        return new Vector2(
            MathF.Sin(t * 12f) * 0.55f + MathF.Sin(t * 23f) * 0.25f + MathF.Sin(t * 5.3f) * 0.2f,
            MathF.Sin(t * 9.7f) * 0.55f + MathF.Sin(t * 17.3f) * 0.25f + MathF.Sin(t * 7.1f) * 0.2f);
    }

    private Vector2 GetVelocity(EntityUid uid)
    {
        return _velocities.TryGetValue(uid, out var velocity) ? velocity : Vector2.Zero;
    }

    /// <summary>
    /// Smoothstep (hermite) interpolation of <paramref name="x"/> between
    /// <paramref name="edge0"/> and <paramref name="edge1"/>.
    /// </summary>
    private static float SmoothStep(float edge0, float edge1, float x)
    {
        var t = Math.Clamp((x - edge0) / (edge1 - edge0), 0f, 1f);
        return t * t * (3f - 2f * t);
    }
}