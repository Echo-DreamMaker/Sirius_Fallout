// #Sirius Add: cough/sneeze symptom. The server system handles chat emotes.
using Robust.Shared.Serialization.Manager.Attributes;

namespace Content.Shared._Sirius.Disease.Effects;

[DataDefinition]
public sealed partial class SiriusDiseaseEmoteEffect : SiriusDiseaseEffect
{
    [DataField(required: true)]
    public string EmoteId { get; private set; } = "Cough";
}
