using Robust.Shared.GameStates;

namespace Content.Shared._Sirius.Traits.Assorted.Components;

/// <summary>
///     This is used for any trait that multiplies stamina CritThreshold
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class StaminaCritMultiplierComponent : Component
{
    /// <summary>
    ///     The amount that an entity's stamina critical threshold will be multiplied by.
    /// </summary>
    [DataField]
    public float CritThresholdMultiplier { get; private set; } = 1f;
}
