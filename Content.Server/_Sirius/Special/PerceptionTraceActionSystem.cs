using System.Linq;
using Content.Server.Actions;
using Content.Shared._Misfits.Special;
using Content.Shared._Misfits.Special.Components;
using Content.Shared._Misfits.SpecialStats;
using Content.Shared._N14.Special;
using Content.Shared._Sirius.Special.Components;
using Content.Shared.Actions;
using Robust.Shared.Player;

namespace Content.Server._Sirius.Special;

/// <summary>
/// Grants the Perception Trace toggle action to characters whose effective Perception
/// meets the threshold, and removes it (disabling the trace) when Perception drops.
/// Mirrors the lifecycle pattern used by <c>SpecialAimActionSystem</c>.
/// </summary>
public sealed partial class PerceptionTraceActionSystem : EntitySystem
{
    [Dependency] private ActionsSystem _actions = default!;
    [Dependency] private SharedSpecialSystem _special = default!;

    private const string ToggleAction = "ActionTogglePerceptionTrace";
    private readonly HashSet<EntityUid> _pendingRefresh = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SpecialChangedEvent>(OnSpecialChanged);
        SubscribeLocalEvent<SpecialStatsReadyEvent>(OnStatsReady);
        SubscribeLocalEvent<SpecialShutdownEvent>(OnSpecialShutdown);
        SubscribeLocalEvent<PerceptionTraceToggleComponent, ComponentShutdown>(OnToggleShutdown);
        SubscribeLocalEvent<PlayerAttachedEvent>(OnPlayerAttached);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_pendingRefresh.Count == 0)
            return;

        var toRefresh = _pendingRefresh.ToArray();
        _pendingRefresh.Clear();

        foreach (var uid in toRefresh)
        {
            if (!TerminatingOrDeleted(uid))
                RefreshImmediate(uid);
        }
    }

    private void OnSpecialChanged(ref SpecialChangedEvent args) => QueueRefresh(args.ChangedEntity);

    private void OnStatsReady(ref SpecialStatsReadyEvent args) => QueueRefresh(args.Entity);

    private void OnSpecialShutdown(ref SpecialShutdownEvent args) => RemoveToggle(args.Entity);

    private void OnPlayerAttached(PlayerAttachedEvent args)
    {
        if (args.Player.AttachedEntity is { } uid)
            QueueRefresh(uid);
    }

    private void OnToggleShutdown(EntityUid uid, PerceptionTraceToggleComponent comp, ComponentShutdown args)
    {
        if (comp.ToggleActionEntity is { } actionId)
            _actions.RemoveAction(uid, actionId);
    }

    private void QueueRefresh(EntityUid uid)
    {
        if (!TerminatingOrDeleted(uid))
            _pendingRefresh.Add(uid);
    }

    private void RefreshImmediate(EntityUid uid)
    {
        if (!_special.UsesSpecialStats(uid))
            return;

        var perception = _special.GetEffective(uid, SpecialStat.Perception);
        var comp = EnsureComp<PerceptionTraceToggleComponent>(uid);

        if (perception >= comp.RequiredPerception)
            GrantToggle(uid, comp);
        else
            RemoveToggle(uid);
    }

    private void GrantToggle(EntityUid uid, PerceptionTraceToggleComponent comp)
    {
        if (comp.ToggleActionEntity is { } existing && _actions.TryGetActionData(existing, out _))
            return;

        _actions.AddAction(uid, ref comp.ToggleActionEntity, ToggleAction);
    }

    private void RemoveToggle(EntityUid uid)
    {
        if (!TryComp<PerceptionTraceToggleComponent>(uid, out var comp))
            return;

        if (comp.ToggleActionEntity is { } actionId)
            _actions.RemoveAction(uid, actionId);

        comp.ToggleActionEntity = null;
        RemCompDeferred<PerceptionTraceToggleComponent>(uid);
    }
}
