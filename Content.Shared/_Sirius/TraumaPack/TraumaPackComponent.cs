using Content.Shared.Inventory;

namespace Content.Shared._Sirius.TraumaPack;

/// <summary>
/// #Sirius Add: marks a wearable trauma pack. While worn in a matching inventory slot it can be
/// activated (see <see cref="Content.Shared.Item.ItemToggle.Components.ItemToggleComponent"/>)
/// to slowly inject its solution into the wearer, ~<see cref="InjectRate"/> units per second.
/// </summary>
[RegisterComponent]
public sealed partial class TraumaPackComponent : Component
{
    /// <summary>Name of the solution inside the pack that gets injected.</summary>
    [DataField]
    public string SolutionName = "food";

    /// <summary>How many units of solution are injected per second while activated.</summary>
    [DataField]
    public float InjectRate = 1f;

    /// <summary>Inventory slot flags the pack must be worn in to be activated.</summary>
    [DataField]
    public SlotFlags RequiredSlots = SlotFlags.BACK;

    /// <summary>Fractional units carried over between ticks. Runtime only.</summary>
    [ViewVariables]
    public float Accumulator;
}
