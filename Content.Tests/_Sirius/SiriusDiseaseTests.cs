// #Sirius Add: guards disease stages and the per-limb wound infection formulas.
using System;
using System.Linq;
using Content.Server._Sirius.Disease;
using Content.Shared._Sirius.Dirtiness;
using Content.Shared._Sirius.Disease;
using Content.Shared._Sirius.Disease.Components;
using Content.Shared._Sirius.Disease.Effects;
using Content.Shared.Body.Part;
using Content.Shared.FixedPoint;
using NUnit.Framework;
using LimbTreatment = Content.Server._Sirius.Disease.SiriusWoundInfectionSystem.LimbTreatment;

namespace Content.Tests._Sirius;

public sealed class SiriusDiseaseTests
{
    [TestCase(0f, 0)]
    [TestCase(29.99f, 0)]
    [TestCase(30f, 1)]
    [TestCase(89.99f, 1)]
    [TestCase(90f, 2)]
    [TestCase(1000f, 2)]
    public void StageFollowsThresholds(float elapsed, int expected)
    {
        float[] stages = { 0f, 30f, 90f };
        Assert.That(SiriusDiseaseSystem.GetStage(stages, elapsed), Is.EqualTo(expected));
    }

    [Test]
    public void EmptyStagesProduceStageZero()
    {
        Assert.That(SiriusDiseaseSystem.GetStage(Array.Empty<float>(), 500f), Is.EqualTo(0));
    }

    [Test]
    public void AllFourCategoriesAreDistinct()
    {
        Assert.Multiple(() =>
        {
            Assert.That((int) SiriusDiseaseCategory.Disease, Is.EqualTo(0));
            Assert.That((int) SiriusDiseaseCategory.Virus, Is.EqualTo(1));
            Assert.That((int) SiriusDiseaseCategory.Infection, Is.EqualTo(2));
            Assert.That((int) SiriusDiseaseCategory.OrganDisease, Is.EqualTo(3));
        });
    }

    [TestCase(0f, 1)]
    [TestCase(19.99f, 1)]
    [TestCase(20f, 2)]
    [TestCase(39.99f, 2)]
    [TestCase(40f, 3)]
    [TestCase(59.99f, 3)]
    [TestCase(60f, 4)]
    [TestCase(79.99f, 4)]
    [TestCase(80f, 5)]
    [TestCase(100f, 5)]
    public void InfectionStageFollowsTwentyTickSteps(float ticks, int expected)
    {
        Assert.That(SiriusWoundInfectionSystem.GetInfectionStage(ticks), Is.EqualTo(expected));
    }

    [TestCase(45f, 90f, 50f)]
    [TestCase(90f, 90f, 100f)]
    [TestCase(135f, 90f, 100f)]
    [TestCase(-10f, 90f, 0f)]
    [TestCase(50f, 0f, 0f)]
    public void DamagePercentIsClamped(float damage, float maxDamage, float expected)
    {
        Assert.That(SiriusWoundInfectionSystem.GetDamagePercent(damage, maxDamage), Is.EqualTo(expected));
    }

    [TestCase(0f, 1f)]
    [TestCase(1f, 1.5f)]
    [TestCase(2f, 2f)]
    [TestCase(6f, 2f)]
    public void TwoBleedingUnitsDoubleTheChance(float bleed, float expected)
    {
        Assert.That(SiriusWoundInfectionSystem.GetBleedingMultiplier(bleed), Is.EqualTo(expected));
    }

    [Test]
    public void DirtinessStatesSpanSevenSteps()
    {
        Assert.Multiple(() =>
        {
            Assert.That(SiriusWoundInfectionSystem.DirtinessDelta(SiriusDirtyState.Animal), Is.EqualTo(3));
            Assert.That(SiriusWoundInfectionSystem.DirtinessDelta(SiriusDirtyState.VeryDirty), Is.EqualTo(2));
            Assert.That(SiriusWoundInfectionSystem.DirtinessDelta(SiriusDirtyState.Dirty), Is.EqualTo(1));
            Assert.That(SiriusWoundInfectionSystem.DirtinessDelta(SiriusDirtyState.SlightlySmelly), Is.EqualTo(0));
            Assert.That(SiriusWoundInfectionSystem.DirtinessDelta(SiriusDirtyState.RelativelyClean), Is.EqualTo(-1));
            Assert.That(SiriusWoundInfectionSystem.DirtinessDelta(SiriusDirtyState.Clean), Is.EqualTo(-2));
            Assert.That(SiriusWoundInfectionSystem.DirtinessDelta(SiriusDirtyState.Fragrant), Is.EqualTo(-3));
        });
    }

