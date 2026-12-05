using Robust.Shared.Prototypes;

namespace Content.Shared._Misfits.Special.Prototypes;

[Prototype("specialTuning")]
public sealed partial class SpecialTuningPrototype : IPrototype
{
    // Code defaults keep the system usable in tests or when the tuning prototype
    // is not loaded. Production values should live in YAML.
    public static readonly SpecialTuningPrototype Fallback = new()
    {
        ID = "Fallback",
    };

    [IdDataField]
    public string ID { get; private set; } = default!;

    // Strength: melee output and carry handling.
    // #Sirius Change: linear ST curve — -2.5% below 5 and +3% above 5 per point.
    [DataField("strengthMeleeDamageMultiplierPerPoint")]
    public float StrengthMeleeDamageMultiplierPerPoint = 0.025f;

    // #Sirius Add: separate multiplier for Strength values above the baseline of 5.
    [DataField("strengthMeleeDamageAboveMultiplierPerPoint")]
    public float StrengthMeleeDamageAboveMultiplierPerPoint = 0.03f;

    [DataField("strengthUnarmedDamageMultiplierPerPoint")]
    public float StrengthUnarmedDamageMultiplierPerPoint = 0.03333333f;

    [DataField("strengthCarryPullSpeedMultiplierPerPoint")]
    public float StrengthCarryPullSpeedMultiplierPerPoint = 0.04f;

    // #Sirius Add: Strength-gated pulling. Load is measured in kilograms, with 5 Strength as the baseline.
    [DataField("pullBaseCapacity")]
    public float PullBaseCapacity = 450f;

    [DataField("pullCapacityPerStrength")]
    public float PullCapacityPerStrength = 80f;

    /// <summary>
    /// Fraction of the puller's capacity that can be dragged without a speed penalty.
    /// </summary>
    [DataField("pullFreeLoadRatio")]
    public float PullFreeLoadRatio = 0.5f;

    /// <summary>
    /// Movement multiplier at the puller's maximum capacity. Lower values make heavy objects harder to drag.
    /// </summary>
    [DataField("pullHeavySpeedMultiplier")]
    public float PullHeavySpeedMultiplier = 0.4f;

    /// <summary>
    /// Objects wider or taller than this many tiles start counting as bulky.
    /// </summary>
    [DataField("pullSizeFree")]
    public float PullSizeFree = 1f;

    /// <summary>
    /// Additional effective kilograms per tile above <see cref="PullSizeFree"/>.
    /// </summary>
    [DataField("pullSizeWeight")]
    public float PullSizeWeight = 150f;

    /// <summary>
    /// Minimum effective pull weight for entities with <see cref="Content.Shared.Vehicles.VehicleComponent"/>.
    /// </summary>
    [DataField("pullVehicleWeight")]
    public float PullVehicleWeight = 400f;

    /// <summary>
    /// Minimum effective pull weight for entities with <see cref="Content.Shared.Mech.Components.MechComponent"/>.
    /// </summary>
    [DataField("pullMechWeight")]
    public float PullMechWeight = 750f;

    // #Sirius Add: Strength contributes to health thresholds one point per point above 5.
    // Supermutants double this contribution in SpecialEnduranceSystem.
    [DataField("strengthHealthModifierPerPoint")]
    public float StrengthHealthModifierPerPoint = 1f;

    [DataField("strengthThrowSpeedMultiplierPerPoint")]
    public float StrengthThrowSpeedMultiplierPerPoint = 0.06666667f;

    // Perception: ranged accuracy, heavy gun handling, mining speed, and fire delay.
    [DataField("perceptionSpreadMultiplierPerPoint")]
    public float PerceptionSpreadMultiplierPerPoint = 0.03333333f;

    [DataField("perceptionVehicleSpreadMultiplierLow")]
    public float PerceptionVehicleSpreadMultiplierLow = 1.30f;

    [DataField("perceptionVehicleSpreadMultiplierHigh")]
    public float PerceptionVehicleSpreadMultiplierHigh = 1.06f;

    [DataField("perceptionHeavyGunMultiplierPerPoint")]
    public float PerceptionHeavyGunMultiplierPerPoint = 0.01333333f;

    [DataField("perceptionMineDelayMultiplierPerPoint")]
    public float PerceptionMineDelayMultiplierPerPoint = 0.03333333f;

    [DataField("perceptionFireDelayMultiplierPerPoint")]
    public float PerceptionFireDelayMultiplierPerPoint = 0.01333333f;

