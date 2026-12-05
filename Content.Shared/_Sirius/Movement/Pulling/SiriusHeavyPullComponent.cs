// #Sirius Add: marks entities that are intentionally heavy to drag regardless of their fixture mass.
using Robust.Shared.GameStates;

namespace Content.Shared._Sirius.Movement.Pulling;

/// <summary>
/// Overrides or floors the effective pull weight of an entity.
/// Used for machines, vehicles and other objects whose fixture mass does not reflect how hard they are to drag.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class SiriusHeavyPullComponent : Component
{
    /// <summary>
    /// Effective pull weight in kilograms. Zero keeps the normal fixture mass.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float PullWeight;

    /// <summary>
    /// Minimum Strength required to pull this entity at all, regardless of its weight.
    /// </summary>
    [DataField, AutoNetworkedField]
    public int MinStrength;
}
