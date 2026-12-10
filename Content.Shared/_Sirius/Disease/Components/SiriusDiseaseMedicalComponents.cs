// #Sirius Add: components of the Sirius disease diagnosis/vaccination chain.
namespace Content.Shared._Sirius.Disease.Components;

/// <summary>#Sirius Add: a single-use blood sample taken from an infected character.</summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class SiriusBloodSampleComponent : Component
{
    [DataField]
    public float DrawDelay { get; private set; } = 2f;

    [DataField]
    public float AnalysisDelay { get; private set; } = 3f;

    [DataField, AutoNetworkedField]
    public bool Used { get; set; }

    [DataField, AutoNetworkedField]
    public bool Analyzed { get; set; }

    [DataField, AutoNetworkedField]
    public string? Disease { get; set; }
}

/// <summary>#Sirius Add: a vaccine that immunizes against one virus.</summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class SiriusVaccineComponent : Component
{
    [DataField]
    public float InjectDelay { get; private set; } = 3f;

    [DataField, AutoNetworkedField]
    public bool Used { get; set; }

    [DataField, AutoNetworkedField]
    public string? Disease { get; set; }
}

/// <summary>#Sirius Add: a prophylactic vaccination that needs time to take effect.</summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class SiriusVaccinationComponent : Component
{
    [DataField]
    public float InjectDelay { get; private set; } = 3f;

    [DataField, AutoNetworkedField]
    public bool Used { get; set; }

    [DataField, AutoNetworkedField]
    public string? Disease { get; set; }

    [DataField, AutoNetworkedField]
    public string? StatusKey { get; set; }
}

/// <summary>#Sirius Add: vaccinator that turns analyzed blood into five vaccine doses.</summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class SiriusVaccinatorComponent : Component
{
    [DataField]
    public float ProcessDelay { get; private set; } = 8f;

    [DataField]
    public int DoseCount { get; private set; } = 5;

    [ViewVariables, AutoNetworkedField]
    public bool Processing;

    [ViewVariables, AutoNetworkedField]
    public float Accumulator;

    [ViewVariables, AutoNetworkedField]
    public string? QueuedDisease;
}
