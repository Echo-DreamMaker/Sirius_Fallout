// #Sirius Add: marks an animal or wild ghoul that can transmit diseases.
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.Manager.Attributes;

namespace Content.Shared._Sirius.Disease.Components;

/// <summary>
/// #Sirius Add: 3.75% of source animals receive this on MapInit. The listed diseases are the ones
/// this creature can pass on when it attacks or screams. Sources never become sick themselves.
/// </summary>
[RegisterComponent]
public sealed partial class SiriusDiseaseAnimalCarrierComponent : Component
{
    [DataField]
    public List<ProtoId<SiriusDiseasePrototype>> Diseases = new();
}
