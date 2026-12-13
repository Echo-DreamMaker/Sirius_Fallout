using Content.Shared._N14.Medical;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Interaction;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.Verbs;
using Robust.Server.GameObjects;
using Robust.Shared.Containers;

namespace Content.Server._N14.Medical;

/// <summary>
/// Sirius Add: oxygen stand visuals for inserted tank and connected patient.
/// </summary>
public sealed class N14OxygenStandSystem : EntitySystem
{
    [Dependency] private readonly AppearanceSystem _appearance = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly MobStateSystem _mobState = default!;
    [Dependency] private readonly EntityLookupSystem _lookup = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<N14OxygenStandComponent, EntInsertedIntoContainerMessage>(OnInserted);
        SubscribeLocalEvent<N14OxygenStandComponent, EntRemovedFromContainerMessage>(OnRemoved);
        SubscribeLocalEvent<N14OxygenStandComponent, GetVerbsEvent<AlternativeVerb>>(OnAltVerb);
    }

    private void OnInserted(Entity<N14OxygenStandComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        if (args.Container.ID == ent.Comp.SlotId)
            _appearance.SetData(ent, N14OxygenStandVisuals.HasTank, true);
    }

    private void OnRemoved(Entity<N14OxygenStandComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        if (args.Container.ID != ent.Comp.SlotId)
            return;
        _appearance.SetData(ent, N14OxygenStandVisuals.HasTank, false);
        ent.Comp.ConnectedTo = null;
        _appearance.SetData(ent, N14OxygenStandVisuals.Connected, false);
        Dirty(ent);
    }

    private void OnAltVerb(Entity<N14OxygenStandComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanInteract || !args.CanAccess)
            return;

        var user = args.User;
        if (ent.Comp.ConnectedTo != null)
        {
            args.Verbs.Add(new AlternativeVerb
            {
                Text = Loc.GetString("n14-oxygen-stand-disconnect"),
                Act = () =>
                {
                    ent.Comp.ConnectedTo = null;
                    _appearance.SetData(ent, N14OxygenStandVisuals.Connected, false);
                    Dirty(ent);
                    _popup.PopupEntity(Loc.GetString("n14-oxygen-stand-disconnected"), ent, user);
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
            Text = Loc.GetString("n14-oxygen-stand-connect"),
            Act = () =>
            {
                ent.Comp.ConnectedTo = GetNetEntity(target);
                _appearance.SetData(ent, N14OxygenStandVisuals.Connected, true);
                Dirty(ent);
                _popup.PopupEntity(Loc.GetString("n14-oxygen-stand-connected"), ent, user);
            }
        });
    }
}
