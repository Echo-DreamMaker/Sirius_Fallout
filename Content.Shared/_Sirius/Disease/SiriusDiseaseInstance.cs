// #Sirius Add: per-character state of one disease.
using Robust.Shared.Serialization;
using Robust.Shared.Serialization.Manager.Attributes;

namespace Content.Shared._Sirius.Disease;

/// <summary>
/// #Sirius Add: mutable state of an active disease. Stored per disease on the carrier.
/// TargetSlot is a body-part slot for infections and an organ slot for organ diseases.
/// </summary>
[Serializable, NetSerializable, DataDefinition]
public partial struct SiriusDiseaseInstance
{
    [DataField]
    public float Elapsed;

    [DataField]
    public int Stage;

    [DataField]
    public float TickAccumulator;

    [DataField]
    public string? TargetSlot;

    /// <summary>
    /// #Sirius Add: rolled duration for diseases with several possible courses.
    /// Zero means the prototype's fixed MaxDuration is used.
    /// </summary>
    [DataField]
    public float TimeCureDuration;

    public SiriusDiseaseInstance(
        float elapsed = 0f,
        int stage = 0,
        string? targetSlot = null,
        float timeCureDuration = 0f)
    {
        Elapsed = elapsed;
        Stage = stage;
        TickAccumulator = 0f;
        TargetSlot = targetSlot;
        TimeCureDuration = timeCureDuration;
    }
}
