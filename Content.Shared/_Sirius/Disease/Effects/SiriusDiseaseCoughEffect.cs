// #Sirius Add: cough fit that briefly stops the character. Handled by the server system.
using Robust.Shared.Serialization.Manager.Attributes;

namespace Content.Shared._Sirius.Disease.Effects;

[DataDefinition]
public sealed partial class SiriusDiseaseCoughEffect : SiriusDiseaseEffect
{
    [DataField]
    public string EmoteId { get; private set; } = "Cough";

    /// <summary>Seconds the character spends coughing instead of moving.</summary>
    [DataField]
    public float StunDuration { get; private set; } = 2f;
}
