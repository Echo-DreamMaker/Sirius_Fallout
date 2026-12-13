using Content.Server._Sirius.Dirtiness;
using Content.Shared._Sirius.Wet;
using Content.Shared.DoAfter;
using Content.Shared.IdentityManagement;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Content.Shared.StatusEffect;

namespace Content.Server._Sirius.Wet;

/// <summary>
/// #Sirius Add: using a towel on a wet character removes the Wet status effect after a short do-after.
/// </summary>
public sealed class SiriusTowelDrySystem : EntitySystem
{
    [Dependency] private readonly SharedDoAfterSystem _doAfter = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly StatusEffectsSystem _status = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SiriusTowelDryComponent, AfterInteractEvent>(OnAfterInteract);
        SubscribeLocalEvent<SiriusTowelDryComponent, SiriusTowelDryDoAfterEvent>(OnDoAfter);
    }

    private void OnAfterInteract(Entity<SiriusTowelDryComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || args.Target == null || !args.CanReach)
            return;

        var target = args.Target.Value;
        if (!_status.HasStatusEffect(target, SiriusDirtySystem.WetKey))
            return;

        args.Handled = true;

        var userName = Identity.Entity(args.User, EntityManager);
        var targetName = Identity.Entity(target, EntityManager);

        if (args.User == target)
        {
            _popup.PopupEntity(Loc.GetString("sirius-towel-dry-start-self"), target, args.User);
        }
        else
        {
            _popup.PopupEntity(Loc.GetString("sirius-towel-dry-start-other", ("user", userName), ("target", targetName)), target, args.User);
        }

        var ev = new SiriusTowelDryDoAfterEvent();
        var doAfterArgs = new DoAfterArgs(EntityManager, args.User, ent.Comp.Delay, ev, ent, target: target, used: ent)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = true,
        };

        _doAfter.TryStartDoAfter(doAfterArgs);
    }

    private void OnDoAfter(Entity<SiriusTowelDryComponent> ent, ref SiriusTowelDryDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || args.Target == null)
            return;

        var target = args.Target.Value;
        if (!_status.HasStatusEffect(target, SiriusDirtySystem.WetKey))
            return;

        args.Handled = true;
        _status.TryRemoveStatusEffect(target, SiriusDirtySystem.WetKey);

        if (args.User == target)
        {
            _popup.PopupEntity(Loc.GetString("sirius-towel-dry-success-self"), target, args.User);
        }
        else
        {
            var targetName = Identity.Entity(target, EntityManager);
            _popup.PopupEntity(Loc.GetString("sirius-towel-dry-success-other", ("target", targetName)), target, args.User);
        }
    }
}
