// #Sirius Add: cure conditions evaluated on disease ticks.
using System.Collections.Generic;
using Robust.Shared.Serialization.Manager.Attributes;

namespace Content.Shared._Sirius.Disease;

/// <summary>
/// #Sirius Add: any satisfied cure removes the disease. Empty Stages means all stages.
/// </summary>
[ImplicitDataDefinitionForInheritors]
public abstract partial class SiriusDiseaseCure
{
    [DataField]
    public List<int> Stages { get; private set; } = new();

    public virtual bool Cure(SiriusDiseaseEffectArgs args) => false;
}

/// <summary>
/// #Sirius Add: recovers after the disease has run its course.
/// #Sirius Change: Durations lets one disease keep several possible courses without
/// creating duplicate prototypes with the same player-facing name.
/// </summary>
[DataDefinition]
public sealed partial class SiriusTimeCure : SiriusDiseaseCure
{
    [DataField]
    public float MaxDuration { get; private set; } = 300f;

    /// <summary>#Sirius Add: when set, one value is rolled when the disease is contracted.</summary>
    [DataField]
    public List<float> Durations { get; private set; } = new();

    public override bool Cure(SiriusDiseaseEffectArgs args)
    {
        var duration = args.Instance.TimeCureDuration > 0f
            ? args.Instance.TimeCureDuration
            : MaxDuration;

        return args.Instance.Elapsed >= duration;
    }
}

/// <summary>
/// #Sirius Add: a reagent in the bloodstream cures the disease. Checked by the server system
/// because BloodstreamComponent is server-side.
/// </summary>
[DataDefinition]
public sealed partial class SiriusReagentCure : SiriusDiseaseCure
{
    [DataField(required: true)]
    public string Reagent { get; private set; } = string.Empty;

    [DataField]
    public float MinAmount { get; private set; } = 5f;
}

/// <summary>
/// #Sirius Add: bed rest, plenty of fluids and hot food cure a virus.
/// Checked by the server system because sleep and thirst state are mutable gameplay state.
/// </summary>
[DataDefinition]
public sealed partial class SiriusHomeRemedyCure : SiriusDiseaseCure
{
    [DataField]
    public bool RequireRest { get; private set; } = true;

    [DataField]
    public float MinThirst { get; private set; } = 450f;

    /// <summary>Eaten food prototypes or the shared Soup tag recorded by the server.</summary>
    [DataField]
    public List<string> Foods { get; private set; } = new();

    /// <summary>
    /// #Sirius Add: any recently eaten food counts. Used by remedies that ask for
    /// nutrition without naming a specific dish.
    /// </summary>
    [DataField]
    public bool RequireAnyFood { get; private set; }
}

/// <summary>#Sirius Add: any one home-remedy condition slows viral progression.</summary>
[DataDefinition]
public sealed partial class SiriusHomeRemedySuppressor
{
    [DataField]
    public bool CheckRest { get; private set; } = true;

    [DataField]
    public float MinThirst { get; private set; } = 450f;

    [DataField]
    public List<string> Foods { get; private set; } = new();

    [DataField]
    public float Multiplier { get; private set; } = 0.5f;
}

/// <summary>#Sirius Add: severe blood loss starvation cures the engineered evolution virus.</summary>
[DataDefinition]
public sealed partial class SiriusLowBloodCure : SiriusDiseaseCure
{
    [DataField]
    public float MaxFraction { get; private set; } = 0.05f;
}

/// <summary>#Sirius Add: a reagent that slows progression without curing it.</summary>
[DataDefinition]
public sealed partial class SiriusDiseaseSuppressor
{
    [DataField(required: true)]
    public string Reagent { get; private set; } = string.Empty;

    [DataField]
    public float MinAmount { get; private set; } = 1f;

    [DataField]
    public float Multiplier { get; private set; } = 0.25f;
}
