using Robust.Shared.GameStates;

namespace Content.Shared._Sirius.Metabolism;

/// <summary>
/// Sirius: trait-driven metabolism modifiers (fast/slow metabolism).
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class SiriusMetabolismComponent : Component
{
    /// <summary>
    /// Multiplier applied to hunger/thirst decay. >1 means faster decay (more eating/drinking).
    /// </summary>
    [DataField, AutoNetworkedField]
    public float NeedDecayMultiplier = 1f;

    [DataField, AutoNetworkedField]
    public float AppliedNeedDecayMultiplier = 1f;

    /// <summary>
    /// Multiplier for chem metabolism delay/rate behavior. >1 means slower chems.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float ChemMetabolismMultiplier = 1f;

    /// <summary>
    /// Additive modifier to addiction chance (e.g. 0.1 = +10%).
    /// </summary>
    [DataField, AutoNetworkedField]
    public float AddictionChanceModifier = 0f;

    /// <summary>
    /// #Sirius Add: multiplier for non-permanent addiction duration. Fast metabolism cuts it.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float AddictionDurationMultiplier = 1f;
}
