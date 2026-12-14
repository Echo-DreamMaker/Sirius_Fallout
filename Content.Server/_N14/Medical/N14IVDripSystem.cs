using Content.Server.Body.Components;
using Content.Server.Body.Systems;
using Content.Server.Medical.Components;
using Content.Server.Stack;
using Content.Shared._N14.Medical;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.Components.SolutionManager;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Damage;
using Content.Shared.FixedPoint;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.Stacks;
using Content.Shared.Tag;
using Content.Shared.Verbs;
using Robust.Server.GameObjects;
using Robust.Shared.Containers;
using Robust.Shared.Timing;

namespace Content.Server._N14.Medical;

/// <summary>
/// Sirius Add: IV drip slowly transfuses inserted containers into a connected mob.
/// Supports solution containers (antirad, chem bloodbags) and healing blood packs.
/// </summary>
public sealed class N14IVDripSystem : EntitySystem
{
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly ItemSlotsSystem _slots = default!;
    [Dependency] private readonly SharedSolutionContainerSystem _solutions = default!;
    [Dependency] private readonly BloodstreamSystem _bloodstream = default!;
    [Dependency] private readonly DamageableSystem _damageable = default!;
    [Dependency] private readonly StackSystem _stacks = default!;
    [Dependency] private readonly TagSystem _tags = default!;
    [Dependency] private readonly MobStateSystem _mobState = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly EntityLookupSystem _lookup = default!;
    [Dependency] private readonly AppearanceSystem _appearance = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<N14IVDripComponent, GetVerbsEvent<AlternativeVerb>>(OnAltVerb);
        SubscribeLocalEvent<N14IVDripComponent, EntInsertedIntoContainerMessage>(OnContainerChanged);
        SubscribeLocalEvent<N14IVDripComponent, EntRemovedFromContainerMessage>(OnContainerChanged);
    }

    private void OnContainerChanged(Entity<N14IVDripComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        if (args.Container.ID == ent.Comp.SlotId)
            UpdateVisuals(ent);
    }

    private void OnContainerChanged(Entity<N14IVDripComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        if (args.Container.ID != ent.Comp.SlotId)
            return;
        ent.Comp.ConnectedTo = null;
        UpdateVisuals(ent);
        Dirty(ent);
    }

    private void UpdateVisuals(Entity<N14IVDripComponent> ent)
    {
        if (!_slots.TryGetSlot(ent, ent.Comp.SlotId, out var slot) || slot.Item is not { } container)
        {
            ent.Comp.BaseState = "drip0";
            ent.Comp.FillState = "none";
        }
        else
        {
            // Sirius Add: drip1 = container attached, disconnected; drip2 = attached and connected to a patient.
            ent.Comp.BaseState = ent.Comp.ConnectedTo != null ? "drip2" : "drip1";
            ent.Comp.FillState = GetFillState(container);
        }

        Dirty(ent);
        _appearance.SetData(ent, N14IVDripVisuals.Base, ent.Comp.BaseState);
        _appearance.SetData(ent, N14IVDripVisuals.Fill, ent.Comp.FillState);
    }

    private string GetFillState(EntityUid container)
    {
        if (TryComp<StackComponent>(container, out var stack) &&
            TryComp<HealingComponent>(container, out _))
        {
            var frac = stack.Count / 10f;
            return FractionToState(frac);
        }

        if (TryComp<SolutionContainerManagerComponent>(container, out var manager))
        {
            foreach (var (_, soln) in _solutions.EnumerateSolutions((container, manager)))
            {
                if (soln.Comp.Solution.MaxVolume <= FixedPoint2.Zero)
                    continue;
                var frac = soln.Comp.Solution.Volume.Float() / soln.Comp.Solution.MaxVolume.Float();
                if (frac <= FixedPoint2.Zero.Float())
                    continue;
                return FractionToState(frac);
            }
        }

        return "dripfill_100";
    }

    private static string FractionToState(float frac)
    {
        if (frac <= 0.25f) return "dripfill_25";
        if (frac <= 0.5f) return "dripfill_50";
        if (frac <= 0.75f) return "dripfill_75";
        return "dripfill_100";
    }

    private void OnAltVerb(Entity<N14IVDripComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanInteract || !args.CanAccess)
            return;

        var user = args.User;
        if (ent.Comp.ConnectedTo != null)
        {
            args.Verbs.Add(new AlternativeVerb
            {
                Text = Loc.GetString("n14-iv-drip-disconnect"),
                Act = () =>
                {
                    ent.Comp.ConnectedTo = null;
                    Dirty(ent);
                    UpdateVisuals(ent);
                    _popup.PopupEntity(Loc.GetString("n14-iv-drip-disconnected"), ent, user);
                }
            });
            return;
        }

        EntityUid? closest = null;
        var best = float.MaxValue;
        var coords = Transform(ent).Coordinates;
        foreach (var mob in _lookup.GetEntitiesInRange<MobStateComponent>(coords, 1.5f))
        {
            if (!_mobState.IsAlive(mob) && !_mobState.IsCritical(mob))
                continue;
            var d = (Transform(mob).Coordinates.Position - coords.Position).LengthSquared();
            if (d < best)
            {
                best = d;
                closest = mob;
            }
        }

        if (closest == null)
            return;

        var target = closest.Value;
        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("n14-iv-drip-connect"),
            Act = () =>
            {
                ent.Comp.ConnectedTo = GetNetEntity(target);
                Dirty(ent);
                UpdateVisuals(ent);
                _popup.PopupEntity(Loc.GetString("n14-iv-drip-connected"), ent, user);
            }
        });
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<N14IVDripComponent, ItemSlotsComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var comp, out var slots, out var xform))
        {
            if (comp.ConnectedTo == null || comp.NextTransfer > now)
                continue;

            comp.NextTransfer = now + comp.TransferDelay;

            if (!TryGetEntity(comp.ConnectedTo, out var target) || Deleted(target))
            {
                comp.ConnectedTo = null;
                Dirty(uid, comp);
                continue;
            }

            if (!xform.Coordinates.TryDistance(EntityManager, Transform(target.Value).Coordinates, out var distance) || distance > 2f)
            {
                comp.ConnectedTo = null;
                Dirty(uid, comp);
                continue;
            }

            if (!_slots.TryGetSlot(uid, comp.SlotId, out var slot, slots) || slot.Item is not { } container)
                continue;

            // Blood pack: heal gradually, consume one stack charge.
            if (TryComp<HealingComponent>(container, out var healing) && TryComp<StackComponent>(container, out var stack))
            {
                if (TryComp<BloodstreamComponent>(target.Value, out var blood))
                {
                    if (healing.BloodlossModifier != 0)
                        _bloodstream.TryModifyBleedAmount(target.Value, healing.BloodlossModifier, blood);
                    if (healing.ModifyBloodLevel != 0)
                        _bloodstream.TryModifyBloodLevel(target.Value, healing.ModifyBloodLevel, blood);
                }
                _damageable.TryChangeDamage(target.Value, healing.Damage, true, origin: uid);

                _stacks.Use(container, 1, stack);
                if (_stacks.GetCount(container, stack) <= 0)
                    QueueDel(container);
                UpdateVisuals((uid, comp));
                continue;
            }

            // Solution container: transfer reagents to bloodstream.
            if (!TryComp<SolutionContainerManagerComponent>(container, out var manager))
                continue;

            Entity<SolutionComponent>? source = null;
            foreach (var (_, soln) in _solutions.EnumerateSolutions((container, manager)))
            {
                if (soln.Comp.Solution.Volume > FixedPoint2.Zero)
                {
                    source = soln;
                    break;
                }
            }

            if (source == null)
                continue;

            var transfer = FixedPoint2.Min(comp.TransferPerUpdate, source.Value.Comp.Solution.Volume);
            if (transfer <= FixedPoint2.Zero)
                continue;

            var removed = _solutions.SplitSolution(source.Value, transfer);
            if (TryComp<BloodstreamComponent>(target.Value, out _))
                _bloodstream.TryAddToChemicals(target.Value, removed);

            UpdateVisuals((uid, comp));
        }
    }
}
