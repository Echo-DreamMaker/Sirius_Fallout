using Content.Shared._Sirius.TraumaPack;
using Content.Shared.Chemistry;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chemistry.Reaction;
using Content.Shared.FixedPoint;
using Content.Shared.Inventory;
using Content.Shared.Inventory.Events;
using Content.Shared.Item.ItemToggle;
using Content.Shared.Item.ItemToggle.Components;
using Content.Shared.Popups;
using Robust.Shared.Containers;

namespace Content.Server._Sirius.TraumaPack;

/// <summary>
/// #Sirius Add: an activated trauma pack worn in a matching slot injects its solution
/// into the wearer gradually (~1 unit per second).
/// </summary>
public sealed class TraumaPackSystem : EntitySystem
{
    [Dependency] private readonly SharedSolutionContainerSystem _solutionContainer = default!;
    [Dependency] private readonly InventorySystem _inventory = default!;
    [Dependency] private readonly ItemToggleSystem _toggle = default!;
    [Dependency] private readonly ReactiveSystem _reactiveSystem = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly SharedContainerSystem _containerSystem = default!;

    /// <summary>FixedPoint2 resolution is 0.01; convert accumulated units to integer cents.</summary>
    private const int CentsPerUnit = 100;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<TraumaPackComponent, ItemToggleActivateAttemptEvent>(OnActivateAttempt);
        SubscribeLocalEvent<TraumaPackComponent, GotUnequippedEvent>(OnUnequipped);
    }

    private void OnActivateAttempt(Entity<TraumaPackComponent> ent, ref ItemToggleActivateAttemptEvent args)
    {
        if (TryGetWearer(ent, out _))
            return;

        args.Cancelled = true;
        args.Popup = Loc.GetString("sirius-traumapack-not-worn");
    }

    private void OnUnequipped(Entity<TraumaPackComponent> ent, ref GotUnequippedEvent args)
    {
        ent.Comp.Accumulator = 0f;
        _toggle.TryDeactivate(ent.Owner);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<TraumaPackComponent, ItemToggleComponent>();
        while (query.MoveNext(out var uid, out var pack, out var toggle))
        {
            if (!toggle.Activated)
            {
                pack.Accumulator = 0f;
                continue;
            }

            // Only inject while actually worn in the required slot; stop otherwise.
            if (!TryGetWearer((uid, pack), out var wearer))
            {
                pack.Accumulator = 0f;
                _toggle.TryDeactivate((uid, toggle));
                continue;
            }

            // Source solution inside the pack.
            if (!_solutionContainer.TryGetSolution(uid, pack.SolutionName, out var packSoln, out var packSolution))
                continue;

            // Nothing left to inject.
            if (packSolution.Volume <= FixedPoint2.Zero)
            {
                pack.Accumulator = 0f;
                if (_toggle.TryDeactivate((uid, toggle)))
                    _popup.PopupEntity(Loc.GetString("sirius-traumapack-empty"), uid, wearer);
                continue;
            }

            pack.Accumulator += pack.InjectRate * frameTime;
            var cents = (int) MathF.Floor(pack.Accumulator * CentsPerUnit + 1e-4f);
            if (cents <= 0)
                continue;

            // Injection target inside the wearer.
            if (!_solutionContainer.TryGetInjectableSolution(wearer, out var targetSoln, out var targetSolution))
            {
                pack.Accumulator = 0f;
                continue;
            }

            var amount = FixedPoint2.FromCents(cents);
            var realAmount = FixedPoint2.Min(amount, packSolution.Volume, targetSolution.AvailableVolume);
            if (realAmount <= FixedPoint2.Zero)
            {
                pack.Accumulator = 0f;
                continue;
            }

            // Move units from the pack's solution into the wearer's injectable solution.
            var removedSolution = _solutionContainer.SplitSolution(packSoln.Value, realAmount);
            _reactiveSystem.DoEntityReaction(wearer, removedSolution, ReactionMethod.Injection);
            _solutionContainer.TryAddSolution(targetSoln.Value, removedSolution);
            pack.Accumulator -= removedSolution.Volume.Value / (float) CentsPerUnit;
        }
    }

    /// <summary>
    /// Returns the entity wearing this pack in a matching slot, if any.
    /// </summary>
    private bool TryGetWearer(Entity<TraumaPackComponent> ent, out EntityUid wearer)
    {
        wearer = default;

        if (!_containerSystem.TryGetContainingContainer(ent.Owner, out var container))
            return false;

        if (!_inventory.TryGetSlot(container.Owner, container.ID, out var slot))
            return false;

        if ((slot.SlotFlags & ent.Comp.RequiredSlots) != ent.Comp.RequiredSlots)
            return false;

        if (!HasComp<InventoryComponent>(container.Owner))
            return false;

        wearer = container.Owner;
        return true;
    }
}
