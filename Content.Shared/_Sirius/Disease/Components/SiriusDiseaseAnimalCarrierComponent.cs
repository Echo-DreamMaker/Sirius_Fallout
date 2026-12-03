// #Sirius Add: marks an animal or wild ghoul that can transmit diseases.
namespace Content.Shared._Sirius.Disease.Components;

/// <summary>
/// #Sirius Add: 3.75% of source animals receive this on MapInit. The listed diseases are the ones
/// this creature can pass on when it attacks or screams. Sources never become sick themselves.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class SiriusDiseaseAnimalCarrierComponent : Component
{
    [DataField, AutoNetworkedField]
    public List<ProtoId<SiriusDiseasePrototype>> Diseases = new();
}
