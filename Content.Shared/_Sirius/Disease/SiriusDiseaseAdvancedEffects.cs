// #Sirius Add: continuous symptoms for the expanded disease roster.
// Modifier effects are data only: SiriusDiseaseEffectsSystem reads them while the disease is active.
using Content.Shared._Misfits.Special;
using Content.Shared.Hands.Components;
using Content.Shared.Inventory;
using Content.Shared.Nutrition.Components;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Speech;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.Manager.Attributes;

namespace Content.Shared._Sirius.Disease;

/// <summary>#Sirius Add: temporary SPECIAL change applied on infection and cleared on recovery.</summary>
[DataDefinition]
public sealed partial class SiriusDiseaseSpecialEffect : SiriusDiseaseEffect
{
    [DataField(required: true)]
    public SpecialStat Stat { get; private set; }

    [DataField(required: true)]
    public int Amount { get; private set; }
}

/// <summary>#Sirius Add: multiplies walking and sprint speed.</summary>
[DataDefinition]
public sealed partial class SiriusDiseaseSpeedEffect : SiriusDiseaseEffect
{
    [DataField(required: true)]
    public float Multiplier { get; private set; } = 1f;
}

/// <summary>#Sirius Add: multiplies ranged weapon spread. Values above 1 mean worse accuracy.</summary>
[DataDefinition]
public sealed partial class SiriusDiseaseGunSpreadEffect : SiriusDiseaseEffect
{
    [DataField(required: true)]
    public float Multiplier { get; private set; } = 1f;
}

/// <summary>#Sirius Add: multiplies melee attack delay. Values above 1 mean slower swings.</summary>
[DataDefinition]
public sealed partial class SiriusDiseaseMeleeRateEffect : SiriusDiseaseEffect
{
    [DataField(required: true)]
    public float Multiplier { get; private set; } = 1f;
}

/// <summary>#Sirius Add: multiplies melee weapon damage.</summary>
[DataDefinition]
public sealed partial class SiriusDiseaseMeleeDamageEffect : SiriusDiseaseEffect
{
    [DataField(required: true)]
    public float Multiplier { get; private set; } = 1f;

    /// <summary>
    /// #Sirius Add: when set, only bare hands and the listed weapon prototypes get the bonus.
    /// Existing untargeted effects keep multiplying every melee weapon.
    /// </summary>
    [DataField]
    public bool RestrictWeapons { get; private set; }

    [DataField]
    public bool AllowBareHands { get; private set; } = true;

    [DataField]
    public List<string> Weapons { get; private set; } = new();
}

/// <summary>
/// #Sirius Add: multiplies incoming damage. A damage type restricts the effect to that type.
/// </summary>
[DataDefinition]
public sealed partial class SiriusDiseaseIncomingDamageEffect : SiriusDiseaseEffect
{
    [DataField(required: true)]
    public float Multiplier { get; private set; } = 1f;

    [DataField]
    public string? DamageType { get; private set; }
}

/// <summary>#Sirius Add: multiplies damage dealt to body parts.</summary>
[DataDefinition]
public sealed partial class SiriusDiseasePartDamageEffect : SiriusDiseaseEffect
{
    [DataField(required: true)]
    public float Multiplier { get; private set; } = 1f;
}

/// <summary>#Sirius Add: adds bleeding whenever the carrier takes damage.</summary>
[DataDefinition]
public sealed partial class SiriusDiseaseBleedOnDamageEffect : SiriusDiseaseEffect
{
    [DataField(required: true)]
    public float Amount { get; private set; } = 1f;
}

/// <summary>#Sirius Add: removes radiation damage whenever the carrier takes damage.</summary>
[DataDefinition]
public sealed partial class SiriusDiseaseRadiationLossEffect : SiriusDiseaseEffect
{
    [DataField(required: true)]
    public float Amount { get; private set; } = 2f;
}

/// <summary>#Sirius Add: applies a temporary slow whenever the carrier takes damage.</summary>
[DataDefinition]
public sealed partial class SiriusDiseaseInjurySlowEffect : SiriusDiseaseEffect
{
    [DataField]
    public string StatusKey { get; private set; } = "SlowedDown";

    [DataField(required: true)]
    public float Duration { get; private set; } = 10f;

    [DataField]
    public float Multiplier { get; private set; } = 0.5f;
}

/// <summary>#Sirius Add: multiplies the delay of every DoAfter started by the carrier.</summary>
[DataDefinition]
public sealed partial class SiriusDiseaseDoAfterEffect : SiriusDiseaseEffect
{
    [DataField(required: true)]
    public float Multiplier { get; private set; } = 1f;
}

/// <summary>#Sirius Add: which resource a periodic symptom drains.</summary>
public enum SiriusNutritionKind : byte
{
    Hunger,
    Thirst,
}

/// <summary>#Sirius Add: periodic hunger or thirst loss, applied on disease ticks.</summary>
[DataDefinition]
public sealed partial class SiriusDiseaseNutritionEffect : SiriusDiseaseEffect
{
    [DataField(required: true)]
    public SiriusNutritionKind Kind { get; private set; }

    /// <summary>Negative values drain the resource.</summary>
    [DataField(required: true)]
    public float Amount { get; private set; }

    public override void Effect(SiriusDiseaseEffectArgs args)
    {
        if (Kind == SiriusNutritionKind.Hunger)
        {
            args.Entities.System<HungerSystem>().ModifyHunger(args.Target, Amount);
            return;
        }

        if (args.Entities.TryGetComponent(args.Target, out ThirstComponent? thirst))
            args.Entities.System<ThirstSystem>().ModifyThirst(args.Target, thirst, Amount);
    }
}