    [Test]
    public void WorstPossibleChanceIsFortyTwoPointFivePercent()
    {
        // #Sirius Change: base infection chance halved, cleanliness influence doubled.
        var damageChance = SiriusWoundInfectionSystem.GetDamagePercent(90f, 90f) / 1600f;
        var bleedingChance = damageChance * SiriusWoundInfectionSystem.GetBleedingMultiplier(2f);
        var chance = bleedingChance + SiriusWoundInfectionSystem.DirtinessDelta(SiriusDirtyState.Animal) * 0.10f;

        Assert.That(chance, Is.EqualTo(0.425f).Within(0.0001f));
    }

    [Test]
    public void InfectionRateFollowsTreatmentAndRest()
    {
        var neutral = SiriusDirtyState.SlightlySmelly;
        Assert.Multiple(() =>
        {
            Assert.That(SiriusWoundInfectionSystem.InfectionTicksPerMinute(
                SiriusWoundInfectionSystem.LimbTreatment.None, false, neutral), Is.EqualTo(10f));
            Assert.That(SiriusWoundInfectionSystem.InfectionTicksPerMinute(
                SiriusWoundInfectionSystem.LimbTreatment.Partial, false, neutral), Is.EqualTo(5f));
            Assert.That(SiriusWoundInfectionSystem.InfectionTicksPerMinute(
                SiriusWoundInfectionSystem.LimbTreatment.Full, false, neutral), Is.EqualTo(2f));
            Assert.That(SiriusWoundInfectionSystem.InfectionTicksPerMinute(
                SiriusWoundInfectionSystem.LimbTreatment.Full, true, neutral), Is.EqualTo(1f));
            Assert.That(SiriusWoundInfectionSystem.InfectionTicksPerMinute(
                SiriusWoundInfectionSystem.LimbTreatment.Full, true, SiriusDirtyState.Animal), Is.EqualTo(4f));
        });
    }

    [Test]
    public void ImmunityRateIsNeverBelowOne()
    {
        Assert.Multiple(() =>
        {
            Assert.That(SiriusWoundInfectionSystem.ImmunityTicksPerMinute(false, SiriusDirtyState.SlightlySmelly), Is.EqualTo(2f));
            Assert.That(SiriusWoundInfectionSystem.ImmunityTicksPerMinute(true, SiriusDirtyState.SlightlySmelly), Is.EqualTo(4f));
            Assert.That(SiriusWoundInfectionSystem.ImmunityTicksPerMinute(true, SiriusDirtyState.Fragrant), Is.EqualTo(1f));
        });
    }

    [Test]
    public void OrganChanceIsHalfTheWoundDamageChance()
    {
        var neutral = SiriusDirtyState.SlightlySmelly;
        Assert.Multiple(() =>
        {
            // #Sirius Change: base infection chance halved, cleanliness influence doubled.
            Assert.That(SiriusOrganInfectionSystem.GetInfectionChance(90f, 90f, 0f, neutral), Is.EqualTo(0.015625f).Within(0.0001f));
            Assert.That(SiriusOrganInfectionSystem.GetInfectionChance(45f, 90f, 0f, neutral), Is.EqualTo(0.0078125f).Within(0.0001f));
            Assert.That(SiriusOrganInfectionSystem.GetInfectionChance(90f, 90f, 2f, neutral), Is.EqualTo(0.03125f).Within(0.0001f));
            Assert.That(SiriusOrganInfectionSystem.GetInfectionChance(90f, 90f, 2f, SiriusDirtyState.Animal), Is.EqualTo(0.18125f).Within(0.0001f));
            Assert.That(SiriusOrganInfectionSystem.GetInfectionChance(90f, 90f, 2f, SiriusDirtyState.Fragrant), Is.Zero);
        });
    }

