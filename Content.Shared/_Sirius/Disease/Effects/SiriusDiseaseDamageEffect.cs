// #Sirius Add: damage symptom. Can hit the whole body or only the infected part/organ.
using Content.Shared.Damage;
using Robust.Shared.Serialization.Manager.Attributes;

namespace Content.Shared._Sirius.Disease.Effects;

[DataDefinition]
public sealed partial class SiriusDiseaseDamageEffect : SiriusDiseaseEffect
{
    [DataField(required: true)]
    public Dictionary<string, float> Damage { get; private set; } = new();

    /// <summary>#Sirius Add: damage the targeted part/organ instead of the whole body.</summary>
    [DataField]
    public bool TargetOnly { get; private set; }

    public override void Effect(SiriusDiseaseEffectArgs args)
    {
        var spec = new DamageSpecifier();
        foreach (var (type, amount) in Damage)
            spec.DamageDict.Add(type, amount);

        var damageable = args.Entities.System<DamageableSystem>();

        if (TargetOnly && args.TargetPart is { } part)
        {
            damageable.TryChangeDamage(part, spec, interruptsDoAfters: false, canSever: false);
            return;
        }

        damageable.TryChangeDamage(args.Target, spec, interruptsDoAfters: false, canSever: false);
    }
}
