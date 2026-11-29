// #Sirius Add: per-organ infection state. Organs have no damage of their own, so the
// host body part's damage is used for the infection roll and treatment.
using Robust.Shared.Serialization;
using Robust.Shared.Serialization.Manager.Attributes;

namespace Content.Shared._Sirius.Disease.Components;

/// <summary>
/// #Sirius Add: one infected organ. Progress and immunity use the same 0..100 scale as
/// wound infections, but progression is slower and immunity requires an organ-specific drug.
/// </summary>
[Serializable, NetSerializable, DataDefinition]
public partial struct SiriusOrganInfectionState
{
    /// <summary>Infection progress, 0..100. At 100 the carrier dies.</summary>
    [DataField]
    public float Ticks;

    /// <summary>Organ immunity progress, 0..100.</summary>
    [DataField]
    public float ImmunityTicks;

    /// <summary>Once 100 is reached, this organ cannot be reinfected.</summary>
    [DataField]
    public bool Immune;

    /// <summary>Damage of the host body part at the start of the current stability window.</summary>
    [DataField]
    public float HostDamage;

    /// <summary>Host-part damage healed by medical treatment.</summary>
    [DataField]
    public float TreatedDamage;

    /// <summary>Time without a significant (>=5) change of the host part's damage.</summary>
    [DataField]
    public float StabilitySeconds;

    /// <summary>Last observed host-part damage, used to detect significant changes.</summary>
    [DataField]
    public float LastDamage;

    /// <summary>Remaining time after the correct drug was last seen in the bloodstream.</summary>
    [DataField]
    public float MedicineSeconds;

    /// <summary>Cached 1..5 severity for effects and the analyzer.</summary>
    [DataField]
    public int Stage;

    /// <summary>Timer for severity-dependent symptoms.</summary>
    [DataField]
    public float EffectAccumulator;

    public SiriusOrganInfectionState(float damage)
    {
        Ticks = 0f;
        ImmunityTicks = 0f;
        Immune = false;
        HostDamage = damage;
        TreatedDamage = 0f;
        StabilitySeconds = 0f;
        LastDamage = damage;
        MedicineSeconds = 0f;
        Stage = 1;
        EffectAccumulator = 0f;
    }
}