    [Test]
    public void OrganRatesAreHalfProgressionAndDoubleImmunity()
    {
        var neutral = SiriusDirtyState.SlightlySmelly;
        Assert.Multiple(() =>
        {
            Assert.That(SiriusOrganInfectionSystem.InfectionTicksPerMinute(LimbTreatment.None, false, neutral), Is.EqualTo(5f));
            Assert.That(SiriusOrganInfectionSystem.InfectionTicksPerMinute(LimbTreatment.Partial, false, neutral), Is.EqualTo(2.5f));
            Assert.That(SiriusOrganInfectionSystem.InfectionTicksPerMinute(LimbTreatment.Full, false, neutral), Is.EqualTo(1f));
            Assert.That(SiriusOrganInfectionSystem.InfectionTicksPerMinute(LimbTreatment.Full, true, neutral), Is.EqualTo(0.5f));
            Assert.That(SiriusOrganInfectionSystem.InfectionTicksPerMinute(LimbTreatment.Full, true, SiriusDirtyState.Animal), Is.EqualTo(3.5f));
            Assert.That(SiriusOrganInfectionSystem.ImmunityTicksPerMinute(false, neutral), Is.EqualTo(4f));
            Assert.That(SiriusOrganInfectionSystem.ImmunityTicksPerMinute(true, neutral), Is.EqualTo(8f));
            Assert.That(SiriusOrganInfectionSystem.ImmunityTicksPerMinute(false, SiriusDirtyState.Fragrant), Is.EqualTo(1f));
        });
    }

    [Test]
    public void OrganMedicineDependsOnHostPartType()
    {
        Assert.Multiple(() =>
        {
            Assert.That(SiriusOrganInfectionSystem.MedicineForPart(BodyPartType.Torso), Is.EqualTo("Antidote"));
            Assert.That(SiriusOrganInfectionSystem.MedicineForPart(BodyPartType.Head), Is.EqualTo("HealingPowder"));
            Assert.That(SiriusOrganInfectionSystem.MedicineForPart(BodyPartType.Arm), Is.Null);
        });
    }

    [Test]
    public void OrganTreatmentFollowsHostPartDamage()
    {
        var state = new SiriusOrganInfectionState(50f) { TreatedDamage = 25f };
        Assert.Multiple(() =>
        {
            Assert.That(SiriusOrganInfectionSystem.GetTreatment(state, 50f), Is.EqualTo(SiriusWoundInfectionSystem.LimbTreatment.Partial));
            Assert.That(SiriusOrganInfectionSystem.GetTreatment(state, 0f), Is.EqualTo(SiriusWoundInfectionSystem.LimbTreatment.Full));
            Assert.That(SiriusOrganInfectionSystem.GetTreatment(new SiriusOrganInfectionState(50f), 50f), Is.EqualTo(SiriusWoundInfectionSystem.LimbTreatment.None));
        });
    }

    [Test]
    public void AnimalCarrierChanceIsThreePointSevenFivePercent()
    {
        // #Sirius Change: 15% -> 7.5% -> 3.75%.
        Assert.That(SiriusDiseaseTransmissionSystem.CarrierChance, Is.EqualTo(0.0375f));
    }

    [Test]
    public void ExpandedEffectTypesAreDistinct()
    {
        var types = new[]
        {
            typeof(SiriusDiseaseSpecialEffect),
            typeof(SiriusDiseaseSpeedEffect),
            typeof(SiriusDiseaseGunSpreadEffect),
            typeof(SiriusDiseaseMeleeRateEffect),
            typeof(SiriusDiseaseMeleeDamageEffect),
            typeof(SiriusDiseaseIncomingDamageEffect),
            typeof(SiriusDiseasePartDamageEffect),
            typeof(SiriusDiseaseBleedOnDamageEffect),
            typeof(SiriusDiseaseRadiationLossEffect),
            typeof(SiriusDiseaseInjurySlowEffect),
            typeof(SiriusDiseaseDoAfterEffect),
            typeof(SiriusDiseaseNutritionEffect),
            typeof(SiriusDiseaseMeleeSpreadEffect),
            typeof(SiriusDiseaseContactSpreadEffect),
            typeof(SiriusDiseaseRageStrikeEffect),
            typeof(SiriusDiseaseBloodMutationEffect),
            typeof(SiriusDiseaseSpeciesMutationEffect),
            typeof(SiriusDiseaseFurrySpeechEffect),
            typeof(SiriusDiseaseFurryMarkingEffect),
        };

        Assert.That(types.Distinct().Count(), Is.EqualTo(types.Length));
        foreach (var type in types)
            Assert.That(typeof(SiriusDiseaseEffect).IsAssignableFrom(type), Is.True, $"{type.Name} is not a disease effect");
    }

