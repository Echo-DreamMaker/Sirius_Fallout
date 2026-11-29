// #Sirius Add: per-limb wound infection state.
using Robust.Shared.Serialization;
using Robust.Shared.Serialization.Manager.Attributes;

namespace Content.Shared._Sirius.Disease.Components;

/// <summary>
/// #Sirius Add: one infected body part. Ticks are floats so minute-based rates stay smooth,
/// while the displayed stage and severity are derived from <see cref="Ticks"/>.
/// </summary>
[Serializable, NetSerializable, DataDefinition]
public partial struct SiriusWoundInfectionState
{
    /// <summary>Infection progress, 0..100. At 100 the carrier dies.</summary>
    [DataField]
    public float Ticks;

    /// <summary>Limb immunity progress, 0..100.</summary>
    [DataField]
    public float ImmunityTicks;

    /// <summary>Once 100 is reached, this limb cannot be reinfected.</summary>
    [DataField]
    public bool Immune;

    /// <summary>Damage at the start of the current stability window.</summary>
    [DataField]
    public float WoundDamage;

    /// <summary>Damage healed by bandages or stimpacks during that window.</summary>
    [DataField]
    public float TreatedDamage;

    /// <summary>Time without a significant (>=5) change of the limb's damage.</summary>
    [DataField]
    public float StabilitySeconds;

    /// <summary>Last observed damage, used to detect significant changes.</summary>
    [DataField]
    public float LastDamage;

    /// <summary>Cached 1..5 severity for effects, examine and the analyzer.</summary>
    [DataField]
    public int Stage;

    /// <summary>Timer for severity-dependent symptoms.</summary>
    [DataField]
    public float EffectAccumulator;

    public SiriusWoundInfectionState(float damage)
    {
        Ticks = 0f;
        ImmunityTicks = 0f;
        Immune = false;
        WoundDamage = damage;
        TreatedDamage = 0f;
        StabilitySeconds = 0f;
        LastDamage = damage;
        Stage = 1;
        EffectAccumulator = 0f;
    }
}