    // Endurance: survivability, needs, stamina, and toxin resistance.
    [DataField("enduranceStaminaCritThresholdPerPoint")]
    public float EnduranceStaminaCritThresholdPerPoint = 4f;

    // #Sirius Change: health thresholds use the linear stat delta: 4 per point above/below 5.
    [DataField("enduranceHealthModifierPerPoint")]
    public float EnduranceHealthModifierPerPoint = 4f;

    [DataField("enduranceNeedDecayMultiplierPerPoint")]
    public float EnduranceNeedDecayMultiplierPerPoint = 0.016f;

    [DataField("enduranceStaminaRecoveryMultiplierPerPoint")]
    public float EnduranceStaminaRecoveryMultiplierPerPoint = 0.02666667f;

    [DataField("enduranceToxinDamageMultiplierPerPoint")]
    public float EnduranceToxinDamageMultiplierPerPoint = 0.02f;

    // Charisma: economy, loadout points, presentation, and leadership hooks.
    [DataField("charismaTradeMultiplierPerPoint")]
    public float CharismaTradeMultiplierPerPoint = 0.01333333f;

    [DataField("charismaWarcryRangeMultiplierPerPoint")]
    public float CharismaWarcryRangeMultiplierPerPoint = 0.006667f;

    [DataField("charismaWarcryDurationMultiplierPerPoint")]
    public float CharismaWarcryDurationMultiplierPerPoint = 0.006667f;

    [DataField("charismaWarcrySpeedMultiplierPerPoint")]
    public float CharismaWarcrySpeedMultiplierPerPoint = 0.006667f;

    [DataField("charismaNeutralFollowerMinimum")]
    public int CharismaNeutralFollowerMinimum = 8;

    // Intelligence: crafting/medical quality-of-life gates.
    [DataField("intelligenceLatheTimeMultiplierPerPoint")]
    public float IntelligenceLatheTimeMultiplierPerPoint = 0.06666667f;

    [DataField("intelligenceLatheMaterialUseMultiplierPerPoint")]
    public float IntelligenceLatheMaterialUseMultiplierPerPoint = 0.03333333f;

    // Agility: movement and general action speed.
    [DataField("agilityMovementSpeedMultiplierPerPoint")]
    public float AgilityMovementSpeedMultiplierPerPoint = 0.01f;

    [DataField("agilityActionDelayMultiplierPerPoint")]
    public float AgilityActionDelayMultiplierPerPoint = 0.01333333f;

    // Ammo loading (fill do-afters) gets a much stronger Agility reward than the generic
    // action-delay multiplier above: high Agility feeds magazines significantly faster.
    [DataField("agilityAmmoFillMultiplierPerPoint")]
    public float AgilityAmmoFillMultiplierPerPoint = 0.08f;

    // Luck: critical hits and chance-based reward hooks.
    [DataField("luckCriticalChancePerPoint")]
    public float LuckCriticalChancePerPoint = 0.005f;

    [DataField("luckSingleShotCriticalChancePerPoint")]
    public float LuckSingleShotCriticalChancePerPoint = 0.03333333f;

    [DataField("luckCriticalDamageMultiplier")]
    public float LuckCriticalDamageMultiplier = 1.5f;

    [DataField("luckUnluckyDamageMultiplier")]
    public float LuckUnluckyDamageMultiplier = 0.5f;

    [DataField("luckLootChancePerPoint")]
    public float LuckLootChancePerPoint = 0.025f;

    // Luck: chance to dodge incoming bullets and hitscan shots.
    [DataField("luckDodgeChancePerPoint")]
    public float LuckDodgeChancePerPoint = 0.0075f;

    // Endurance: damage resistance to Poison and Radiation per point above average.
    [DataField("endurancePoisonResistancePerPoint")]
    public float EndurancePoisonResistancePerPoint = 0.1f;

    [DataField("enduranceRadiationResistancePerPoint")]
    public float EnduranceRadiationResistancePerPoint = 0.1f;

    // Strength: reduces the chance of the character being disarmed per point above average.
    [DataField("strengthDisarmProtectionPerPoint")]
    public float StrengthDisarmProtectionPerPoint = 0.08f;

    // Intelligence: energy-weapon misfire and drop penalties when INT < requirement.
    [DataField("intelligenceWeaponMisfireChancePerPoint")]
    public float IntelligenceWeaponMisfireChancePerPoint = 0.1f;