    [Test]
    public void ExpandedSourceAndCureTypesAreRegistered()
    {
        var sources = new[]
        {
            typeof(SiriusRadiationSource),
            typeof(SiriusIngestionSource),
            typeof(SiriusReagentSource),
            typeof(SiriusPoisonWaterSource),
            typeof(SiriusSwampTileSource),
            typeof(SiriusSleepingMattressSource),
            typeof(SiriusSpikeTrapSource),
            typeof(SiriusAnimalAttackSource),
            typeof(SiriusAnimalScreamSource),
            typeof(SiriusTransfusionSource),
        };

        Assert.Multiple(() =>
        {
            foreach (var type in sources)
                Assert.That(typeof(SiriusDiseaseSource).IsAssignableFrom(type), Is.True, $"{type.Name} is not a disease source");

            Assert.That(typeof(SiriusDiseaseCure).IsAssignableFrom(typeof(SiriusNoRadiationCure)), Is.True);
            Assert.That(typeof(SiriusDiseaseCure).IsAssignableFrom(typeof(SiriusOintmentCure)), Is.True);
            Assert.That(typeof(SiriusDiseaseCure).IsAssignableFrom(typeof(SiriusShowerCure)), Is.True);
            Assert.That(typeof(SiriusDiseaseCure).IsAssignableFrom(typeof(SiriusLowBloodCure)), Is.True);
        });
    }

    [TestCase(0f, 0)]
    [TestCase(30.99f, 0)]
    [TestCase(31f, 1)]
    [TestCase(60.99f, 1)]
    [TestCase(61f, 2)]
    [TestCase(100f, 2)]
    public void VirusStageFollowsThirtyTickSteps(float ticks, int expected)
    {
        Assert.That(SiriusDiseaseSystem.GetVirusStage(ticks), Is.EqualTo(expected));
    }

    [Test]
    public void VirusDiesAtOneHundredTicks()
    {
        Assert.Multiple(() =>
        {
            Assert.That(SiriusDiseaseSystem.VirusDeathTicks, Is.EqualTo(100f));
            Assert.That(SiriusDiseaseSystem.GetVirusStage(SiriusDiseaseSystem.VirusDeathTicks), Is.EqualTo(2));
        });
    }

    [Test]
    public void VirusRateVaccinationAndLethalDamageAreConfigured()
    {
        Assert.Multiple(() =>
        {
            Assert.That(SiriusDiseaseSystem.VirusTickRateDivisor, Is.EqualTo(4f));
            Assert.That(SiriusDiseaseSystem.VaccinationSeconds, Is.EqualTo(300f));
            Assert.That(SiriusDiseaseSystem.LethalDamageAmount, Is.EqualTo(300f));
        });
    }

    [Test]
    public void LethalDamageUsesPoisonForDiseasesAndCellularForViruses()
    {
        var disease = SiriusDiseaseSystem.GetLethalDamage(false);
        var virus = SiriusDiseaseSystem.GetLethalDamage(true);

        Assert.Multiple(() =>
        {
            Assert.That(disease.DamageDict, Has.Count.EqualTo(1));
            Assert.That(disease.DamageDict["Poison"], Is.EqualTo(FixedPoint2.New(300f)));
            Assert.That(virus.DamageDict, Has.Count.EqualTo(1));
            Assert.That(virus.DamageDict["Cellular"], Is.EqualTo(FixedPoint2.New(300f)));
        });
    }

    [TestCase(true, false, false, false, 0.0025f)]
    [TestCase(true, true, false, false, 0.0075f)]
    [TestCase(true, false, true, false, 0.0025f)]
    [TestCase(true, true, false, true, 0f)]
    [TestCase(false, false, true, false, 0f)]
    public void InfluenzaWaterChanceIsQuarterOrThreeQuarterPercent(
        bool inWater, bool dirty, bool wet, bool shower, float expected)
    {
        // #Sirius Change: the 1%/3% water chances were halved twice to 0.25%/0.75%.
        Assert.That(SiriusDiseaseSystem.GetWaterChance(0.0025f, 0.0075f, 0f, true, inWater, dirty, wet, shower),
            Is.EqualTo(expected).Within(0.00001f));
    }

    [Test]
    public void CoughEffectIsRegisteredAsDiseaseEffect()
    {
        Assert.That(typeof(SiriusDiseaseEffect).IsAssignableFrom(typeof(SiriusDiseaseCoughEffect)), Is.True);
        Assert.That(typeof(SiriusDiseaseCure).IsAssignableFrom(typeof(SiriusHomeRemedyCure)), Is.True);
        Assert.That(typeof(SiriusHomeRemedySuppressor).IsDefined(typeof(Robust.Shared.Serialization.Manager.Attributes.DataDefinitionAttribute), false), Is.True);
    }

