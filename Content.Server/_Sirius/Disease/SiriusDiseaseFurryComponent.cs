// #Sirius Add: remembers the voice a carrier had before the furry virus.
// Runtime-only state: the virus is cured by reagents or a vaccine, so the original
// speech verb, sounds and accent have to be restored without waiting for a stage reset.
using Content.Shared.Speech;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.Server._Sirius.Disease;

[RegisterComponent]
public sealed partial class SiriusDiseaseFurryComponent : Component
{
    /// <summary>#Sirius Add: true only when the virus added OwOAccentComponent itself.</summary>
    public bool AddedOwoAccent;

    public ProtoId<SpeechVerbPrototype>? OriginalSpeechVerb;
    public ProtoId<SpeechSoundsPrototype>? OriginalSpeechSounds;
}
