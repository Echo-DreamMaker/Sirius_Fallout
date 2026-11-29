// #Sirius Add: symptoms that a disease applies on each disease tick.
using Robust.Shared.GameObjects;
using Robust.Shared.Serialization.Manager.Attributes;

namespace Content.Shared._Sirius.Disease;

/// <summary>
/// #Sirius Add: base class for a disease symptom. Empty Stages means all stages.
/// </summary>
[ImplicitDataDefinitionForInheritors]
public abstract partial class SiriusDiseaseEffect
{
    [DataField]
    public float Probability { get; private set; } = 1f;

    [DataField]
    public List<int> Stages { get; private set; } = new();

    public virtual void Effect(SiriusDiseaseEffectArgs args)
    {
    }
}

/// <summary>#Sirius Add: context passed to a symptom.</summary>
public readonly struct SiriusDiseaseEffectArgs
{
    /// <summary>The sick character.</summary>
    public readonly EntityUid Target;

    /// <summary>The infected body part or organ, when the disease has a target.</summary>
    public readonly EntityUid? TargetPart;

    public readonly SiriusDiseasePrototype Disease;
    public readonly SiriusDiseaseInstance Instance;
    public readonly IEntityManager Entities;

    public SiriusDiseaseEffectArgs(
        EntityUid target,
        EntityUid? targetPart,
        SiriusDiseasePrototype disease,
        SiriusDiseaseInstance instance,
        IEntityManager entities)
    {
        Target = target;
        TargetPart = targetPart;
        Disease = disease;
        Instance = instance;
        Entities = entities;
    }
}
