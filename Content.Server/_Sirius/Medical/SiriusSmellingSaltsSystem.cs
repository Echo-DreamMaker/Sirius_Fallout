using Content.Server.Body.Systems;
using Content.Shared._Sirius.Medical;
using Content.Shared.Chemistry.Components;
using Content.Shared.DoAfter;
using Content.Shared.IdentityManagement;
using Content.Shared.Interaction;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;

namespace Content.Server._Sirius.Medical;

/// <summary>
/// #Sirius Add: smelling salts can also be used on living mobs (injects the reagent).
/// Crit/dead targets are left to the existing Misfits resuscitation flow.
/// </summary>
public sealed class SiriusSmellingSaltsSystem : EntitySystem
{
    [Dependency] private readonly SharedDoAfterSystem _doAfter = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly MobStateSystem _mobState = default!;
    [Dependency] private readonly BloodstreamSystem _bloodstream = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SiriusSmellingSaltsComponent, AfterInteractEvent>(OnAfterInteract);
        SubscribeLocalEvent<SiriusSmellingSaltsComponent, SiriusSmellingSaltsDoAfterEvent>(OnDoAfter);
    }

    private void OnAfterInteract(Entity<SiriusSmellingSaltsComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || args.Target == null || !args.CanReach)
            return;

        var target = args.Target.Value;

        // #Sirius Add: only living mobs here; crit/dead are handled by Misfits SmellingSaltsSystem.
        if (!TryComp<MobStateComponent>(target, out var mobState) || !_mobState.IsAlive(target, mobState))
            return;

        args.Handled = true;

        if (args.User == target)
        {
            _popup.PopupEntity(Loc.GetString("sirius-smelling-salts-use-self"), target, args.User);
        }
        else
        {
            var targetName = Identity.Entity(target, EntityManager);
            _popup.PopupEntity(Loc.GetString("sirius-smelling-salts-use-other", ("target", targetName)), target, args.User);
        }

        var ev = new SiriusSmellingSaltsDoAfterEvent();
        var doAfterArgs = new DoAfterArgs(EntityManager, args.User, ent.Comp.Delay, ev, ent, target: target, used: ent)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = true,
        };

        _doAfter.TryStartDoAfter(doAfterArgs);
    }

    private void OnDoAfter(Entity<SiriusSmellingSaltsComponent> ent, ref SiriusSmellingSaltsDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || args.Target == null)
            return;

        var target = args.Target.Value;
        if (!TryComp<MobStateComponent>(target, out var mobState) || !_mobState.IsAlive(target, mobState))
            return;

        args.Handled = true;

        var solution = new Solution(ent.Comp.Reagent, ent.Comp.Amount);
        _bloodstream.TryAddToChemicals(target, solution);

        if (args.User == target)
        {
            _popup.PopupEntity(Loc.GetString("sirius-smelling-salts-success-self"), target, args.User);
        }
        else
        {
            var targetName = Identity.Entity(target, EntityManager);
            _popup.PopupEntity(Loc.GetString("sirius-smelling-salts-success-other", ("target", targetName)), target, args.User);
        }

        QueueDel(ent);
    }
}