    [Test]
    public void RabiesMechanicTypesAreRegistered()
    {
        Assert.Multiple(() =>
        {
            Assert.That(typeof(SiriusDiseaseEffect).IsAssignableFrom(typeof(SiriusDiseaseMeleeSpreadEffect)), Is.True);
            Assert.That(typeof(SiriusDiseaseEffect).IsAssignableFrom(typeof(SiriusDiseaseRageStrikeEffect)), Is.True);
            Assert.That(typeof(SiriusDiseaseCure).IsAssignableFrom(typeof(SiriusWashedCure)), Is.True);
            Assert.That(typeof(SiriusAnimalAttackSource).IsDefined(typeof(Robust.Shared.Serialization.Manager.Attributes.DataDefinitionAttribute), false), Is.True);
        });
    }

    [Test]
    public void ChickenpoxMechanicTypesAreRegistered()
    {
        Assert.Multiple(() =>
        {
            Assert.That(typeof(SiriusDiseaseEffect).IsAssignableFrom(typeof(SiriusDiseaseContactSpreadEffect)), Is.True);
            Assert.That(typeof(SiriusDiseaseCure).IsAssignableFrom(typeof(SiriusOintmentCure)), Is.True);
            Assert.That(typeof(SiriusDiseaseCure).IsAssignableFrom(typeof(SiriusShowerCure)), Is.True);
            Assert.That(typeof(SiriusHomeRemedyCure).GetProperty(nameof(SiriusHomeRemedyCure.RequireAnyFood)), Is.Not.Null);
        });
    }

    [Test]
    public void EvolutionMechanicTypesAreRegistered()
    {
        Assert.Multiple(() =>
        {
            Assert.That(typeof(SiriusDiseaseEffect).IsAssignableFrom(typeof(SiriusDiseaseBloodMutationEffect)), Is.True);
            Assert.That(typeof(SiriusDiseaseEffect).IsAssignableFrom(typeof(SiriusDiseaseSpeciesMutationEffect)), Is.True);
            Assert.That(typeof(SiriusDiseaseSource).IsAssignableFrom(typeof(SiriusTransfusionSource)), Is.True);
            Assert.That(typeof(SiriusDiseaseCure).IsAssignableFrom(typeof(SiriusLowBloodCure)), Is.True);
            Assert.That(typeof(SiriusDiseasePrototype).GetProperty(nameof(SiriusDiseasePrototype.TickRateMultiplier)), Is.Not.Null);
        });
    }

    [Test]
    public void FurryMechanicTypesAreRegistered()
    {
        Assert.Multiple(() =>
        {
            Assert.That(typeof(SiriusDiseaseEffect).IsAssignableFrom(typeof(SiriusDiseaseFurrySpeechEffect)), Is.True);
            Assert.That(typeof(SiriusDiseaseEffect).IsAssignableFrom(typeof(SiriusDiseaseFurryMarkingEffect)), Is.True);
            Assert.That(typeof(SiriusDiseaseFurrySpeechEffect).GetProperty(nameof(SiriusDiseaseFurrySpeechEffect.OwOAccent)), Is.Not.Null);
            Assert.That(typeof(SiriusDiseaseFurrySpeechEffect).GetProperty(nameof(SiriusDiseaseFurrySpeechEffect.Phrases)), Is.Not.Null);
            Assert.That(typeof(SiriusDiseaseFurryMarkingEffect).GetProperty(nameof(SiriusDiseaseFurryMarkingEffect.Markings)), Is.Not.Null);
        });
    }

    [TestCase(false, true, "N14MeleeHandsBrassKnuckle", true)]
    [TestCase(true, true, null, true)]
    [TestCase(true, false, "N14MeleeHandsBrassKnuckle", true)]
    [TestCase(false, false, "WeaponPistol", false)]
    [TestCase(false, true, "WeaponPistol", false)]
    public void MeleeDamageRestrictionAllowsOnlyHandsAndKnuckles(
        bool bareHands,
        bool allowBareHands,
        string weapon,
        bool expected)
    {
        var weapons = new[] { "N14MeleeHandsBrassKnuckle", "N14MeleeHandsGoldenKnuckle" };
        Assert.That(SiriusDiseaseMeleeHelper.AppliesTo(
            restrictWeapons: true,
            allowBareHands,
            weapons,
            bareHands,
            weapon), Is.EqualTo(expected));
    }

    [Test]
    public void UnrestrictedMeleeEffectsStillApplyToEveryWeapon()
    {
        Assert.That(SiriusDiseaseMeleeHelper.AppliesTo(false, false, Array.Empty<string>(), false, "WeaponKnife"), Is.True);
    }
}
