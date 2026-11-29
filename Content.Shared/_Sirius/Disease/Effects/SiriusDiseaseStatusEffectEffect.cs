// #Sirius Add: applies an existing status effect as a disease symptom.
using Content.Shared.StatusEffect;
using Robust.Shared.Serialization.Manager.Attributes;

namespace Content.Shared._Sirius.Disease.Effects;

[DataDefinition]
public sealed partial class SiriusDiseaseStatusEffectEffect : SiriusDiseaseEffect
{
    [DataField(required: true)]
    public string Key { get; private set; } = string.Empty;

    [DataField]
    public float Duration { get; private set; } = 10f;

    [DataField]
    public bool Refresh { get; private set; } = true;

    public override void Effect(SiriusDiseaseEffectArgs args)
    {
        args.Entities.System<StatusEffectsSystem>().TryAddStatusEffect(
            args.Target,
            Key,
            TimeSpan.FromSeconds(Duration),
            Refresh);
    }
}
