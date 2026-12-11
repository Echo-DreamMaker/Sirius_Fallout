using Robust.Shared.GameStates;

namespace Content.Shared._Sirius.Traits.Assorted.Components;

/// <summary>
///     This is used for any trait that modifies hunger/thirst component
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class HungerAndThirstModifierComponent : Component
{
    /// <summary>
    ///     The amount that an entity's base and actual hunger and thirst will be incremented by.
    /// </summary>
    [DataField]
    public float HungerAndThirstModifier { get; private set; } = 1f;
}