/// <summary>
/// #Sirius Add: infection on a bare-handed melee hit. Handled by the transmission system so
/// the disease never spreads through the airborne radius used by other viruses.
/// </summary>
[DataDefinition]
public sealed partial class SiriusDiseaseMeleeSpreadEffect : SiriusDiseaseEffect
{
    // #Sirius Change: default spread chances halved (0.01 -> 0.005).
    [DataField]
    public float Chance { get; private set; } = 0.005f;
}

/// <summary>
/// #Sirius Add: infection through direct contact — being picked up, pulled, grabbed or hit
/// bare-handed. Handled by the transmission system; airborne spread uses the virus radius instead.
/// </summary>
[DataDefinition]
public sealed partial class SiriusDiseaseContactSpreadEffect : SiriusDiseaseEffect
{
    // #Sirius Change: default spread chances halved (0.01 -> 0.005).
    [DataField]
    public float Chance { get; private set; } = 0.005f;
}

/// <summary>#Sirius Add: a severe-stage fit that lashes out at a random nearby target.</summary>
[DataDefinition]
public sealed partial class SiriusDiseaseRageStrikeEffect : SiriusDiseaseEffect
{
    /// <summary>Maximum range; the melee weapon's own range is still respected.</summary>
    [DataField]
    public float Radius { get; private set; } = 1.5f;
}

/// <summary>
/// #Sirius Add: replaces the carrier's blood reagent with the engineered mutation reagent.
/// Applied on infection and again on ticks so any partial reversal cannot stick.
/// </summary>
[DataDefinition]
public sealed partial class SiriusDiseaseBloodMutationEffect : SiriusDiseaseEffect
{
    [DataField]
    public string Reagent { get; private set; } = "MutatingBlood";

    [DataField]
    public string RestoreReagent { get; private set; } = "Blood";

    /// <summary>#Sirius Add: a recovery normally turns the blood back; a mutation keeps it.</summary>
    [DataField]
    public bool RestoreOnCure { get; private set; } = true;
}

/// <summary>
/// #Sirius Add: chance to replace the character's species. The virus is removed when this happens;
/// <see cref="InsteadOfDeath"/> can make the mutation replace lethal progression instead of a severe-stage roll.
/// </summary>
[DataDefinition]
public sealed partial class SiriusDiseaseSpeciesMutationEffect : SiriusDiseaseEffect
{
    [DataField(required: true)]
    public string Species { get; private set; } = "SuperMutant";

    /// <summary>#Sirius Add: at lethal progression, this chance replaces death with a species mutation.</summary>
    [DataField]
    public bool InsteadOfDeath { get; private set; }

    /// <summary>#Sirius Add: successful mutation can grant permanent immunity to this disease.</summary>
    [DataField]
    public bool GrantImmunity { get; private set; }
}

/// <summary>
/// #Sirius Add: turns the carrier's speech into the furry accent. The OwO accent handles
/// exclamation marks and r/l replacement; this effect also supplies the voice and phrases.
/// Continuous parts are applied by SiriusDiseaseEffectsSystem and restored on recovery.
/// </summary>
[DataDefinition]
public sealed partial class SiriusDiseaseFurrySpeechEffect : SiriusDiseaseEffect
{
    [DataField("owoAccent")]
    public bool OwOAccent { get; private set; } = true;

    [DataField]
    public ProtoId<SpeechVerbPrototype>? SpeechVerb { get; private set; }

    [DataField]
    public ProtoId<SpeechSoundsPrototype>? SpeechSounds { get; private set; }

    /// <summary>#Sirius Add: localization ids of involuntary phrases spoken on disease ticks.</summary>
    [DataField]
    public List<string> Phrases { get; private set; } = new();
}

/// <summary>
/// #Sirius Add: hidden Vulpkanin markings grown by the severe-stage furry virus.
/// Markings are removed when the virus is cured, even if recovery comes from a reagent.
/// </summary>
[DataDefinition]
public sealed partial class SiriusDiseaseFurryMarkingEffect : SiriusDiseaseEffect
{
    [DataField]
    public List<string> Markings { get; private set; } = new();
}

/// <summary>
/// #Sirius Add: shared bare-hand and weapon checks for disease combat effects.
/// </summary>
public static class SiriusDiseaseMeleeHelper
{
    /// <summary>#Sirius Add: bare hands mean no held item, no gloves and the user's own melee.</summary>
    public static bool IsBareHands(IEntityManager entities, EntityUid user, EntityUid weapon)
    {
        if (weapon != user)
            return false;
        if (entities.TryGetComponent(user, out HandsComponent? hands) && hands.ActiveHandEntity != null)
            return false;
        if (entities.System<InventorySystem>().TryGetSlotEntity(user, "gloves", out _))
            return false;

        return true;
    }

    /// <summary>#Sirius Add: extracted from the entity query so weapon rules are unit-testable.</summary>
    public static bool AppliesTo(
        bool restrictWeapons,
        bool allowBareHands,
        IReadOnlyList<string> weapons,
        bool bareHands,
        string? weaponPrototype)
    {
        if (!restrictWeapons)
            return true;
        if (bareHands && allowBareHands)
            return true;

        return weaponPrototype is not null && weapons.Contains(weaponPrototype);
    }
}
