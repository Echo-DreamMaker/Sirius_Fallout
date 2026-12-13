using System.Linq;
using Content.Server.Chat.Systems;
using Content.Server.Chemistry.Containers.EntitySystems;
using Content.Server.Popups;
using Content.Server.Power.EntitySystems;
using Content.Shared.Popups;
using Content.Shared.Power.EntitySystems;
using Content.Shared._N14.Medical;
using Content.Shared.Chat;
using Content.Shared.Damage;
using Content.Shared.FixedPoint;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server._N14.Medical;

/// <summary>
/// Sirius Add: static robodoc. While enabled and powered, injects tricordrazine into nearby injured mobs.
/// Behaviour mirrors the vanilla Medibot: injectable solution, prick popup, chat line.
/// </summary>
public sealed class N14RobodocSystem : EntitySystem
{
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly IRobustRandom _random = default!;
    [Dependency] private readonly SharedPowerReceiverSystem _power = default!;
    [Dependency] private readonly EntityLookupSystem _lookup = default!;
    [Dependency] private readonly SolutionContainerSystem _solutions = default!;
    [Dependency] private readonly MobStateSystem _mobState = default!;
    [Dependency] private readonly ChatSystem _chat = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly SharedAudioSystem _audio = default!;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<N14RobodocComponent, N14ToggleableDeviceComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var comp, out var toggle, out var xform))
        {
            if (!toggle.Enabled || !_power.IsPowered(uid) || comp.NextInject > now)
                continue;

            comp.NextInject = now + comp.InjectDelay;

            foreach (var target in _lookup.GetEntitiesInRange(xform.Coordinates, comp.Range))
            {
                if (!TryComp<DamageableComponent>(target, out var damage))
                    continue;
                if (!TryComp<MobStateComponent>(target, out var mob))
                    continue;
                if (!_mobState.IsAlive(target, mob) && !_mobState.IsCritical(target, mob))
                    continue;

                var total = damage.TotalDamage;
                // Medibot only treats patients with at least some damage.
                if (total <= FixedPoint2.Zero)
                    continue;

                if (!_solutions.TryGetInjectableSolution(target, out var injectable, out _))
                    continue;

                _solutions.TryAddReagent(injectable.Value, comp.Reagent, comp.InjectAmount, out _);
                _popup.PopupEntity(Loc.GetString("hypospray-component-feel-prick-message"), target, target);
                _audio.PlayPvs(new Robust.Shared.Audio.SoundPathSpecifier("/Audio/Items/hypospray.ogg"), target);
                _chat.TrySendInGameICMessage(uid, Loc.GetString("medibot-finish-inject"),
                    InGameICChatType.Speak, hideChat: true, hideLog: true);
                break;
            }
        }
    }
}