    [DataField("intelligenceWeaponDropChancePerPoint")]
    public float IntelligenceWeaponDropChancePerPoint = 0.05f;

    // Intelligence: low-INT speech corruption (pronunciation + mumbling).
    // Severity scales with the deficit below the requirement (4 - INT).
    [DataField("intelligenceVowelReplaceBaseChance")]
    public float IntelligenceVowelReplaceBaseChance = 0.2f;

    [DataField("intelligenceVowelReplaceChancePerPoint")]
    public float IntelligenceVowelReplaceChancePerPoint = 0.22f;

    [DataField("intelligenceMumbleMinWordsBase")]
    public int IntelligenceMumbleMinWordsBase = 6;

    [DataField("intelligenceMumbleChanceBase")]
    public float IntelligenceMumbleChanceBase = 0.1f;

    [DataField("intelligenceMumbleChancePerPoint")]
    public float IntelligenceMumbleChancePerPoint = 0.2f;

    // Perception: aiming mode range and accuracy bonuses.
    [DataField("perceptionAimZoomMultiplierPerPoint")]
    public float PerceptionAimZoomMultiplierPerPoint = 0.08f;

    [DataField("perceptionAimSpreadMultiplierPerPoint")]
    public float PerceptionAimSpreadMultiplierPerPoint = 0.02f;

    // Sniper rifles (tags: Sniper) get a stronger spread-reduction reward while aiming.
    [DataField("perceptionAimSpreadSniperMultiplierPerPoint")]
    public float PerceptionAimSpreadSniperMultiplierPerPoint = 0.05f;

    // Aiming camera: how far the viewport drifts toward the cursor while aim mode is active.
    [DataField("aimCameraChaseRate")]
    public float AimCameraChaseRate = 3.5f;

    [DataField("aimCameraNoWeaponRange")]
    public float AimCameraNoWeaponRange = 1.5f;

    [DataField("aimCameraWeaponBaseRange")]
    public float AimCameraWeaponBaseRange = 3f;

    [DataField("aimCameraWeaponProfileScale")]
    public float AimCameraWeaponProfileScale = 6f;

    [DataField("aimCameraSniperMultiplier")]
    public float AimCameraSniperMultiplier = 1.25f;

    [DataField("aimCameraScopeMultiplier")]
    public float AimCameraScopeMultiplier = 1.5f;

    [DataField("aimCameraOneHandMultiplier")]
    public float AimCameraOneHandMultiplier = 0.5f;

    [DataField("aimCameraWieldMultiplier")]
    public float AimCameraWieldMultiplier = 1.3f;

    [DataField("aimCameraRangeMultiplierPerPoint")]
    public float AimCameraRangeMultiplierPerPoint = 0.05f;

    [DataField("aimCameraMinRange")]
    public float AimCameraMinRange = 0.5f;

    // Aiming camera: damage- and Strength-driven shake that makes aiming wobble.
    // Shake scales with how far the player is toward their death threshold (which
    // Endurance raises); AimCameraShakeDamageLowRatio is where the tremor starts,
    // AimCameraShakeDamageHighRatio is where it saturates. Strength damps it
    // linearly (STR 10 = no shake, STR 1 = full shake). Psycho suppresses it.
    [DataField("aimCameraShakeDamageLowRatio")]
    public float AimCameraShakeDamageLowRatio = 0.2f;

    [DataField("aimCameraShakeDamageHighRatio")]
    public float AimCameraShakeDamageHighRatio = 0.9f;

    [DataField("aimCameraShakeMaxAmplitude")]
    public float AimCameraShakeMaxAmplitude = 1.75f;

    // Perception: motion-trace "infrared" reveal of living mobs through walls.
    // Requires a Perception of at least PerceptionTraceMinPerception. The instantly
    // lingering afterimage fades out over PerceptionTracePersistenceTime.
    [DataField("perceptionTraceMinPerception")]
    public int PerceptionTraceMinPerception = 8;

    [DataField("perceptionTraceRange")]
    public float PerceptionTraceRange = 13f;

    [DataField("perceptionTracePersistenceTime")]
    public float PerceptionTracePersistenceTime = 3f;

    [DataField("perceptionTraceMinAlpha")]
    public float PerceptionTraceMinAlpha = 0.3f;

    [DataField("perceptionTraceAlphaPerPoint")]
    public float PerceptionTraceAlphaPerPoint = 0.25f;
}
