using Content.Server.Paper;
using Content.Shared._N14.Medical;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Interaction;
using Content.Shared.Paper;
using Robust.Server.GameObjects;

namespace Content.Server._N14.Medical;

/// <summary>
/// Sirius Add: typewriter holds paper and opens its writable UI on interaction.
/// </summary>
public sealed class N14TypewriterSystem : EntitySystem
{
    [Dependency] private readonly ItemSlotsSystem _slots = default!;
    [Dependency] private readonly UserInterfaceSystem _ui = default!;
    [Dependency] private readonly PaperSystem _paper = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<N14TypewriterComponent, ActivateInWorldEvent>(OnActivate);
    }

    private void OnActivate(Entity<N14TypewriterComponent> ent, ref ActivateInWorldEvent args)
    {
        if (args.Handled)
            return;

        if (!_slots.TryGetSlot(ent, ent.Comp.SlotId, out var slot) || slot.Item is not { } paper)
            return;
        if (!TryComp<PaperComponent>(paper, out var paperComp))
            return;

        args.Handled = true;
        paperComp.Mode = SharedPaperComponent.PaperAction.Write;
        _ui.TryOpenUi(paper, SharedPaperComponent.PaperUiKey.Key, args.User);
        _paper.UpdateUserInterface(paper, paperComp);
    }
}
