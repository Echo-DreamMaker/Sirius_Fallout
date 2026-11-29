// #Sirius Add: components of the Sirius disease diagnosis/vaccination chain.
using Robust.Shared.GameObjects;
using Robust.Shared.Serialization.Manager.Attributes;

namespace Content.Shared._Sirius.Disease.Components;

/// <summary>#Sirius Add: a single-use blood sample taken from an infected character.</summary>
[RegisterComponent]
public sealed partial class SiriusBloodSampleComponent : Component
{
    [DataField]
    public float DrawDelay { get; private set; } = 2f;

    [DataField]
    public float AnalysisDelay { get; private set; } = 3f;

    [DataField]
    public bool Used { get; set; }

    [DataField]
    public bool Analyzed { get; set; }

    [DataField]
    public string? Disease { get; set; }
}

/// <summary>#Sirius Add: a vaccine that immunizes against one virus.</summary>
[RegisterComponent]
public sealed partial class SiriusVaccineComponent : Component
{
    [DataField]
    public float InjectDelay { get; private set; } = 3f;

    [DataField]
    public bool Used { get; set; }

    [DataField]
    public string? Disease { get; set; }
}

/// <summary>#Sirius Add: a prophylactic vaccination that needs time to take effect.</summary>
[RegisterComponent]
public sealed partial class SiriusVaccinationComponent : Component
{
    [DataField]
    public float InjectDelay { get; private set; } = 3f;

    [DataField]
    public bool Used { get; set; }

    [DataField]
    public string? Disease { get; set; }

    [DataField]
    public string? StatusKey { get; set; }
}

/// <summary>#Sirius Add: vaccinator that turns analyzed blood into five vaccine doses.</summary>
[RegisterComponent]
public sealed partial class SiriusVaccinatorComponent : Component
{
    [DataField]
    public float ProcessDelay { get; private set; } = 8f;

    [DataField]
    public int DoseCount { get; private set; } = 5;

    [ViewVariables]
    public bool Processing;

    [ViewVariables]
    public float Accumulator;

    [ViewVariables]
    public string? QueuedDisease;
}
