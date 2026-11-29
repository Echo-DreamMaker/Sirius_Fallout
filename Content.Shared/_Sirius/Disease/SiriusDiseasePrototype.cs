// #Sirius Add: YAML-driven disease definition for the Sirius disease mechanic.
using Robust.Shared.Localization;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.Manager.Attributes;

namespace Content.Shared._Sirius.Disease;

/// <summary>
/// #Sirius Add: a disease, virus, wound infection or organ disease.
/// Sources decide how it is caught, effects are symptoms, cures and suppressors are medicine.
/// </summary>
[Prototype("siriusDisease")]
public sealed partial class SiriusDiseasePrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public LocId Name { get; private set; } = string.Empty;

    [DataField]
    public LocId Description { get; private set; } = string.Empty;

    [DataField]
    public SiriusDiseaseCategory Category { get; private set; } = SiriusDiseaseCategory.Disease;

    /// <summary>Seconds between symptom/cure checks.</summary>
    [DataField]
    public float TickTime { get; private set; } = 5f;

    /// <summary>
    /// #Sirius Add: multiplies how fast a disease advances. The engineered evolution virus
    /// uses 2 so it reaches each stage in half the real time.
    /// </summary>
    [DataField]
    public float TickRateMultiplier { get; private set; } = 1f;

    /// <summary>Ascending stage thresholds in seconds. Empty means a single stage 0.</summary>
    [DataField]
    public List<float> Stages { get; private set; } = new() { 0f };

    // #Sirius Add: viruses spread to living characters in this radius (in tiles).
    [DataField]
    public float SpreadRadius { get; private set; } = 2f;

    // #Sirius Change: default airborne spread chance halved again (0.025 -> 0.0125).
    [DataField]
    public float SpreadChance { get; private set; } = 0.0125f;

    /// <summary>#Sirius Add: chance multiplier when the sick character wears a mask.</summary>
    [DataField]
    public float MaskProtection { get; private set; } = 0.5f;

    /// <summary>#Sirius Add: chance per tick that an infection moves to another body part.</summary>
    [DataField]
    public float PartSpreadChance { get; private set; }

    /// <summary>#Sirius Add: organ slot (e.g. liver) occupied by an organ disease.</summary>
    [DataField]
    public string? TargetOrganSlot { get; private set; }

    /// <summary>#Sirius Add: accumulated virus ticks that are lethal. Viruses have no time cure.</summary>
    [DataField]
    public float VirusDeathTicks { get; private set; } = 100f;

    /// <summary>#Sirius Add: optional per-virus text visible in details range.</summary>
    [DataField]
    public LocId ExamineMild { get; private set; } = string.Empty;

    /// <summary>#Sirius Add: optional per-virus text for the severe stage.</summary>
    [DataField]
    public LocId ExamineSevere { get; private set; } = string.Empty;

    [DataField]
    public List<SiriusDiseaseSource> Sources { get; private set; } = new();

    [DataField]
    public List<SiriusDiseaseEffect> Effects { get; private set; } = new();

    [DataField]
    public List<SiriusDiseaseCure> Cures { get; private set; } = new();

    /// <summary>#Sirius Add: reagents that slow progression instead of curing it.</summary>
    [DataField]
    public List<SiriusDiseaseSuppressor> Suppressors { get; private set; } = new();

    /// <summary>#Sirius Add: rest, hydration and food can also slow a virus.</summary>
    [DataField]
    public List<SiriusHomeRemedySuppressor> HomeRemedySuppressors { get; private set; } = new();
}
