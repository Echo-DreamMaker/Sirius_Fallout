// #Sirius Add: a pending vaccination that grants immunity only after its observation window.
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Serialization.Manager.Attributes;

namespace Content.Shared._Sirius.Disease.Components;

/// <summary>
/// #Sirius Add: stored on the carrier while a vaccination is taking effect. If the character
/// catches the same virus before the deadline, the vaccination is wasted.
/// </summary>
[Serializable, NetSerializable]
[DataDefinition]
public partial struct SiriusVaccinationState
{
    [DataField]
    public ProtoId<SiriusDiseasePrototype> Disease;

    [DataField]
    public TimeSpan ExpiresAt;

    public SiriusVaccinationState(ProtoId<SiriusDiseasePrototype> disease, TimeSpan expiresAt)
    {
        Disease = disease;
        ExpiresAt = expiresAt;
    }
}
