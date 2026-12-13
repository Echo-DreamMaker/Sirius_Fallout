using Content.Shared._N14.Medical;
using Robust.Server.GameObjects;
using Robust.Shared.Containers;

namespace Content.Server._N14.Medical;

/// <summary>
/// Sirius Add: coffee machine changes state when a cup is inserted/removed.
/// </summary>
public sealed class N14CoffeeMachineSystem : EntitySystem
{
    [Dependency] private readonly AppearanceSystem _appearance = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<N14CoffeeMachineComponent, EntInsertedIntoContainerMessage>(OnChanged);
        SubscribeLocalEvent<N14CoffeeMachineComponent, EntRemovedFromContainerMessage>(OnChanged);
    }

    private void OnChanged(Entity<N14CoffeeMachineComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        if (args.Container.ID != ent.Comp.SlotId)
            return;
        _appearance.SetData(ent, N14CoffeeMachineVisuals.Cup, true);
    }

    private void OnChanged(Entity<N14CoffeeMachineComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        if (args.Container.ID != ent.Comp.SlotId)
            return;
        _appearance.SetData(ent, N14CoffeeMachineVisuals.Cup, false);
    }
}
