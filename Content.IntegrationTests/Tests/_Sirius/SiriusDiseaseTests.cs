// #Sirius Add: integration tests for diseases, virus spread, per-limb wound infections and cures.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.Server.Body.Components;
using Content.Server.Speech.Components;
using Content.Server._Sirius.Dirtiness;
using Content.Server._Sirius.Disease;
using Content.Shared._Misfits.Special;
using Content.Shared._Misfits.Special.Components;
using Content.Shared._Shitmed.Body.Events;
using Content.Shared._Sirius.Disease;
using Content.Shared._Sirius.Disease.Components;
using Content.Shared._Sirius.Disease.Effects;
using Content.Shared._Sirius.Dirtiness;
using Content.Shared._Sirius.Wet;
using Content.Shared.Alert;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Markings;
using Content.Shared.Bed.Sleep;
using Content.Shared.Buckle;
using Content.Shared.Buckle.Components;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Body.Events;
using Content.Shared.Body.Organ;
using Content.Shared.Body.Part;
using Content.Shared.Body.Systems;
using Content.Shared.Chemistry.Components.SolutionManager;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Armor;
using Content.Shared.Damage;
using Content.Shared.Examine;
using Content.Shared.FixedPoint;
using Content.Shared.Inventory;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Pulling.Events;
using Content.Shared.Pulling.Events;
using Content.Shared.Rejuvenate;
using Content.Shared.Nutrition.Components;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Showers;
using Content.Shared.Speech;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.IntegrationTests.Tests._Sirius;

[TestFixture]
public sealed class SiriusDiseaseTests
{
    [TestPrototypes]
    private const string TestDiseases = @"
- type: siriusDisease
  id: SiriusTestVirus
  name: sirius-disease-test-virus-name
  category: Virus
  tickTime: 1
  spreadRadius: 2
  spreadChance: 1
- type: siriusDisease
  id: SiriusTestDogBiteVirus
  name: sirius-disease-test-virus-name
  category: Virus
  tickTime: 1
  sources:
  - !type:SiriusAnimalAttackSource
    creatures: [N14MobDogFeral]
    chance: 1
    ignoreCarrier: true
- type: siriusDisease
  id: SiriusTestMeleeVirus
  name: sirius-disease-test-virus-name
  category: Virus
  tickTime: 1
  stages: [0, 31, 61]
  spreadRadius: 0
  spreadChance: 0
  effects:
  - !type:SiriusDiseaseMeleeSpreadEffect
    chance: 1
    stages: [1]
- type: siriusDisease
  id: SiriusTestRageVirus
  name: sirius-disease-test-virus-name
  category: Virus
  tickTime: 1
  stages: [0, 31, 61]
  effects:
  - !type:SiriusDiseaseRageStrikeEffect
    probability: 1
    radius: 2
    stages: [2]
- type: siriusDisease
  id: SiriusTestChickenpoxBiteVirus
  name: sirius-disease-test-virus-name
  category: Virus
  tickTime: 1
  sources:
  - !type:SiriusAnimalAttackSource
    creatures: [N14MobGhoulFeral]
    chance: 1
    ignoreCarrier: true
- type: siriusDisease
  id: SiriusTestContactVirus
  name: sirius-disease-test-virus-name
  category: Virus
  tickTime: 1
  spreadRadius: 3
  # Keep unrelated contact tests deterministic under the halved airborne chance.
  spreadChance: 2
  effects:
  - !type:SiriusDiseaseContactSpreadEffect
    chance: 1
- type: siriusDisease
  id: SiriusTestEvolutionVirus
  name: sirius-disease-test-virus-name
  category: Virus
  tickTime: 1
  tickRateMultiplier: 2
  stages: [0, 31, 61]
  effects:
  - !type:SiriusDiseaseBloodMutationEffect
    reagent: MutatingBlood
    restoreReagent: Blood
  - !type:SiriusDiseaseSpecialEffect
    stat: Strength
    amount: 1
    stages: [1]
  - !type:SiriusDiseaseSpecialEffect
    stat: Endurance
    amount: 1
    stages: [1]
  - !type:SiriusDiseaseSpeciesMutationEffect
    species: SuperMutant
    probability: 1
    stages: [2]
  cures:
  - !type:SiriusLowBloodCure
    maxFraction: 0.05
- type: siriusDisease
  id: SiriusTestFurryVirus
  name: sirius-disease-test-virus-name
  category: Virus
  tickTime: 1
  tickRateMultiplier: 2
  stages: [0, 31, 61]
  spreadRadius: 3
  spreadChance: 1
  effects:
  - !type:SiriusDiseaseFurrySpeechEffect
    owoAccent: true
    speechVerb: SiriusFurryVerb
    speechSounds: SiriusFurrySounds
    stages: [0, 1, 2]
  - !type:SiriusDiseaseFurryMarkingEffect
    markings: [SiriusFurryEar, SiriusFurryTail]
    stages: [2]
  cures:
  - !type:SiriusReagentCure
    reagent: Theobromine
    minAmount: 10
- type: siriusDisease
  id: SiriusTestTransfusionVirus
  name: sirius-disease-test-virus-name
  category: Virus
  tickTime: 1
  spreadRadius: 0
  spreadChance: 0
  sources:
  - !type:SiriusTransfusionSource
    tags: [SiriusMutantBloodpack]
    reagent: MutatingBlood
    chance: 1
";

    private static readonly (string Id, SiriusDiseaseCategory Category, float Duration)[] ExpandedDiseases =
    {
        ("SiriusRadiationSickness", SiriusDiseaseCategory.Disease, -1f),
        ("SiriusBrainDisease", SiriusDiseaseCategory.OrganDisease, 3600f),
        ("SiriusDysentery", SiriusDiseaseCategory.Disease, 2700f),
        ("SiriusConcussion", SiriusDiseaseCategory.Disease, 2700f),
        ("SiriusWeepingUlcers", SiriusDiseaseCategory.Disease, 2700f),
        ("SiriusHeatFlashes", SiriusDiseaseCategory.Disease, 2700f),
        ("SiriusLungSlime", SiriusDiseaseCategory.OrganDisease, 2700f),
        ("SiriusTremors", SiriusDiseaseCategory.Disease, 2700f),
        ("SiriusRadWorms", SiriusDiseaseCategory.Disease, 2400f),
        ("SiriusPlague", SiriusDiseaseCategory.Disease, 2400f),
        ("SiriusSwampGases", SiriusDiseaseCategory.Disease, 0f),
        ("SiriusSwampItch", SiriusDiseaseCategory.Disease, 1800f),
        ("SiriusJointLock", SiriusDiseaseCategory.Disease, 1800f),
        ("SiriusNogoHlop", SiriusDiseaseCategory.Disease, 1800f),
        ("SiriusJellyFinger", SiriusDiseaseCategory.Disease, 900f),
        ("SiriusEarCongestion", SiriusDiseaseCategory.Disease, 900f),
        ("SiriusIglespin", SiriusDiseaseCategory.Disease, 900f),
        ("SiriusBoneWorms", SiriusDiseaseCategory.Disease, 900f),
        ("SiriusBloodWorms", SiriusDiseaseCategory.Disease, 900f),
        ("SiriusFever", SiriusDiseaseCategory.Disease, 900f),
        ("SiriusParasites", SiriusDiseaseCategory.Disease, 900f),
        ("SiriusGlowingPustules", SiriusDiseaseCategory.Disease, 900f),
        ("SiriusUpsies", SiriusDiseaseCategory.Disease, 900f),
    };

    [Test]
    public async Task DiseasePrototypesAndLocaleLoad()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var prototypes = server.ResolveDependency<IPrototypeManager>();
        var locale = server.ResolveDependency<ILocalizationManager>();

        await server.WaitAssertion(() =>
        {
            foreach (var id in new[] { "SiriusCommonCold", "SiriusInfluenza", "SiriusRabies", "SiriusChickenpox", "SiriusEvolutionVirus", "SiriusFurryVirus", "SiriusWoundInfection", "SiriusCirrhosis" })
                Assert.That(prototypes.HasIndex<SiriusDiseasePrototype>(id), Is.True, $"Disease {id} did not load");

            foreach (var id in new[]
                     {
                         "SiriusBloodSample", "SiriusVaccine", "SiriusVaccinator",
                         "SiriusVaccinationInfluenza", "SiriusVaccinationRabies",
                         "SiriusVaccinationChickenpox", "SiriusVaccinationEvolution"
                     })
                Assert.That(prototypes.HasIndex<EntityPrototype>(id), Is.True, $"Entity {id} did not load");

            // #Sirius Change: there is no prophylactic vaccination for the furry virus.
            Assert.That(prototypes.HasIndex<EntityPrototype>("SiriusVaccinationFurry"), Is.False);
            Assert.That(prototypes.HasIndex<AlertPrototype>(new ProtoId<AlertPrototype>("SiriusDisease")), Is.True);
            Assert.That(prototypes.HasIndex<AlertPrototype>(new ProtoId<AlertPrototype>("SiriusVaccination")), Is.True);

            // #Sirius Change: the flu is a lethal virus with water chances halved twice.
            var flu = prototypes.Index<SiriusDiseasePrototype>("SiriusInfluenza");
            var water = flu.Sources.OfType<SiriusWaterSource>().Single();
            var cough = flu.Effects.OfType<SiriusDiseaseCoughEffect>().Single();
            Assert.Multiple(() =>
            {
                Assert.That(flu.Category, Is.EqualTo(SiriusDiseaseCategory.Virus));
                Assert.That(flu.TickTime, Is.EqualTo(5f));
                Assert.That(flu.Stages, Is.EqualTo(new[] { 0f, 31f, 61f }));
                Assert.That(flu.VirusDeathTicks, Is.EqualTo(100f));
                Assert.That(flu.Cures.OfType<SiriusTimeCure>(), Is.Empty);
                Assert.That(water.BaseChance, Is.EqualTo(0.0025f).Within(0.000001f));
                Assert.That(water.DirtyChance, Is.EqualTo(0.0075f).Within(0.000001f));
                Assert.That(water.IgnoreShowers, Is.True);
                Assert.That(flu.Effects.OfType<SiriusDiseaseSpeedEffect>().Select(e => e.Multiplier),
                    Is.EquivalentTo(new[] { 0.95f, 0.9f }));
                Assert.That(cough.StunDuration, Is.EqualTo(2f));
                Assert.That(flu.Cures.OfType<SiriusHomeRemedyCure>().Single().Foods, Does.Contain("Soup"));
                Assert.That(flu.HomeRemedySuppressors, Is.Not.Empty);
                Assert.That(locale.HasString(flu.ExamineMild), Is.True);
                Assert.That(locale.HasString(flu.ExamineSevere), Is.True);
            });

            // #Sirius Add: rabies is a lethal virus with no airborne spread and two cures.
            var rabies = prototypes.Index<SiriusDiseasePrototype>("SiriusRabies");
            var bite = rabies.Sources.OfType<SiriusAnimalAttackSource>().Single();
            var speeds = rabies.Effects.OfType<SiriusDiseaseSpeedEffect>().ToList();
            var damage = rabies.Effects.OfType<SiriusDiseaseMeleeDamageEffect>().ToList();
            var spread = rabies.Effects.OfType<SiriusDiseaseMeleeSpreadEffect>().ToList();
            Assert.Multiple(() =>
            {
                Assert.That(rabies.Category, Is.EqualTo(SiriusDiseaseCategory.Virus));
                Assert.That(rabies.Stages, Is.EqualTo(new[] { 0f, 31f, 61f }));
                Assert.That(rabies.Cures.OfType<SiriusTimeCure>(), Is.Empty);
                Assert.That(rabies.SpreadChance, Is.Zero);
                Assert.That(rabies.SpreadRadius, Is.Zero);
                Assert.That(bite.Creatures, Does.Contain("N14MobDogFeral"));
                Assert.That(bite.Creatures, Does.Contain("N14MobDogFeralDespawning"));
                Assert.That(bite.Chance, Is.EqualTo(0.0025f).Within(0.000001f));
                Assert.That(bite.IgnoreCarrier, Is.True);
                Assert.That(speeds.Select(e => e.Multiplier), Is.EquivalentTo(new[] { 1.05f, 1.1f }));
                Assert.That(damage.Select(e => e.Multiplier), Is.EquivalentTo(new[] { 1.25f, 1.5f }));
                Assert.That(damage.All(e => e.RestrictWeapons && e.AllowBareHands), Is.True);
                Assert.That(damage.All(e => e.Weapons.Contains("N14MeleeHandsBrassKnuckle")), Is.True);
                Assert.That(spread.Select(e => e.Chance), Is.EquivalentTo(new[] { 0.0025f, 0.0075f }));
                Assert.That(rabies.Effects.OfType<SiriusDiseaseRageStrikeEffect>().Single().Stages, Is.EqualTo(new[] { 2 }));
                Assert.That(rabies.Cures.OfType<SiriusReagentCure>().Single().Reagent, Is.EqualTo("MisfitsAntibiotics"));
                Assert.That(rabies.Cures.OfType<SiriusWashedCure>().Single().MinCleanliness, Is.EqualTo(30f));
                Assert.That(locale.HasString(rabies.ExamineMild), Is.True);
                Assert.That(locale.HasString(rabies.ExamineSevere), Is.True);
            });

            // #Sirius Add: chickenpox is a ghoul-borne virus with airborne and contact spread.
            var chickenpox = prototypes.Index<SiriusDiseasePrototype>("SiriusChickenpox");
            var poxBite = chickenpox.Sources.OfType<SiriusAnimalAttackSource>().Single();
            var contact = chickenpox.Effects.OfType<SiriusDiseaseContactSpreadEffect>().Single();
            Assert.Multiple(() =>
            {
                Assert.That(chickenpox.Category, Is.EqualTo(SiriusDiseaseCategory.Virus));
                Assert.That(chickenpox.Stages, Is.EqualTo(new[] { 0f, 31f, 61f }));
                Assert.That(chickenpox.Cures.OfType<SiriusTimeCure>(), Is.Empty);
                Assert.That(chickenpox.SpreadRadius, Is.EqualTo(3f));
                Assert.That(chickenpox.SpreadChance, Is.EqualTo(0.00025f).Within(0.000001f));
                Assert.That(poxBite.Creatures, Does.Contain("N14MobGhoulFeral"));
                Assert.That(poxBite.Creatures, Does.Contain("N14MobGhoulMaypole"));
                Assert.That(poxBite.Chance, Is.EqualTo(0.0025f).Within(0.000001f));
                Assert.That(poxBite.IgnoreCarrier, Is.True);
                Assert.That(contact.Chance, Is.EqualTo(0.0025f).Within(0.000001f));
                Assert.That(chickenpox.Cures.OfType<SiriusOintmentCure>().Single(), Is.Not.Null);
                Assert.That(chickenpox.Cures.OfType<SiriusReagentCure>().Single().Reagent, Is.EqualTo("Diphenhydramine"));
                Assert.That(chickenpox.Cures.OfType<SiriusShowerCure>().Single().RequireNoSoap, Is.True);
                Assert.That(chickenpox.Cures.OfType<SiriusHomeRemedyCure>().Single().RequireAnyFood, Is.True);
                Assert.That(locale.HasString(chickenpox.ExamineMild), Is.True);
                Assert.That(locale.HasString(chickenpox.ExamineSevere), Is.True);
            });

            // #Sirius Add: the engineered evolution virus is transfusion-only and twice as fast.
            var evolution = prototypes.Index<SiriusDiseasePrototype>("SiriusEvolutionVirus");
            var transfusion = evolution.Sources.OfType<SiriusTransfusionSource>().Single();
            var bloodMutation = evolution.Effects.OfType<SiriusDiseaseBloodMutationEffect>().Single();
            var speciesMutation = evolution.Effects.OfType<SiriusDiseaseSpeciesMutationEffect>().Single();
            var specials = evolution.Effects.OfType<SiriusDiseaseSpecialEffect>().ToList();
            Assert.Multiple(() =>
            {
                Assert.That(evolution.Category, Is.EqualTo(SiriusDiseaseCategory.Virus));
                Assert.That(evolution.TickRateMultiplier, Is.EqualTo(2f));
                Assert.That(evolution.SpreadRadius, Is.Zero);
                Assert.That(evolution.SpreadChance, Is.Zero);
                Assert.That(transfusion.Tags, Does.Contain("SiriusMutantBloodpack"));
                Assert.That(transfusion.Reagent, Is.EqualTo("MutatingBlood"));
                Assert.That(transfusion.Chance, Is.EqualTo(0.25f));
                Assert.That(bloodMutation.Reagent, Is.EqualTo("MutatingBlood"));
                Assert.That(bloodMutation.RestoreReagent, Is.EqualTo("Blood"));
                Assert.That(specials.Select(e => e.Stat), Is.EquivalentTo(new[] { SpecialStat.Strength, SpecialStat.Endurance }));
                Assert.That(specials.Select(e => e.Amount), Is.All.EqualTo(1));
                Assert.That(speciesMutation.Species, Is.EqualTo("SuperMutant"));
                Assert.That(speciesMutation.Probability, Is.EqualTo(0.05f).Within(0.000001f));
                Assert.That(evolution.Cures.OfType<SiriusLowBloodCure>().Single().MaxFraction, Is.EqualTo(0.05f));
                Assert.That(prototypes.HasIndex<EntityPrototype>("SiriusMutantBloodpack"), Is.True);
                Assert.That(prototypes.HasIndex<ReagentPrototype>("MutatingBlood"), Is.True);
                Assert.That(locale.HasString(evolution.ExamineMild), Is.True);
                Assert.That(locale.HasString(evolution.ExamineSevere), Is.True);
            });

            // #Sirius Add: the furry virus spreads in three tiles and cures with theobromine.
            var furry = prototypes.Index<SiriusDiseasePrototype>("SiriusFurryVirus");
            var furrySpeech = furry.Effects.OfType<SiriusDiseaseFurrySpeechEffect>().Single();
            var furryMarkings = furry.Effects.OfType<SiriusDiseaseFurryMarkingEffect>().Single();
            Assert.Multiple(() =>
            {
                Assert.That(furry.Category, Is.EqualTo(SiriusDiseaseCategory.Virus));
                Assert.That(furry.Sources, Is.Empty);
                Assert.That(furry.SpreadRadius, Is.EqualTo(3f));
                Assert.That(furry.SpreadChance, Is.EqualTo(0.0125f).Within(0.000001f));
                Assert.That(furrySpeech.OwOAccent, Is.True);
                Assert.That(furrySpeech.SpeechVerb, Is.EqualTo("SiriusFurryVerb"));
                Assert.That(furrySpeech.SpeechSounds, Is.EqualTo("SiriusFurrySounds"));
                Assert.That(furrySpeech.Phrases, Is.Not.Empty);
                Assert.That(furrySpeech.Phrases.All(key => locale.HasString(key)), Is.True);
                Assert.That(furryMarkings.Markings, Is.EquivalentTo(new[] { "SiriusFurryEar", "SiriusFurryTail" }));
                Assert.That(furryMarkings.Stages, Is.EqualTo(new[] { 2 }));
                Assert.That(furry.Cures.OfType<SiriusReagentCure>().Single().Reagent, Is.EqualTo("Theobromine"));
                Assert.That(furry.Cures.OfType<SiriusReagentCure>().Single().MinAmount, Is.EqualTo(3f));
                Assert.That(prototypes.HasIndex<SpeechVerbPrototype>("SiriusFurryVerb"), Is.True);
                Assert.That(prototypes.HasIndex<SpeechSoundsPrototype>("SiriusFurrySounds"), Is.True);
                Assert.That(prototypes.HasIndex<MarkingPrototype>("SiriusFurryEar"), Is.True);
                Assert.That(prototypes.HasIndex<MarkingPrototype>("SiriusFurryTail"), Is.True);
                Assert.That(locale.HasString(furry.ExamineMild), Is.True);
                Assert.That(locale.HasString(furry.ExamineSevere), Is.True);
            });

            foreach (var key in new[]
                     {
                         "sirius-disease-cold-name", "sirius-disease-flu-name",
                         "sirius-disease-rabies-name", "sirius-disease-rabies-desc",
                         "sirius-disease-rabies-symptom",
                         "sirius-disease-rabies-examine-mild", "sirius-disease-rabies-examine-severe",
                          "sirius-disease-evolution-name", "sirius-disease-evolution-desc",
                          "sirius-disease-evolution-symptom", "sirius-disease-evolution-examine-mild",
                          "sirius-disease-evolution-examine-severe",
                          "sirius-disease-furry-name", "sirius-disease-furry-desc",
                          "sirius-disease-furry-fangs", "sirius-disease-furry-verb-name",
                          "sirius-disease-furry-phrase-1", "admin-smite-sirius-furry-virus-description",
                          "sirius-reagent-mutating-blood-name", "ent-SiriusMutantBloodpack",
                         "sirius-disease-flu-examine-mild", "sirius-disease-flu-examine-severe",
                         "sirius-virus-stage-incubation", "sirius-virus-stage-mild",
                         "sirius-virus-stage-severe", "sirius-virus-analyzer-line",
                          "sirius-disease-analyzer-line", "sirius-disease-analyzer-no-cure",
                          "sirius-disease-category-disease", "sirius-disease-category-virus",
                          "sirius-disease-category-infection", "sirius-disease-category-organ",
                          "sirius-disease-stage-generic", "sirius-disease-progress-virus",
                          "sirius-disease-progress-time", "sirius-cure-time", "sirius-cure-reagent",
                          "sirius-cure-home", "sirius-cure-low-blood", "sirius-cure-no-radiation",
                          "sirius-cure-washed", "sirius-cure-ointment", "sirius-cure-shower",
                          "sirius-cure-unknown",
                         "sirius-disease-infection-name", "sirius-disease-cirrhosis-name",
                         "sirius-disease-contracted", "sirius-disease-cured",
                          "alerts-sirius-disease-name", "alerts-sirius-vaccination-name",
                          "sirius-disease-blood-sample-name", "sirius-disease-vaccine-name",
                          "sirius-disease-vaccinator-name", "sirius-disease-sample-collected",
                          "sirius-disease-analysis-finished", "sirius-disease-vaccinator-finished",
                          "sirius-disease-vaccine-injected",
                          "sirius-disease-vaccination-influenza-name",
                          "sirius-disease-vaccination-rabies-name",
                          "sirius-disease-vaccination-chickenpox-name",
                          "sirius-disease-vaccination-evolution-name",
                          "sirius-disease-vaccination-injected",
                          "sirius-disease-vaccination-started",
                          "sirius-disease-vaccination-ready",
                          "sirius-disease-vaccination-lost",
                         "sirius-wound-itch", "sirius-wound-examine", "sirius-wound-immune",
                         "sirius-wound-cured", "sirius-wound-analyzer-line",
                         "sirius-wound-active-status", "sirius-wound-immune-status",
                         "sirius-wound-treatment-none", "sirius-wound-treatment-partial",
                         "sirius-wound-treatment-full", "sirius-organ-itch",
                         "sirius-organ-immune", "sirius-organ-cured",
                         "sirius-organ-analyzer-line"
                     })
                Assert.That(locale.HasString(key), Is.True, $"Localization key {key} is missing");
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task CuredDiseaseGrantsImmunity()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var system = server.ResolveDependency<IEntitySystemManager>().GetEntitySystem<SiriusDiseaseSystem>();

        var cold = new ProtoId<SiriusDiseasePrototype>("SiriusCommonCold");
        EntityUid uid = default;

        await server.WaitAssertion(() =>
        {
            uid = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            Assert.That(entities.HasComponent<SiriusDiseaseCarrierComponent>(uid), Is.True);
            Assert.That(system.AddDisease(uid, cold), Is.True);
        });

        await server.WaitAssertion(() =>
        {
            var carrier = entities.GetComponent<SiriusDiseaseCarrierComponent>(uid);
            Assert.Multiple(() =>
            {
                Assert.That(carrier.Diseases.ContainsKey(cold), Is.True);
                Assert.That(system.TryInfect(uid, cold, 1f), Is.False);
            });

            system.CureDisease(uid, carrier, cold);
            Assert.Multiple(() =>
            {
                Assert.That(carrier.Diseases.ContainsKey(cold), Is.False);
                Assert.That(carrier.Immunities.Contains(cold), Is.True);
                Assert.That(system.TryInfect(uid, cold, 1f), Is.False);
            });
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task VirusSpreadsToNearbyMob()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var system = server.ResolveDependency<IEntitySystemManager>().GetEntitySystem<SiriusDiseaseSystem>();

        var virus = new ProtoId<SiriusDiseasePrototype>("SiriusTestVirus");
        EntityUid source = default;
        EntityUid target = default;

        await server.WaitAssertion(() =>
        {
            source = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            target = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            system.AddDisease(source, virus);
        });

        // #Sirius Fix: the global 2x slowdown plus the 4x virus divisor makes a one-second
        // virus tick take about eight seconds. Repeated half-chance ticks need a longer window.
        await pair.RunSeconds(24f);

        await server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                Assert.That(entities.GetComponent<SiriusDiseaseCarrierComponent>(source).Diseases.ContainsKey(virus), Is.True);
                Assert.That(entities.GetComponent<SiriusDiseaseCarrierComponent>(target).Diseases.ContainsKey(virus), Is.True);
            });
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task WoundInfectionIsTrackedPerLimbAndVisibleToAnalyzer()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var body = server.ResolveDependency<IEntitySystemManager>().GetEntitySystem<SharedBodySystem>();
        var wounds = server.ResolveDependency<IEntitySystemManager>().GetEntitySystem<SiriusWoundInfectionSystem>();

        EntityUid uid = default;
        EntityUid part = default;
        var slot = string.Empty;
        var otherSlot = string.Empty;

        await server.WaitAssertion(() =>
        {
            uid = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            var limbs = body.GetBodyChildren(uid).ToArray();
            part = limbs.First(limb => limb.Component.PartType == BodyPartType.Arm).Id;
            var otherPart = limbs.First(limb => limb.Component.PartType == BodyPartType.Leg);
            otherSlot = SiriusWoundInfectionSystem.GetPartSlot(otherPart.Id, otherPart.Component);
            slot = SiriusWoundInfectionSystem.GetPartSlot(part, entities.GetComponent<BodyPartComponent>(part));

            Assert.That(wounds.InfectPart(uid, part), Is.True);
            var carrier = entities.GetComponent<SiriusDiseaseCarrierComponent>(uid);
            Assert.Multiple(() =>
            {
                Assert.That(carrier.WoundInfections.ContainsKey(slot), Is.True);
                Assert.That(carrier.WoundInfections.ContainsKey(otherSlot), Is.False);
                Assert.That(carrier.WoundInfections[slot].Stage, Is.EqualTo(1));
            });
        });

        await pair.RunSeconds(12f);

        await server.WaitAssertion(() =>
        {
            var carrier = entities.GetComponent<SiriusDiseaseCarrierComponent>(uid);
            Assert.That(carrier.WoundInfections[slot].Ticks, Is.GreaterThan(0f));
            Assert.That(wounds.GetAnalyzerLines(uid, null).Count, Is.EqualTo(1));
            Assert.That(wounds.GetAnalyzerLines(uid, part).Count, Is.EqualTo(1));
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task ImmunityRollsBackWoundInfection()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var body = server.ResolveDependency<IEntitySystemManager>().GetEntitySystem<SharedBodySystem>();
        var wounds = server.ResolveDependency<IEntitySystemManager>().GetEntitySystem<SiriusWoundInfectionSystem>();

        EntityUid uid = default;
        var slot = string.Empty;

        await server.WaitAssertion(() =>
        {
            uid = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            var part = body.GetBodyChildren(uid).First(limb => limb.Component.PartType == BodyPartType.Leg).Id;
            slot = SiriusWoundInfectionSystem.GetPartSlot(part, entities.GetComponent<BodyPartComponent>(part));

            Assert.That(wounds.InfectPart(uid, part), Is.True);
            var carrier = entities.GetComponent<SiriusDiseaseCarrierComponent>(uid);
            var infection = carrier.WoundInfections[slot];
            infection.Ticks = 5f;
            infection.Immune = true;
            carrier.WoundInfections[slot] = infection;
        });

        await pair.RunSeconds(12f);

        await server.WaitAssertion(() =>
        {
            var infection = entities.GetComponent<SiriusDiseaseCarrierComponent>(uid).WoundInfections[slot];
            Assert.That(infection.Ticks, Is.LessThan(5f));
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task RestSurfaceSetsImmunityMultiplier()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var buckle = entities.System<SharedBuckleSystem>();
        var wounds = server.ResolveDependency<IEntitySystemManager>().GetEntitySystem<SiriusWoundInfectionSystem>();

        EntityUid human = default;
        await server.WaitAssertion(() =>
        {
            human = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            Assert.That(wounds.GetRestImmunityMultiplier(human), Is.EqualTo(1f));
        });

        var cases = new (string Prototype, float Expected)[]
        {
            ("N14Bed", SiriusWoundInfectionSystem.BedRestMultiplier),
            ("Mattress", SiriusWoundInfectionSystem.MattressRestMultiplier),
            ("RollerBed", SiriusWoundInfectionSystem.DaybedRestMultiplier),
        };

        foreach (var (prototype, expected) in cases)
        {
            await server.WaitAssertion(() =>
            {
                var surface = entities.SpawnEntity(prototype, testMap.MapCoords);
                Assert.That(buckle.TryBuckle(human, human, surface), Is.True, $"could not buckle to {prototype}");
                Assert.That(wounds.GetRestImmunityMultiplier(human), Is.EqualTo(expected), prototype);
                // #Sirius Fix: bypass the buckle delay — this test checks the surface helper, not unbuckling rules.
                buckle.Unbuckle(human, human);
                entities.DeleteEntity(surface);
            });
        }

        await pair.CleanReturnAsync();
    }

    // #Sirius Add: only characters (including admin-spawned ones) may become carriers; AI mobs,
    // animals, robots and animal-carrier sources must stay healthy while still infecting others.
    [Test]
    public async Task DiseaseEligibilityIsLimitedToCharacters()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var diseases = server.ResolveDependency<IEntitySystemManager>().GetEntitySystem<SiriusDiseaseSystem>();

        await server.WaitAssertion(() =>
        {
            var human = entities.SpawnEntity("MobHuman", testMap.MapCoords);

            // #Sirius Add: MobHuman is an admin-spawned character with no AI — the intended patient.
            Assert.Multiple(() =>
            {
                Assert.That(SiriusDiseaseCharacter.IsEligible(human, entities), Is.True);
                Assert.That(entities.HasComponent<SiriusDiseaseCarrierComponent>(human), Is.True);
                Assert.That(entities.HasComponent<SiriusDiseaseEffectsComponent>(human), Is.True);
            });

            var ineligible = new[]
            {
                entities.SpawnEntity("N14MobDogFeral", testMap.MapCoords),
                entities.SpawnEntity("N14MobGhoulFeral", testMap.MapCoords),
                entities.SpawnEntity("N14MobRaiderPsycho", testMap.MapCoords),
                entities.SpawnEntity("N14MobRobotSecuritronHostile", testMap.MapCoords),
            };

            foreach (var uid in ineligible)
            {
                Assert.Multiple(() =>
                {
                    Assert.That(SiriusDiseaseCharacter.IsEligible(uid, entities), Is.False);
                    Assert.That(entities.HasComponent<SiriusDiseaseCarrierComponent>(uid), Is.False);
                    Assert.That(entities.HasComponent<SiriusDiseaseEffectsComponent>(uid), Is.False);
                    Assert.That(diseases.AddDisease(uid, "SiriusTestVirus"), Is.False);
                    Assert.That(diseases.TryInfect(uid, "SiriusTestVirus", 1f), Is.False);
                    Assert.That(entities.HasComponent<SiriusDiseaseCarrierComponent>(uid), Is.False);
                });
            }

            // #Sirius Add: an animal-carrier marker never becomes a patient either.
            var source = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            var marker = entities.AddComponent<SiriusDiseaseAnimalCarrierComponent>(source);
            marker.Diseases.Add("SiriusTestVirus");

            Assert.Multiple(() =>
            {
                Assert.That(SiriusDiseaseCharacter.IsEligible(source, entities), Is.False);
                Assert.That(diseases.AddDisease(source, "SiriusTestVirus"), Is.False);
                Assert.That(diseases.TryInfect(source, "SiriusTestVirus", 1f), Is.False);
            });
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task AdminHealClearsAllWoundInfections()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var body = server.ResolveDependency<IEntitySystemManager>().GetEntitySystem<SharedBodySystem>();
        var wounds = server.ResolveDependency<IEntitySystemManager>().GetEntitySystem<SiriusWoundInfectionSystem>();

        EntityUid uid = default;

        await server.WaitAssertion(() =>
        {
            uid = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            var limbs = body.GetBodyChildren(uid)
                .Where(limb => limb.Component.PartType is BodyPartType.Arm or BodyPartType.Leg)
                .ToArray();
            foreach (var limb in limbs)
                Assert.That(wounds.InfectPart(uid, limb.Id), Is.True);
            Assert.That(entities.GetComponent<SiriusDiseaseCarrierComponent>(uid).WoundInfections.Count, Is.EqualTo(limbs.Length));

            wounds.ClearAll(uid, entities.GetComponent<SiriusDiseaseCarrierComponent>(uid));
            Assert.That(entities.GetComponent<SiriusDiseaseCarrierComponent>(uid).WoundInfections.Count, Is.Zero);
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task AmputatedInfectedLimbDisappears()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var body = server.ResolveDependency<IEntitySystemManager>().GetEntitySystem<SharedBodySystem>();
        var wounds = server.ResolveDependency<IEntitySystemManager>().GetEntitySystem<SiriusWoundInfectionSystem>();

        EntityUid uid = default;
        EntityUid arm = default;
        var slot = string.Empty;

        await server.WaitAssertion(() =>
        {
            uid = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            arm = body.GetBodyChildren(uid).First(limb => limb.Component.PartType == BodyPartType.Arm).Id;
            slot = SiriusWoundInfectionSystem.GetPartSlot(arm, entities.GetComponent<BodyPartComponent>(arm));

            Assert.That(wounds.InfectPart(uid, arm), Is.True);
            var attempt = new AmputateAttemptEvent(arm);
            entities.EventBus.RaiseLocalEvent(arm, ref attempt);
        });

        await server.WaitRunTicks(3);

        await server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                Assert.That(entities.Deleted(arm), Is.True);
                Assert.That(entities.GetComponent<SiriusDiseaseCarrierComponent>(uid).WoundInfections.ContainsKey(slot), Is.False);
            });
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task VaccinationGrantsImmunityToFlu()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var system = server.ResolveDependency<IEntitySystemManager>().GetEntitySystem<SiriusDiseaseSystem>();

        var flu = new ProtoId<SiriusDiseasePrototype>("SiriusInfluenza");
        EntityUid uid = default;

        await server.WaitAssertion(() =>
        {
            uid = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            system.AddDisease(uid, flu);
            system.Vaccinate(uid, flu);
        });

        await server.WaitAssertion(() =>
        {
            var carrier = entities.GetComponent<SiriusDiseaseCarrierComponent>(uid);
            Assert.Multiple(() =>
            {
                Assert.That(carrier.Diseases.ContainsKey(flu), Is.False);
                Assert.That(carrier.Immunities.Contains(flu), Is.True);
            });
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task VirusProgressesThroughStagesAndKillsAtOneHundredTicks()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var systems = server.ResolveDependency<IEntitySystemManager>();
        var diseases = systems.GetEntitySystem<SiriusDiseaseSystem>();
        var mobState = systems.GetEntitySystem<MobStateSystem>();
        var thirst = systems.GetEntitySystem<ThirstSystem>();

        var flu = new ProtoId<SiriusDiseasePrototype>("SiriusInfluenza");
        EntityUid uid = default;

        await server.WaitAssertion(() =>
        {
            uid = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            // #Sirius Add: low thirst prevents hydration from halving progression.
            thirst.SetThirst(uid, entities.EnsureComponent<ThirstComponent>(uid), 300f);
            Assert.That(diseases.AddDisease(uid, flu), Is.True);

            var carrier = entities.GetComponent<SiriusDiseaseCarrierComponent>(uid);
            var instance = carrier.Diseases[flu];
            instance.Elapsed = 30.99f;
            instance.Stage = 0;
            carrier.Diseases[flu] = instance;
        });

        await pair.RunSeconds(2f);

        await server.WaitAssertion(() =>
        {
            var instance = entities.GetComponent<SiriusDiseaseCarrierComponent>(uid).Diseases[flu];
            Assert.Multiple(() =>
            {
                Assert.That(instance.Stage, Is.EqualTo(1));
                Assert.That(instance.Elapsed, Is.GreaterThanOrEqualTo(31f));
            });
        });

        await server.WaitAssertion(() =>
        {
            var carrier = entities.GetComponent<SiriusDiseaseCarrierComponent>(uid);
            var instance = carrier.Diseases[flu];
            instance.Elapsed = 60.99f;
            carrier.Diseases[flu] = instance;
        });

        await pair.RunSeconds(2f);

        await server.WaitAssertion(() =>
        {
            var instance = entities.GetComponent<SiriusDiseaseCarrierComponent>(uid).Diseases[flu];
            Assert.Multiple(() =>
            {
                Assert.That(instance.Stage, Is.EqualTo(2));
                Assert.That(instance.Elapsed, Is.GreaterThanOrEqualTo(61f));
            });
        });

        await server.WaitAssertion(() =>
        {
            var carrier = entities.GetComponent<SiriusDiseaseCarrierComponent>(uid);
            var instance = carrier.Diseases[flu];
            instance.Elapsed = 99.99f;
            carrier.Diseases[flu] = instance;
        });

        await pair.RunSeconds(2f);

        await server.WaitAssertion(() =>
        {
            Assert.That(mobState.IsDead(uid), Is.True);
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task HomeRemedyCuresInfluenzaImmediately()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var systems = server.ResolveDependency<IEntitySystemManager>();
        var diseases = systems.GetEntitySystem<SiriusDiseaseSystem>();
        var thirst = systems.GetEntitySystem<ThirstSystem>();

        var flu = new ProtoId<SiriusDiseasePrototype>("SiriusInfluenza");
        EntityUid uid = default;

        await server.WaitAssertion(() =>
        {
            uid = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            Assert.That(diseases.AddDisease(uid, flu), Is.True);

            entities.EnsureComponent<SleepingComponent>(uid);
            thirst.SetThirst(uid, entities.EnsureComponent<ThirstComponent>(uid), 500f);
            var carrier = entities.GetComponent<SiriusDiseaseCarrierComponent>(uid);
            carrier.RecentlyEatenFoods.Add("Soup");
            carrier.FoodMemorySeconds = SiriusDiseaseTransmissionSystem.FoodMemoryDuration;
        });

        await pair.RunSeconds(1f);

        await server.WaitAssertion(() =>
        {
            var carrier = entities.GetComponent<SiriusDiseaseCarrierComponent>(uid);
            Assert.Multiple(() =>
            {
                Assert.That(carrier.Diseases.ContainsKey(flu), Is.False);
                // #Sirius Change: home remedies cure viruses but do not immunize.
                Assert.That(carrier.Immunities.Contains(flu), Is.False);
            });
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task FullDiseaseAnalysisVisibleToAnalyzerWithLimbSelected()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var systems = server.ResolveDependency<IEntitySystemManager>();
        var diseases = systems.GetEntitySystem<SiriusDiseaseSystem>();
        var body = systems.GetEntitySystem<SharedBodySystem>();
        var prototypes = server.ResolveDependency<IPrototypeManager>();
        var locale = server.ResolveDependency<ILocalizationManager>();

        var flu = new ProtoId<SiriusDiseasePrototype>("SiriusInfluenza");
        EntityUid uid = default;
        EntityUid limb = default;
        var name = string.Empty;

        await server.WaitAssertion(() =>
        {
            uid = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            limb = body.GetBodyChildren(uid).First().Id;

            var disease = prototypes.Index<SiriusDiseasePrototype>(flu);
            name = locale.GetString(disease.Name);

            diseases.AddDisease(uid, flu);
            var carrier = entities.GetComponent<SiriusDiseaseCarrierComponent>(uid);
            var instance = carrier.Diseases[flu];
            instance.Stage = 1;
            carrier.Diseases[flu] = instance;
        });

        await server.WaitAssertion(() =>
        {
            var wholeBody = diseases.GetAnalyzerLines(uid, null);
            var disease = prototypes.Index<SiriusDiseasePrototype>(flu);
            Assert.That(wholeBody.Count, Is.EqualTo(1));
            Assert.That(wholeBody[0], Does.Contain(name));
            Assert.That(wholeBody[0], Does.Contain(locale.GetString("sirius-virus-stage-mild")));
            Assert.That(wholeBody[0], Does.Contain(locale.GetString("sirius-disease-category-virus")));
            Assert.That(wholeBody[0], Does.Contain(locale.GetString(disease.Description)));
            Assert.That(wholeBody[0], Does.Contain(locale.GetString("sirius-cure-home")));
            // #Sirius Fix: analyzer lines are markup parsed by the client, not plain text.
            Assert.That(FormattedMessage.ValidMarkup(wholeBody[0]), Is.True);

            // #Sirius Change: full disease analysis is whole-body and survives limb selection.
            Assert.That(diseases.GetAnalyzerLines(uid, limb).Count, Is.EqualTo(1));
        });

        await server.WaitAssertion(() =>
        {
            var carrier = entities.GetComponent<SiriusDiseaseCarrierComponent>(uid);
            var instance = carrier.Diseases[flu];
            instance.Stage = 2;
            carrier.Diseases[flu] = instance;
        });

        await server.WaitAssertion(() =>
        {
            var line = diseases.GetAnalyzerLines(uid, null).Single();
            Assert.That(line, Does.Contain(locale.GetString("sirius-virus-stage-severe")));
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task NonVirusDiseaseHasFullAnalyzerReport()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var diseases = server.ResolveDependency<IEntitySystemManager>().GetEntitySystem<SiriusDiseaseSystem>();
        var prototypes = server.ResolveDependency<IPrototypeManager>();
        var locale = server.ResolveDependency<ILocalizationManager>();

        var cirrhosis = new ProtoId<SiriusDiseasePrototype>("SiriusCirrhosis");
        EntityUid uid = default;

        await server.WaitAssertion(() =>
        {
            uid = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            Assert.That(diseases.AddDisease(uid, cirrhosis), Is.True);
        });

        await server.WaitAssertion(() =>
        {
            var disease = prototypes.Index<SiriusDiseasePrototype>(cirrhosis);
            var line = diseases.GetAnalyzerLines(uid, null).Single();
            Assert.Multiple(() =>
            {
                Assert.That(line, Does.Contain(locale.GetString(disease.Name)));
                Assert.That(line, Does.Contain(locale.GetString(disease.Description)));
                Assert.That(line, Does.Contain(locale.GetString("sirius-disease-category-organ")));
                Assert.That(line, Does.Contain(locale.GetString("sirius-cure-reagent",
                    ("reagent", "HealingMixture"), ("amount", 10f))));
                // #Sirius Fix: the client parses these lines as markup.
                Assert.That(FormattedMessage.ValidMarkup(line), Is.True);
            });
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task ExamineShowsOnlyMildSymptomsWithoutDiseaseNames()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var diseases = server.ResolveDependency<IEntitySystemManager>().GetEntitySystem<SiriusDiseaseSystem>();
        var prototypes = server.ResolveDependency<IPrototypeManager>();
        var locale = server.ResolveDependency<ILocalizationManager>();

        var flu = new ProtoId<SiriusDiseasePrototype>("SiriusInfluenza");
        EntityUid uid = default;
        var mild = string.Empty;
        var severe = string.Empty;
        var name = string.Empty;

        await server.WaitAssertion(() =>
        {
            uid = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            var disease = prototypes.Index<SiriusDiseasePrototype>(flu);
            mild = locale.GetString(disease.ExamineMild);
            severe = locale.GetString(disease.ExamineSevere);
            name = locale.GetString(disease.Name);

            diseases.AddDisease(uid, flu);
            var carrier = entities.GetComponent<SiriusDiseaseCarrierComponent>(uid);
            var instance = carrier.Diseases[flu];
            instance.Stage = 1;
            carrier.Diseases[flu] = instance;
        });

        await server.WaitAssertion(() =>
        {
            var ev = new ExaminedEvent(new FormattedMessage(), uid, uid, true, false);
            entities.EventBus.RaiseLocalEvent(uid, ev);
            var text = ev.GetTotalMessage().ToMarkup();
            // #Sirius Change: only the mild symptom is visible; the name stays analyzer-only.
            Assert.That(text, Does.Contain(mild));
            Assert.That(text, Does.Not.Contain(name));
        });

        await server.WaitAssertion(() =>
        {
            var carrier = entities.GetComponent<SiriusDiseaseCarrierComponent>(uid);
            var instance = carrier.Diseases[flu];
            instance.Stage = 2;
            carrier.Diseases[flu] = instance;
        });

        await server.WaitAssertion(() =>
        {
            var ev = new ExaminedEvent(new FormattedMessage(), uid, uid, true, false);
            entities.EventBus.RaiseLocalEvent(uid, ev);
            var text = ev.GetTotalMessage().ToMarkup();
            // #Sirius Change: severe symptoms and names are no longer shown on examine.
            Assert.That(text, Does.Not.Contain(severe));
            Assert.That(text, Does.Not.Contain(mild));
            Assert.That(text, Does.Not.Contain(name));
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task ActiveShowerIsExcludedFromVirusSources()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var diseases = server.ResolveDependency<IEntitySystemManager>().GetEntitySystem<SiriusDiseaseSystem>();

        EntityUid uid = default;
        EntityUid shower = default;

        await server.WaitAssertion(() =>
        {
            uid = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            shower = entities.SpawnEntity("Shower", testMap.MapCoords);
            var component = entities.GetComponent<ShowerComponent>(shower);
            component.ToggleShower = false;

            Assert.That(diseases.IsInActiveShower(uid), Is.False);
            component.ToggleShower = true;
            Assert.That(diseases.IsInActiveShower(uid), Is.True);
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task WildDogBiteInfectsEvenWithoutCarrierMarker()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();

        var virus = new ProtoId<SiriusDiseasePrototype>("SiriusTestDogBiteVirus");
        EntityUid target = default;
        EntityUid dog = default;

        await server.WaitAssertion(() =>
        {
            target = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            dog = entities.SpawnEntity("N14MobDogFeral", testMap.MapCoords);

            // #Sirius Change: this disease ignores the 3.75% carrier roll entirely.
            if (entities.HasComponent<SiriusDiseaseAnimalCarrierComponent>(dog))
                entities.RemoveComponent<SiriusDiseaseAnimalCarrierComponent>(dog);

            var delta = new DamageSpecifier();
            delta.DamageDict["Brute"] = FixedPoint2.New(1);
            var ev = new DamageChangedEvent(entities.GetComponent<DamageableComponent>(target), delta, false, dog, false);
            entities.EventBus.RaiseLocalEvent(target, ev);
        });

        await server.WaitAssertion(() =>
        {
            Assert.That(entities.GetComponent<SiriusDiseaseCarrierComponent>(target).Diseases.ContainsKey(virus), Is.True);
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task BareHandedMeleeSpreadsVirusButWeaponsDoNot()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var diseases = server.ResolveDependency<IEntitySystemManager>().GetEntitySystem<SiriusDiseaseSystem>();

        var virus = new ProtoId<SiriusDiseasePrototype>("SiriusTestMeleeVirus");
        EntityUid attacker = default;
        EntityUid bareTarget = default;
        EntityUid armedTarget = default;
        EntityUid knuckles = default;

        await server.WaitAssertion(() =>
        {
            attacker = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            bareTarget = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            armedTarget = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            knuckles = entities.SpawnEntity("N14MeleeHandsBrassKnuckle", testMap.MapCoords);

            diseases.AddDisease(attacker, virus);
            var carrier = entities.GetComponent<SiriusDiseaseCarrierComponent>(attacker);
            var instance = carrier.Diseases[virus];
            instance.Elapsed = 31f;
            instance.Stage = 1;
            carrier.Diseases[virus] = instance;

            var hit = new MeleeHitEvent(new List<EntityUid> { bareTarget }, attacker, attacker,
                new DamageSpecifier(), null);
            entities.EventBus.RaiseLocalEvent(attacker, hit);

            var armed = new MeleeHitEvent(new List<EntityUid> { armedTarget }, attacker, knuckles,
                new DamageSpecifier(), null);
            entities.EventBus.RaiseLocalEvent(knuckles, armed);
        });

        await server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                Assert.That(entities.GetComponent<SiriusDiseaseCarrierComponent>(bareTarget).Diseases.ContainsKey(virus), Is.True);
                Assert.That(entities.GetComponent<SiriusDiseaseCarrierComponent>(armedTarget).Diseases.ContainsKey(virus), Is.False);
            });
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task RabiesDamageBonusDependsOnStageAndWeapon()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var diseases = server.ResolveDependency<IEntitySystemManager>().GetEntitySystem<SiriusDiseaseSystem>();

        var rabies = new ProtoId<SiriusDiseasePrototype>("SiriusRabies");
        EntityUid uid = default;
        EntityUid knuckles = default;
        EntityUid knife = default;
        FixedPoint2 bareMild = default;
        FixedPoint2 knuckleMild = default;
        FixedPoint2 knifeMild = default;
        FixedPoint2 bareSevere = default;

        await server.WaitAssertion(() =>
        {
            uid = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            knuckles = entities.SpawnEntity("N14MeleeHandsBrassKnuckle", testMap.MapCoords);
            knife = entities.SpawnEntity("N14BrassKnife", testMap.MapCoords);

            diseases.AddDisease(uid, rabies);
            var carrier = entities.GetComponent<SiriusDiseaseCarrierComponent>(uid);
            var instance = carrier.Diseases[rabies];
            instance.Elapsed = 31f;
            instance.Stage = 1;
            carrier.Diseases[rabies] = instance;

            bareMild = RaiseMeleeDamage(entities, uid, uid);
            knuckleMild = RaiseMeleeDamage(entities, uid, knuckles);
            knifeMild = RaiseMeleeDamage(entities, uid, knife);

            instance = carrier.Diseases[rabies];
            instance.Elapsed = 61f;
            instance.Stage = 2;
            carrier.Diseases[rabies] = instance;
            bareSevere = RaiseMeleeDamage(entities, uid, uid);
        });

        // #Sirius Fix: mild-stage debuffs are halved, so the 1.25x rabies bonus is 1.125x here.
        Assert.Multiple(() =>
        {
            Assert.That(bareMild.Float(), Is.EqualTo(11.25f).Within(0.001f));
            Assert.That(knuckleMild.Float(), Is.EqualTo(11.25f).Within(0.001f));
            Assert.That(knifeMild.Float(), Is.EqualTo(10f).Within(0.001f));
            Assert.That(bareSevere.Float(), Is.EqualTo(15f).Within(0.001f));
        });

        await pair.CleanReturnAsync();
    }

    private static FixedPoint2 RaiseMeleeDamage(IEntityManager entities, EntityUid user, EntityUid weapon)
    {
        var damage = new DamageSpecifier();
        damage.DamageDict["Blunt"] = FixedPoint2.New(10);
        var ev = new GetMeleeDamageEvent(weapon, damage, new List<DamageModifierSet>(), user);
        entities.EventBus.RaiseLocalEvent(user, ref ev);

        return ev.Damage.DamageDict["Blunt"];
    }

    [Test]
    public async Task SevereRabiesStrikesRandomNearbyTarget()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var systems = server.ResolveDependency<IEntitySystemManager>();
        var diseases = systems.GetEntitySystem<SiriusDiseaseSystem>();

        var virus = new ProtoId<SiriusDiseasePrototype>("SiriusTestRageVirus");
        EntityUid attacker = default;
        EntityUid victim = default;
        FixedPoint2 before = default;

        await server.WaitAssertion(() =>
        {
            attacker = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            victim = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            before = entities.GetComponent<DamageableComponent>(victim).Damage.GetTotal();

            diseases.AddDisease(attacker, virus);
            var carrier = entities.GetComponent<SiriusDiseaseCarrierComponent>(attacker);
            var instance = carrier.Diseases[virus];
            instance.Elapsed = 61f;
            instance.Stage = 2;
            carrier.Diseases[virus] = instance;
        });

        // #Sirius Fix: a rage strike needs a real virus tick — about eight seconds after the
        // global 2x slowdown and the 4x virus divisor. Five seconds never reached it.
        await pair.RunSeconds(9f);

        await server.WaitAssertion(() =>
        {
            Assert.That(entities.GetComponent<DamageableComponent>(victim).Damage.GetTotal(), Is.GreaterThan(before));
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task AntibioticsCureRabiesImmediately()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var systems = server.ResolveDependency<IEntitySystemManager>();
        var diseases = systems.GetEntitySystem<SiriusDiseaseSystem>();
        var solutions = systems.GetEntitySystem<SharedSolutionContainerSystem>();

        var rabies = new ProtoId<SiriusDiseasePrototype>("SiriusRabies");
        EntityUid uid = default;

        await server.WaitAssertion(() =>
        {
            uid = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            Assert.That(diseases.AddDisease(uid, rabies), Is.True);

            var blood = entities.GetComponent<BloodstreamComponent>(uid);
            var manager = entities.EnsureComponent<SolutionContainerManagerComponent>(uid);
            Assert.That(solutions.EnsureSolutionEntity((uid, manager), blood.ChemicalSolutionName,
                out var chemical, blood.ChemicalMaxVolume), Is.True);
            Assert.That(solutions.TryAddReagent(chemical!.Value, "MisfitsAntibiotics", FixedPoint2.New(5)), Is.True);
        });

        await pair.RunSeconds(1f);

        await server.WaitAssertion(() =>
        {
            var carrier = entities.GetComponent<SiriusDiseaseCarrierComponent>(uid);
            Assert.Multiple(() =>
            {
                Assert.That(carrier.Diseases.ContainsKey(rabies), Is.False);
                // #Sirius Change: alternative virus cures allow reinfection.
                Assert.That(carrier.Immunities.Contains(rabies), Is.False);
            });
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task SoapWashCuresRabiesImmediately()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var systems = server.ResolveDependency<IEntitySystemManager>();
        var diseases = systems.GetEntitySystem<SiriusDiseaseSystem>();
        var dirtiness = systems.GetEntitySystem<SiriusDirtySystem>();

        var rabies = new ProtoId<SiriusDiseasePrototype>("SiriusRabies");
        EntityUid uid = default;

        await server.WaitAssertion(() =>
        {
            uid = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            Assert.That(diseases.AddDisease(uid, rabies), Is.True);

            var dirt = entities.EnsureComponent<SiriusDirtyComponent>(uid);
            dirt.Cleanliness = dirt.PlainSoapCap;
            dirtiness.ApplyWashed(uid, dirt.PlainSoapPerSecond, dirt.PlainSoapCap, TimeSpan.FromSeconds(30));
            Assert.That(entities.HasComponent<SiriusWashedComponent>(uid), Is.True);
        });

        await pair.RunSeconds(1f);

        await server.WaitAssertion(() =>
        {
            var carrier = entities.GetComponent<SiriusDiseaseCarrierComponent>(uid);
            Assert.Multiple(() =>
            {
                Assert.That(carrier.Diseases.ContainsKey(rabies), Is.False);
                // #Sirius Change: washing is an alternative virus cure, not a vaccine.
                Assert.That(carrier.Immunities.Contains(rabies), Is.False);
            });
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task VaccinationGrantsImmunityToRabies()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var diseases = server.ResolveDependency<IEntitySystemManager>().GetEntitySystem<SiriusDiseaseSystem>();

        var rabies = new ProtoId<SiriusDiseasePrototype>("SiriusRabies");
        EntityUid uid = default;

        await server.WaitAssertion(() =>
        {
            uid = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            diseases.AddDisease(uid, rabies);
            diseases.Vaccinate(uid, rabies);
        });

        await server.WaitAssertion(() =>
        {
            var carrier = entities.GetComponent<SiriusDiseaseCarrierComponent>(uid);
            Assert.Multiple(() =>
            {
                Assert.That(carrier.Diseases.ContainsKey(rabies), Is.False);
                Assert.That(carrier.Immunities.Contains(rabies), Is.True);
            });
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task OrganInfectionIsTrackedPerOrganAndVisibleOnlyToAnalyzer()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var sysManager = server.ResolveDependency<IEntitySystemManager>();
        var body = sysManager.GetEntitySystem<SharedBodySystem>();
        var wounds = sysManager.GetEntitySystem<SiriusWoundInfectionSystem>();
        var organs = sysManager.GetEntitySystem<SiriusOrganInfectionSystem>();

        EntityUid uid = default;
        EntityUid organ = default;
        EntityUid host = default;
        EntityUid otherPart = default;
        var slot = string.Empty;

        await server.WaitAssertion(() =>
        {
            uid = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            var entry = body.GetBodyOrgans(uid).First(o => o.Component.SlotId == "liver");
            organ = entry.Id;
            slot = entry.Component.SlotId;
            host = body.GetParentPartOrNull(organ)!.Value;
            otherPart = body.GetBodyChildren(uid).First(part => part.Id != host).Id;

            Assert.That(organs.InfectOrgan(uid, organ), Is.True);
            var carrier = entities.GetComponent<SiriusDiseaseCarrierComponent>(uid);
            Assert.Multiple(() =>
            {
                Assert.That(carrier.OrganInfections.ContainsKey(slot), Is.True);
                Assert.That(carrier.OrganInfections[slot].Stage, Is.EqualTo(1));
            });
        });

        await pair.RunSeconds(12f);

        await server.WaitAssertion(() =>
        {
            var carrier = entities.GetComponent<SiriusDiseaseCarrierComponent>(uid);
            Assert.Multiple(() =>
            {
                Assert.That(carrier.OrganInfections[slot].Ticks, Is.GreaterThan(0f));
                Assert.That(wounds.GetAnalyzerLines(uid, null), Is.Empty);
                Assert.That(organs.GetAnalyzerLines(uid, null).Count, Is.EqualTo(1));
                Assert.That(organs.GetAnalyzerLines(uid, host).Count, Is.EqualTo(1));
                Assert.That(organs.GetAnalyzerLines(uid, otherPart), Is.Empty);
            });
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task OrganImmunityRequiresMatchingDrug()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var sysManager = server.ResolveDependency<IEntitySystemManager>();
        var body = sysManager.GetEntitySystem<SharedBodySystem>();
        var solutions = sysManager.GetEntitySystem<SharedSolutionContainerSystem>();
        var organs = sysManager.GetEntitySystem<SiriusOrganInfectionSystem>();

        EntityUid uid = default;
        EntityUid organ = default;
        var slot = string.Empty;

        await server.WaitAssertion(() =>
        {
            uid = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            organ = body.GetBodyOrgans(uid).First(o => o.Component.SlotId == "liver").Id;
            slot = "liver";

            Assert.That(organs.InfectOrgan(uid, organ), Is.True);
            var carrier = entities.GetComponent<SiriusDiseaseCarrierComponent>(uid);
            var state = carrier.OrganInfections[slot];
            state.Ticks = 10f;
            state.HostDamage = 50f;
            carrier.OrganInfections[slot] = state;
        });

        await pair.RunSeconds(6f);

        await server.WaitAssertion(() =>
        {
            var carrier = entities.GetComponent<SiriusDiseaseCarrierComponent>(uid);
            Assert.That(carrier.OrganInfections[slot].ImmunityTicks, Is.Zero);
        });

        await server.WaitAssertion(() =>
        {
            var blood = entities.GetComponent<BloodstreamComponent>(uid);
            Assert.That(blood.ChemicalSolution, Is.Not.Null);
            Assert.That(solutions.TryAddReagent(blood.ChemicalSolution!.Value, "Antidote", FixedPoint2.New(10)), Is.True);
        });

        await pair.RunSeconds(12f);

        await server.WaitAssertion(() =>
        {
            var infection = entities.GetComponent<SiriusDiseaseCarrierComponent>(uid).OrganInfections[slot];
            Assert.Multiple(() =>
            {
                Assert.That(infection.MedicineSeconds, Is.GreaterThan(0f));
                Assert.That(infection.ImmunityTicks, Is.GreaterThan(0f));
            });
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task RemovedInfectedOrganDisappears()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var sysManager = server.ResolveDependency<IEntitySystemManager>();
        var body = sysManager.GetEntitySystem<SharedBodySystem>();
        var organs = sysManager.GetEntitySystem<SiriusOrganInfectionSystem>();

        EntityUid uid = default;
        EntityUid organ = default;
        EntityUid host = default;
        var slot = string.Empty;

        await server.WaitAssertion(() =>
        {
            uid = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            organ = body.GetBodyOrgans(uid).First(o => o.Component.SlotId == "brain").Id;
            host = body.GetParentPartOrNull(organ)!.Value;
            slot = "brain";

            Assert.That(organs.InfectOrgan(uid, organ), Is.True);
            var ev = new OrganRemovedFromBodyEvent(uid, host);
            entities.EventBus.RaiseLocalEvent(organ, ref ev);
        });

        await server.WaitRunTicks(3);

        await server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                Assert.That(entities.Deleted(organ), Is.True);
                Assert.That(entities.GetComponent<SiriusDiseaseCarrierComponent>(uid).OrganInfections.ContainsKey(slot), Is.False);
            });
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task AdminHealClearsAllOrganInfections()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var sysManager = server.ResolveDependency<IEntitySystemManager>();
        var body = sysManager.GetEntitySystem<SharedBodySystem>();
        var organs = sysManager.GetEntitySystem<SiriusOrganInfectionSystem>();

        EntityUid uid = default;

        await server.WaitAssertion(() =>
        {
            uid = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            var infected = body.GetBodyOrgans(uid)
                .Where(o => o.Component.SlotId is "liver" or "brain")
                .ToList();
            foreach (var organ in infected)
                Assert.That(organs.InfectOrgan(uid, organ.Id), Is.True);

            var carrier = entities.GetComponent<SiriusDiseaseCarrierComponent>(uid);
            Assert.That(carrier.OrganInfections.Count, Is.EqualTo(infected.Count));

            organs.ClearAll(uid, carrier);
            Assert.That(carrier.OrganInfections, Is.Empty);
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task ExpandedDiseasesHaveExpectedDataAndCauses()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var prototypes = server.ResolveDependency<IPrototypeManager>();
        var locale = server.ResolveDependency<ILocalizationManager>();

        await server.WaitAssertion(() =>
        {
            var entitySources = new HashSet<string>();
            var reagentSources = new HashSet<string>();

            foreach (var (id, category, duration) in ExpandedDiseases)
            {
                Assert.That(prototypes.HasIndex<SiriusDiseasePrototype>(id), Is.True, $"Disease {id} did not load");
                var disease = prototypes.Index<SiriusDiseasePrototype>(id);

                Assert.Multiple(() =>
                {
                    Assert.That(disease.Category, Is.EqualTo(category), $"Wrong category for {id}");
                    Assert.That(locale.HasString(disease.Name), Is.True, $"Name locale missing for {id}");
                    Assert.That(locale.HasString(disease.Description), Is.True, $"Description locale missing for {id}");
                });

                if (category == SiriusDiseaseCategory.OrganDisease)
                    Assert.That(disease.TargetOrganSlot, Is.Not.Null, $"Organ slot missing for {id}");

                var timeCure = disease.Cures.OfType<SiriusTimeCure>().SingleOrDefault();
                if (id == "SiriusRadiationSickness")
                {
                    Assert.That(disease.Cures.OfType<SiriusNoRadiationCure>().Any(), Is.True);
                }
                else if (id == "SiriusSwampGases")
                {
                    // #Sirius Change: one disease keeps all three courses; no duplicate IDs.
                    Assert.That(timeCure, Is.Not.Null, $"No time cure for {id}");
                    Assert.That(timeCure!.Durations, Is.EqualTo(new[] { 1800f, 2400f, 3000f }));
                }
                else
                {
                    Assert.That(timeCure, Is.Not.Null, $"No time cure for {id}");
                    Assert.That(timeCure.MaxDuration, Is.EqualTo(duration), $"Wrong duration for {id}");
                }

                if (id.Contains("SwampGases"))
                    Assert.That(disease.Sources.OfType<SiriusSwampTileSource>().Any(), Is.True, $"Swamp gases need a swamp source for {id}");

                if (id == "SiriusJointLock")
                    Assert.That(disease.Effects.OfType<SiriusDiseaseMeleeRateEffect>().Single().Multiplier, Is.EqualTo(2f));

                foreach (var source in disease.Sources)
                {
                    switch (source)
                    {
                        case SiriusAnimalAttackSource attack:
                            foreach (var creature in attack.Creatures)
                                entitySources.Add(creature);
                            break;
                        case SiriusAnimalScreamSource scream:
                            foreach (var creature in scream.Creatures)
                                entitySources.Add(creature);
                            break;
                        case SiriusIngestionSource ingestion:
                            foreach (var food in ingestion.Prototypes)
                                entitySources.Add(food);
                            break;
                        case SiriusReagentSource reagent:
                            foreach (var reagentId in reagent.Reagents)
                                reagentSources.Add(reagentId);
                            break;
                        case SiriusSpikeTrapSource spikes:
                            foreach (var trap in spikes.Prototypes)
                                entitySources.Add(trap);
                            break;
                    }
                }
            }

            // #Sirius Change: swamp gases must stay a single disease prototype.
            Assert.That(prototypes.EnumeratePrototypes<SiriusDiseasePrototype>()
                .Count(proto => proto.ID.Contains("SwampGases")), Is.EqualTo(1));

            foreach (var entityId in entitySources)
                Assert.That(prototypes.HasIndex<EntityPrototype>(entityId), Is.True, $"Cause entity {entityId} does not exist");

            foreach (var reagentId in reagentSources)
                Assert.That(prototypes.HasIndex<ReagentPrototype>(reagentId), Is.True, $"Cause reagent {reagentId} does not exist");
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task SwampGasesRollOneDurationWithoutDuplicates()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var diseases = server.ResolveDependency<IEntitySystemManager>().GetEntitySystem<SiriusDiseaseSystem>();

        var id = new ProtoId<SiriusDiseasePrototype>("SiriusSwampGases");
        EntityUid uid = default;

        await server.WaitAssertion(() =>
        {
            uid = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            Assert.That(diseases.AddDisease(uid, id), Is.True);
            Assert.That(diseases.AddDisease(uid, id), Is.False);
        });

        await server.WaitAssertion(() =>
        {
            var carrier = entities.GetComponent<SiriusDiseaseCarrierComponent>(uid);
            var instance = carrier.Diseases[id];

            Assert.Multiple(() =>
            {
                Assert.That(carrier.Diseases.Count, Is.EqualTo(1));
                Assert.That(new[] { 1800f, 2400f, 3000f }, Does.Contain(instance.TimeCureDuration));
            });
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task AnimalAttackFromMarkedCarrierInfectsTarget()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        // #Sirius Change: use a 100% test source instead of the 3.75% carrier roll.
        var disease = new ProtoId<SiriusDiseasePrototype>("SiriusTestDogBiteVirus");

        EntityUid target = default;
        EntityUid animal = default;

        await server.WaitAssertion(() =>
        {
            target = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            animal = entities.SpawnEntity("N14MobDogFeral", testMap.MapCoords);

            // #Sirius Change: MapInit may already have marked this animal as a 3.75% carrier.
            var marker = entities.EnsureComponent<SiriusDiseaseAnimalCarrierComponent>(animal);
            if (!marker.Diseases.Contains(disease))
                marker.Diseases.Add(disease);

            var delta = new DamageSpecifier();
            delta.DamageDict["Brute"] = FixedPoint2.New(1);
            var ev = new DamageChangedEvent(entities.GetComponent<DamageableComponent>(target), delta, false, animal, false);
            entities.EventBus.RaiseLocalEvent(target, ev);
        });

        await server.WaitAssertion(() =>
        {
            Assert.That(entities.GetComponent<SiriusDiseaseCarrierComponent>(target).Diseases.ContainsKey(disease), Is.True);
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task ActiveDiseasesModifyDoAfterAndSpecialStats()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var systems = server.ResolveDependency<IEntitySystemManager>();
        var diseases = systems.GetEntitySystem<SiriusDiseaseSystem>();
        var effects = systems.GetEntitySystem<SiriusDiseaseEffectsSystem>();
        var special = systems.GetEntitySystem<SharedSpecialSystem>();

        EntityUid uid = default;

        await server.WaitAssertion(() =>
        {
            uid = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            var comp = entities.EnsureComponent<SpecialComponent>(uid);
            var carrier = entities.GetComponent<SiriusDiseaseCarrierComponent>(uid);

            // #Sirius Fix: debuffs are gated off during incubation. Jump to the severe stage
            // before asserting full-strength modifiers, the same way staged effects are applied.
            void SetStage(ProtoId<SiriusDiseasePrototype> id, int stage)
            {
                var instance = carrier.Diseases[id];
                instance.Elapsed = stage == 2 ? 60f : 20f;
                instance.Stage = stage;
                carrier.Diseases[id] = instance;
                effects.OnStageChanged(uid);
            }

            var radiation = new ProtoId<SiriusDiseasePrototype>("SiriusRadiationSickness");
            diseases.AddDisease(uid, radiation);
            SetStage(radiation, 2);
            Assert.That(comp.TemporaryStrengthModifier, Is.EqualTo(-1));

            var delay = new SiriusDoAfterDelayEvent(uid);
            entities.EventBus.RaiseLocalEvent(uid, ref delay, true);
            Assert.That(delay.Multiplier, Is.EqualTo(1f));

            var jelly = new ProtoId<SiriusDiseasePrototype>("SiriusJellyFinger");
            diseases.AddDisease(uid, jelly);
            SetStage(jelly, 2);
            delay = new SiriusDoAfterDelayEvent(uid);
            entities.EventBus.RaiseLocalEvent(uid, ref delay, true);
            Assert.That(delay.Multiplier, Is.EqualTo(2f));
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task EvolutionVirusMutatesBloodStatsAndTransformsOrCures()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var systems = server.ResolveDependency<IEntitySystemManager>();
        var diseases = systems.GetEntitySystem<SiriusDiseaseSystem>();
        var effects = systems.GetEntitySystem<SiriusDiseaseEffectsSystem>();
        var solutions = systems.GetEntitySystem<SharedSolutionContainerSystem>();
        var transmission = systems.GetEntitySystem<SiriusDiseaseTransmissionSystem>();

        var evolution = new ProtoId<SiriusDiseasePrototype>("SiriusEvolutionVirus");
        var testEvolution = new ProtoId<SiriusDiseasePrototype>("SiriusTestEvolutionVirus");
        var transfusion = new ProtoId<SiriusDiseasePrototype>("SiriusTestTransfusionVirus");
        EntityUid infected = default;
        EntityUid lowBlood = default;
        EntityUid transforming = default;
        EntityUid recipient = default;
        EntityUid pack = default;

        await server.WaitAssertion(() =>
        {
            infected = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            entities.EnsureComponent<SpecialComponent>(infected);
            Assert.That(diseases.AddDisease(infected, evolution), Is.True);
            Assert.That(entities.GetComponent<BloodstreamComponent>(infected).BloodReagent, Is.EqualTo("MutatingBlood"));

            var carrier = entities.GetComponent<SiriusDiseaseCarrierComponent>(infected);
            var instance = carrier.Diseases[evolution];
            instance.Elapsed = 31f;
            instance.Stage = 1;
            carrier.Diseases[evolution] = instance;
            effects.OnStageChanged(infected);

            var special = entities.GetComponent<SpecialComponent>(infected);
            Assert.Multiple(() =>
            {
                Assert.That(special.TemporaryStrengthModifier, Is.EqualTo(1));
                Assert.That(special.TemporaryEnduranceModifier, Is.EqualTo(1));
            });

            lowBlood = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            Assert.That(diseases.AddDisease(lowBlood, evolution), Is.True);
            var blood = entities.GetComponent<BloodstreamComponent>(lowBlood);
            Assert.That(solutions.ResolveSolution(lowBlood, blood.BloodSolutionName, ref blood.BloodSolution, out var solution), Is.True);
            solution!.SetContents(new[] { new ReagentQuantity("MutatingBlood", FixedPoint2.New(1), null) }, false);

            transforming = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            diseases.AddDisease(transforming, testEvolution);
            var transformCarrier = entities.GetComponent<SiriusDiseaseCarrierComponent>(transforming);
            var transformInstance = transformCarrier.Diseases[testEvolution];
            transformInstance.Elapsed = 61f;
            transformInstance.Stage = 2;
            transformCarrier.Diseases[testEvolution] = transformInstance;

            recipient = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            pack = entities.SpawnEntity("SiriusMutantBloodpack", testMap.MapCoords);
            transmission.HandleTransfusion(recipient, pack);
        });

        // #Sirius Change: the stage-2 mutation is applied on a virus tick, now four times slower.
        await pair.RunSeconds(5f);

        await server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                Assert.That(entities.GetComponent<SiriusDiseaseCarrierComponent>(lowBlood).Diseases.ContainsKey(evolution), Is.False);
                Assert.That(entities.GetComponent<BloodstreamComponent>(lowBlood).BloodReagent, Is.EqualTo("Blood"));
                Assert.That(entities.GetComponent<HumanoidAppearanceComponent>(transforming).Species.Id, Is.EqualTo("SuperMutant"));
                Assert.That(entities.HasComponent<Content.Shared._N14.SuperMutant.SuperMutantComponent>(transforming), Is.True);
                Assert.That(entities.GetComponent<SiriusDiseaseCarrierComponent>(transforming).Diseases.ContainsKey(testEvolution), Is.False);
                Assert.That(entities.GetComponent<SiriusDiseaseCarrierComponent>(recipient).Diseases.ContainsKey(transfusion), Is.True);
                Assert.That(entities.GetComponent<BloodstreamComponent>(recipient).BloodReagent, Is.EqualTo("MutatingBlood"));
            });
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task ChickenpoxSpreadsByBiteAirAndContact()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var systems = server.ResolveDependency<IEntitySystemManager>();
        var diseases = systems.GetEntitySystem<SiriusDiseaseSystem>();
        var xforms = systems.GetEntitySystem<SharedTransformSystem>();

        var contactVirus = new ProtoId<SiriusDiseasePrototype>("SiriusTestContactVirus");
        EntityUid source = default;
        EntityUid near = default;
        EntityUid far = default;
        EntityUid biteTarget = default;
        EntityUid ghoul = default;
        EntityUid puller = default;
        EntityUid pulled = default;

        await server.WaitAssertion(() =>
        {
            source = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            diseases.AddDisease(source, contactVirus);
            var origin = xforms.GetWorldPosition(source);

            near = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            far = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            xforms.SetWorldPosition(near, origin + new Vector2(3f, 0f));
            xforms.SetWorldPosition(far, origin + new Vector2(10f, 0f));

            biteTarget = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            ghoul = entities.SpawnEntity("N14MobGhoulFeral", testMap.MapCoords);
            xforms.SetWorldPosition(biteTarget, origin + new Vector2(20f, 0f));
            xforms.SetWorldPosition(ghoul, origin + new Vector2(20f, 0f));
            var delta = new DamageSpecifier();
            delta.DamageDict["Brute"] = FixedPoint2.New(1);
            var bite = new DamageChangedEvent(entities.GetComponent<DamageableComponent>(biteTarget), delta, false, ghoul, false);
            entities.EventBus.RaiseLocalEvent(biteTarget, bite);

            puller = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            pulled = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            diseases.AddDisease(puller, contactVirus);
            xforms.SetWorldPosition(puller, origin + new Vector2(40f, 0f));
            xforms.SetWorldPosition(pulled, origin + new Vector2(42f, 0f));
            var pull = new StartPullAttemptEvent(puller, pulled);
            entities.EventBus.RaiseLocalEvent(puller, pull);
        });

        // #Sirius Fix: contact spreading follows a virus tick, which now takes about eight
        // seconds with the global 2x slowdown and the 4x virus divisor. Repeated half-chance
        // airborne ticks need a longer window than a formerly guaranteed tick.
        await pair.RunSeconds(30f);

        await server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                Assert.That(entities.GetComponent<SiriusDiseaseCarrierComponent>(near).Diseases.ContainsKey(contactVirus), Is.True);
                Assert.That(entities.GetComponent<SiriusDiseaseCarrierComponent>(far).Diseases.ContainsKey(contactVirus), Is.False);
                Assert.That(entities.GetComponent<SiriusDiseaseCarrierComponent>(pulled).Diseases.ContainsKey(contactVirus), Is.True);
            });
        });

        // #Sirius Add: the ghoul-bite source is checked on the real chickenpox prototype.
        await server.WaitAssertion(() =>
        {
            var pox = new ProtoId<SiriusDiseasePrototype>("SiriusTestChickenpoxBiteVirus");
            Assert.That(entities.GetComponent<SiriusDiseaseCarrierComponent>(biteTarget).Diseases.ContainsKey(pox), Is.True);
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task ChickenpoxAlternativeCuresRemoveVirus()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var systems = server.ResolveDependency<IEntitySystemManager>();
        var diseases = systems.GetEntitySystem<SiriusDiseaseSystem>();
        var solutions = systems.GetEntitySystem<SharedSolutionContainerSystem>();
        var transmission = systems.GetEntitySystem<SiriusDiseaseTransmissionSystem>();
        var thirst = systems.GetEntitySystem<ThirstSystem>();
        var xforms = systems.GetEntitySystem<SharedTransformSystem>();

        var pox = new ProtoId<SiriusDiseasePrototype>("SiriusChickenpox");
        EntityUid ointment = default;
        EntityUid antihistamine = default;
        EntityUid showered = default;
        EntityUid rested = default;

        await server.WaitAssertion(() =>
        {
            var origin = xforms.GetWorldPosition(entities.SpawnEntity("MobHuman", testMap.MapCoords));

            ointment = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            diseases.AddDisease(ointment, pox);
            transmission.HandleTopicalTreatment(ointment);

            antihistamine = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            diseases.AddDisease(antihistamine, pox);
            var blood = entities.GetComponent<BloodstreamComponent>(antihistamine);
            var manager = entities.EnsureComponent<SolutionContainerManagerComponent>(antihistamine);
            Assert.That(solutions.EnsureSolutionEntity((antihistamine, manager), blood.ChemicalSolutionName,
                out var chemical, blood.ChemicalMaxVolume), Is.True);
            Assert.That(solutions.TryAddReagent(chemical!.Value, "Diphenhydramine", FixedPoint2.New(5)), Is.True);

            showered = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            var shower = entities.SpawnEntity("Shower", testMap.MapCoords);
            entities.GetComponent<ShowerComponent>(shower).ToggleShower = true;
            xforms.SetWorldPosition(showered, origin);
            xforms.SetWorldPosition(shower, origin);
            diseases.AddDisease(showered, pox);

            rested = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            diseases.AddDisease(rested, pox);
            entities.EnsureComponent<SleepingComponent>(rested);
            thirst.SetThirst(rested, entities.EnsureComponent<ThirstComponent>(rested), 500f);
            var restedCarrier = entities.GetComponent<SiriusDiseaseCarrierComponent>(rested);
            restedCarrier.RecentlyEatenFoods.Add("Soup");
            restedCarrier.FoodMemorySeconds = SiriusDiseaseTransmissionSystem.FoodMemoryDuration;
        });

        await pair.RunSeconds(1f);

        await server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                Assert.That(entities.GetComponent<SiriusDiseaseCarrierComponent>(ointment).Diseases.ContainsKey(pox), Is.False);
                Assert.That(entities.GetComponent<SiriusDiseaseCarrierComponent>(antihistamine).Diseases.ContainsKey(pox), Is.False);
                Assert.That(entities.GetComponent<SiriusDiseaseCarrierComponent>(showered).Diseases.ContainsKey(pox), Is.False);
                Assert.That(entities.GetComponent<SiriusDiseaseCarrierComponent>(rested).Diseases.ContainsKey(pox), Is.False);
            });
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task DetoxinSpeedsOrdinaryRecoveryFourTimes()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var systems = server.ResolveDependency<IEntitySystemManager>();
        var diseases = systems.GetEntitySystem<SiriusDiseaseSystem>();
        var solutions = entities.System<SharedSolutionContainerSystem>();

        EntityUid normal = default;
        EntityUid detoxin = default;
        var disease = new ProtoId<SiriusDiseasePrototype>("SiriusCommonCold");

        await server.WaitAssertion(() =>
        {
            normal = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            detoxin = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            diseases.AddDisease(normal, disease);
            diseases.AddDisease(detoxin, disease);

            var blood = entities.GetComponent<BloodstreamComponent>(detoxin);
            Assert.That(solutions.ResolveSolution(
                detoxin,
                blood.ChemicalSolutionName,
                ref blood.ChemicalSolution,
                out _), Is.True);
            Assert.That(blood.ChemicalSolution, Is.Not.Null);
            Assert.That(solutions.TryAddReagent(
                blood.ChemicalSolution!.Value,
                SiriusDiseaseSystem.DetoxinReagent,
                FixedPoint2.New(1)), Is.True);
        });

        await pair.RunSeconds(1f);

        await server.WaitAssertion(() =>
        {
            var normalCarrier = entities.GetComponent<SiriusDiseaseCarrierComponent>(normal);
            var detoxinCarrier = entities.GetComponent<SiriusDiseaseCarrierComponent>(detoxin);
            var normalElapsed = normalCarrier.Diseases[disease].Elapsed;
            var detoxinElapsed = detoxinCarrier.Diseases[disease].Elapsed;

            Assert.That(normalElapsed, Is.GreaterThan(0f));
            Assert.That(detoxinElapsed, Is.EqualTo(normalElapsed * SiriusDiseaseSystem.DetoxinRecoveryMultiplier)
                .Within(0.05f));
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task FurryVirusSpreadsAndChangesVoiceAndAppearance()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var systems = server.ResolveDependency<IEntitySystemManager>();
        var diseases = systems.GetEntitySystem<SiriusDiseaseSystem>();
        var effects = systems.GetEntitySystem<SiriusDiseaseEffectsSystem>();
        var xforms = systems.GetEntitySystem<SharedTransformSystem>();

        var virus = new ProtoId<SiriusDiseasePrototype>("SiriusTestFurryVirus");
        EntityUid source = default;
        EntityUid near = default;
        EntityUid far = default;

        await server.WaitAssertion(() =>
        {
            source = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            var origin = xforms.GetWorldPosition(source);
            diseases.AddDisease(source, virus);

            // #Sirius Change: viruses now tick four times slower, so jump to the severe stage
            // instead of waiting minutes; effects still need the normal stage-change hook.
            var sourceCarrier = entities.GetComponent<SiriusDiseaseCarrierComponent>(source);
            var instance = sourceCarrier.Diseases[virus];
            instance.Elapsed = 61f;
            instance.Stage = 2;
            sourceCarrier.Diseases[virus] = instance;
            effects.OnStageChanged(source);

            near = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            far = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            xforms.SetWorldPosition(near, origin + new Vector2(3f, 0f));
            // #Sirius Fix: keep the outside observer more than three tiles from both carriers.
            xforms.SetWorldPosition(far, origin + new Vector2(20f, 0f));
        });

        // #Sirius Fix: this virus has a 2x tick rate, so one viral tick takes about four
        // seconds after the global slowdown. Wait for repeated half-chance ticks.
        await pair.RunSeconds(24f);

        await server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                Assert.That(entities.GetComponent<SiriusDiseaseCarrierComponent>(source).Diseases.ContainsKey(virus), Is.True);
                Assert.That(entities.GetComponent<SiriusDiseaseCarrierComponent>(near).Diseases.ContainsKey(virus), Is.True);
                Assert.That(entities.GetComponent<SiriusDiseaseCarrierComponent>(far).Diseases.ContainsKey(virus), Is.False);
                Assert.That(entities.HasComponent<OwOAccentComponent>(source), Is.True);

                var speech = entities.GetComponent<SpeechComponent>(source);
                Assert.That(speech.SpeechVerb.Id, Is.EqualTo("SiriusFurryVerb"));
                Assert.That(speech.SpeechSounds?.Id, Is.EqualTo("SiriusFurrySounds"));

                var markings = entities.GetComponent<HumanoidAppearanceComponent>(source).MarkingSet.Markings;
                Assert.That(markings.TryGetValue(MarkingCategories.HeadTop, out var ears)
                            && ears.Any(marking => marking.MarkingId == "SiriusFurryEar"), Is.True);
                Assert.That(markings.TryGetValue(MarkingCategories.Tail, out var tail)
                            && tail.Any(marking => marking.MarkingId == "SiriusFurryTail"), Is.True);
            });
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task TheobromineCuresFurryVirusAndRestoresVoice()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var systems = server.ResolveDependency<IEntitySystemManager>();
        var diseases = systems.GetEntitySystem<SiriusDiseaseSystem>();
        var solutions = systems.GetEntitySystem<SharedSolutionContainerSystem>();

        var virus = new ProtoId<SiriusDiseasePrototype>("SiriusFurryVirus");
        EntityUid infected = default;
        string originalVerb = string.Empty;
        string originalSounds = string.Empty;

        await server.WaitAssertion(() =>
        {
            infected = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            var originalSpeech = entities.GetComponent<SpeechComponent>(infected);
            originalVerb = originalSpeech.SpeechVerb.Id;
            originalSounds = originalSpeech.SpeechSounds?.Id ?? string.Empty;
            diseases.AddDisease(infected, virus);

            var blood = entities.GetComponent<BloodstreamComponent>(infected);
            var manager = entities.EnsureComponent<SolutionContainerManagerComponent>(infected);
            Assert.That(solutions.EnsureSolutionEntity((infected, manager), blood.ChemicalSolutionName,
                out var chemical, blood.ChemicalMaxVolume), Is.True);
            Assert.That(solutions.TryAddReagent(chemical!.Value, "Theobromine", FixedPoint2.New(10)), Is.True);
        });

        await pair.RunSeconds(1f);

        await server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                Assert.That(entities.GetComponent<SiriusDiseaseCarrierComponent>(infected).Diseases.ContainsKey(virus), Is.False);
                Assert.That(entities.HasComponent<OwOAccentComponent>(infected), Is.False);
                Assert.That(entities.GetComponent<SpeechComponent>(infected).SpeechVerb.Id, Is.EqualTo(originalVerb));
                Assert.That(entities.GetComponent<SpeechComponent>(infected).SpeechSounds?.Id, Is.EqualTo(originalSounds));
            });

            var markings = entities.GetComponent<HumanoidAppearanceComponent>(infected).MarkingSet.Markings;
            Assert.That(markings.Values.SelectMany(list => list).Any(marking =>
                marking.MarkingId is "SiriusFurryEar" or "SiriusFurryTail"), Is.False);
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task VaccinationNeedsFiveMinutesAndFailsIfInfected()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var systems = server.ResolveDependency<IEntitySystemManager>();
        var diseases = systems.GetEntitySystem<SiriusDiseaseSystem>();
        var timing = server.ResolveDependency<IGameTiming>();

        var flu = new ProtoId<SiriusDiseasePrototype>("SiriusInfluenza");
        const string statusKey = "SiriusVaccinationInfluenza";
        EntityUid uid = default;

        await server.WaitAssertion(() =>
        {
            uid = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            Assert.That(diseases.StartVaccination(uid, flu, statusKey), Is.True);

            var carrier = entities.GetComponent<SiriusDiseaseCarrierComponent>(uid);
            Assert.Multiple(() =>
            {
                Assert.That(carrier.Vaccinations.ContainsKey(statusKey), Is.True);
                Assert.That(carrier.Immunities.Contains(flu), Is.False);
            });

            // #Sirius Change: catching the virus during the observation window spoils the shot.
            Assert.That(diseases.TryInfect(uid, flu, 1f), Is.True);
            var state = carrier.Vaccinations[statusKey];
            state.ExpiresAt = timing.CurTime;
            carrier.Vaccinations[statusKey] = state;
        });

        await server.WaitRunTicks(1);

        await server.WaitAssertion(() =>
        {
            var carrier = entities.GetComponent<SiriusDiseaseCarrierComponent>(uid);
            Assert.Multiple(() =>
            {
                Assert.That(carrier.Diseases.ContainsKey(flu), Is.True);
                Assert.That(carrier.Vaccinations.ContainsKey(statusKey), Is.False);
                Assert.That(carrier.Immunities.Contains(flu), Is.False);
            });

            diseases.CureDisease(uid, carrier, flu, grantImmunity: false);
            Assert.That(diseases.StartVaccination(uid, flu, statusKey), Is.True);
            var state = carrier.Vaccinations[statusKey];
            state.ExpiresAt = timing.CurTime;
            carrier.Vaccinations[statusKey] = state;
        });

        await server.WaitRunTicks(1);

        await server.WaitAssertion(() =>
        {
            var carrier = entities.GetComponent<SiriusDiseaseCarrierComponent>(uid);
            Assert.Multiple(() =>
            {
                Assert.That(carrier.Vaccinations.ContainsKey(statusKey), Is.False);
                Assert.That(carrier.Immunities.Contains(flu), Is.True);
            });
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task VaccinatorProducesFiveDosesForOneVirus()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var diseases = server.ResolveDependency<IEntitySystemManager>().GetEntitySystem<SiriusDiseaseSystem>();

        var flu = new ProtoId<SiriusDiseasePrototype>("SiriusInfluenza");
        EntityUid vaccinator = default;

        await server.WaitAssertion(() =>
        {
            vaccinator = entities.SpawnEntity("SiriusVaccinator", testMap.MapCoords);
            var comp = entities.GetComponent<SiriusVaccinatorComponent>(vaccinator);
            comp.QueuedDisease = flu.Id;
            comp.Processing = true;
            comp.Accumulator = comp.ProcessDelay;
        });

        await server.WaitRunTicks(1);

        await server.WaitAssertion(() =>
        {
            var doses = entities.EntityQuery<SiriusVaccineComponent>().ToList();
            Assert.Multiple(() =>
            {
                Assert.That(doses, Has.Count.EqualTo(5));
                Assert.That(doses.All(dose => dose.Disease == flu.Id && !dose.Used), Is.True);
            });

            var target = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            Assert.That(diseases.AddDisease(target, flu), Is.True);
            diseases.Vaccinate(target, flu);

            var carrier = entities.GetComponent<SiriusDiseaseCarrierComponent>(target);
            Assert.Multiple(() =>
            {
                Assert.That(carrier.Diseases.ContainsKey(flu), Is.False);
                Assert.That(carrier.Immunities.Contains(flu), Is.True);
            });
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task AdminHealAndDeathClearActiveDiseasesWithoutImmunity()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var diseases = server.ResolveDependency<IEntitySystemManager>().GetEntitySystem<SiriusDiseaseSystem>();

        var cold = new ProtoId<SiriusDiseasePrototype>("SiriusCommonCold");
        var flu = new ProtoId<SiriusDiseasePrototype>("SiriusInfluenza");
        const string statusKey = "SiriusVaccinationInfluenza";
        EntityUid uid = default;

        await server.WaitAssertion(() =>
        {
            uid = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            var carrier = entities.GetComponent<SiriusDiseaseCarrierComponent>(uid);

            Assert.That(diseases.AddDisease(uid, cold), Is.True);
            diseases.CureDisease(uid, carrier, cold);
            Assert.That(carrier.Immunities.Contains(cold), Is.True);

            Assert.That(diseases.AddDisease(uid, flu), Is.True);
            Assert.That(diseases.StartVaccination(uid, flu, statusKey), Is.False);
            diseases.CureDisease(uid, carrier, flu, grantImmunity: false);
            Assert.That(diseases.StartVaccination(uid, flu, statusKey), Is.True);
            Assert.That(diseases.AddDisease(uid, flu), Is.True);

            entities.EventBus.RaiseLocalEvent(uid, new RejuvenateEvent());
            Assert.Multiple(() =>
            {
                Assert.That(carrier.Diseases, Is.Empty);
                Assert.That(carrier.Vaccinations, Is.Empty);
                Assert.That(carrier.Immunities.Contains(cold), Is.True);
                Assert.That(carrier.Immunities.Contains(flu), Is.False);
            });

            Assert.That(diseases.AddDisease(uid, flu), Is.True);
            var changed = new MobStateChangedEvent(
                uid, entities.GetComponent<MobStateComponent>(uid), MobState.Alive, MobState.Dead);
            entities.EventBus.RaiseLocalEvent(uid, changed);
            Assert.Multiple(() =>
            {
                Assert.That(carrier.Diseases, Is.Empty);
                Assert.That(carrier.Immunities.Contains(cold), Is.True);
                Assert.That(carrier.Immunities.Contains(flu), Is.False);
            });
        });

        await pair.CleanReturnAsync();
    }

    // #Sirius Add: super mutants and nightkin are immune to ordinary and organ diseases only;
    // viruses and wound infections still affect them.
    [Test]
    public async Task SuperMutantAndNightkinIgnoreDiseaseAndOrganDiseaseOnly()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var systems = server.ResolveDependency<IEntitySystemManager>();
        var diseases = systems.GetEntitySystem<SiriusDiseaseSystem>();
        var body = systems.GetEntitySystem<SharedBodySystem>();
        var wounds = systems.GetEntitySystem<SiriusWoundInfectionSystem>();
        var organs = systems.GetEntitySystem<SiriusOrganInfectionSystem>();

        var cold = new ProtoId<SiriusDiseasePrototype>("SiriusCommonCold"); // Disease
        var brain = new ProtoId<SiriusDiseasePrototype>("SiriusBrainDisease"); // OrganDisease
        var virus = new ProtoId<SiriusDiseasePrototype>("SiriusTestVirus"); // Virus

        await server.WaitAssertion(() =>
        {
            foreach (var model in new[] { "N14MobSuperMutant", "N14MobNightkinPlayer" })
            {
                var uid = entities.SpawnEntity(model, testMap.MapCoords);
                Assert.That(entities.HasComponent<MobStateComponent>(uid), Is.True,
                    $"{model} must be a mob");

                var arm = body.GetBodyChildren(uid).First(part => part.Component.PartType == BodyPartType.Arm).Id;
                var liver = body.GetBodyOrgans(uid).First(organ => organ.Component.SlotId == "liver").Id;

                Assert.Multiple(() =>
                {
                    Assert.That(diseases.AddDisease(uid, cold), Is.False,
                        $"{model} caught an ordinary disease");
                    Assert.That(diseases.AddDisease(uid, brain), Is.False,
                        $"{model} caught an organ disease");
                    Assert.That(diseases.AddDisease(uid, virus), Is.True,
                        $"{model} failed to catch a virus");
                    Assert.That(wounds.InfectPart(uid, arm), Is.True,
                        $"{model} failed to get a wound infection");
                    Assert.That(organs.InfectOrgan(uid, liver), Is.False,
                        $"{model} caught an organ infection");
                });
            }
        });

        await pair.CleanReturnAsync();
    }

    // #Sirius Add: clothing protects only when worn in its intended slot, and layers multiply.
    [Test]
    public async Task ClothingProtectionRequiresWornSlotAndMultipliesAcrossLayers()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var inventory = entities.System<InventorySystem>();
        var diseases = server.ResolveDependency<IEntitySystemManager>().GetEntitySystem<SiriusDiseaseSystem>();

        var virus = new ProtoId<SiriusDiseasePrototype>("SiriusTestVirus");
        EntityUid uid = default;

        await server.WaitAssertion(() =>
        {
            uid = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            Assert.That(diseases.GetClothingProtection(uid), Is.EqualTo(0f).Within(0.0001f),
                "A naked character has no protection");

            // Worn gas mask: 50%.
            var gasMask = entities.SpawnEntity("ClothingMaskGas", testMap.MapCoords);
            Assert.That(inventory.TryEquip(uid, gasMask, "mask"), Is.True);
            Assert.That(diseases.GetClothingProtection(uid), Is.EqualTo(0.5f).Within(0.0001f),
                "Worn gas mask");
            Assert.That(inventory.TryUnequip(uid, "mask"), Is.True);

            // The N14 hazmat mask carries an authored bio-protection value: 60%.
            var hazmatMask = entities.SpawnEntity("N14ClothingMaskHazmatHelmet", testMap.MapCoords);
            Assert.That(inventory.TryEquip(uid, hazmatMask, "mask"), Is.True);
            Assert.That(diseases.GetClothingProtection(uid), Is.EqualTo(0.6f).Within(0.0001f),
                "Authored hazmat mask");
            Assert.That(inventory.TryUnequip(uid, "mask"), Is.True);

            // Medical mask: 40%.
            var medicalMask = entities.SpawnEntity("ClothingMaskBreathMedical", testMap.MapCoords);
            Assert.That(inventory.TryEquip(uid, medicalMask, "mask"), Is.True);
            Assert.That(diseases.GetClothingProtection(uid), Is.EqualTo(0.4f).Within(0.0001f),
                "Medical mask");
            Assert.That(inventory.TryUnequip(uid, "mask"), Is.True);

            // Sterile mask is medical too: 40%.
            var sterileMask = entities.SpawnEntity("ClothingMaskSterile", testMap.MapCoords);
            Assert.That(inventory.TryEquip(uid, sterileMask, "mask"), Is.True);
            Assert.That(diseases.GetClothingProtection(uid), Is.EqualTo(0.4f).Within(0.0001f),
                "Sterile mask");
            Assert.That(inventory.TryUnequip(uid, "mask"), Is.True);

            // Generic face cover (balaclava) is not medical: 20%.
            var balaclava = entities.SpawnEntity("N14ClothingMaskBrownBalaclava", testMap.MapCoords);
            Assert.That(inventory.TryEquip(uid, balaclava, "mask"), Is.True);
            Assert.That(diseases.GetClothingProtection(uid), Is.EqualTo(0.2f).Within(0.0001f),
                "Generic face cover");
            Assert.That(inventory.TryUnequip(uid, "mask"), Is.True);

            // Any outer clothing: 20%.
            var jacket = entities.SpawnEntity("ClothingOuterCoatBomber", testMap.MapCoords);
            Assert.That(inventory.TryEquip(uid, jacket, "outerClothing"), Is.True);
            Assert.That(diseases.GetClothingProtection(uid), Is.EqualTo(0.2f).Within(0.0001f),
                "Bomber jacket");
            Assert.That(inventory.TryUnequip(uid, "outerClothing"), Is.True);

            // Medical/lab coat: 75%.
            var labCoat = entities.SpawnEntity("ClothingOuterCoatLab", testMap.MapCoords);
            Assert.That(inventory.TryEquip(uid, labCoat, "outerClothing"), Is.True);
            Assert.That(diseases.GetClothingProtection(uid), Is.EqualTo(0.75f).Within(0.0001f),
                "Lab coat");
            Assert.That(inventory.TryUnequip(uid, "outerClothing"), Is.True);

            // Any inner clothing: 10%.
            var jumpsuit = entities.SpawnEntity("ClothingUniformJumpsuitColorGrey", testMap.MapCoords);
            Assert.That(inventory.TryEquip(uid, jumpsuit, "jumpsuit"), Is.True);
            Assert.That(diseases.GetClothingProtection(uid), Is.EqualTo(0.1f).Within(0.0001f),
                "Jumpsuit");

            // A mask carried in a pocket is not worn and must not protect.
            var pocketMask = entities.SpawnEntity("ClothingMaskGas", testMap.MapCoords);
            Assert.That(inventory.TryEquip(uid, pocketMask, "pocket1"), Is.True);
            Assert.That(diseases.GetClothingProtection(uid), Is.EqualTo(0.1f).Within(0.0001f),
                "Mask in pocket");

            // Layers multiply: 50% mask + 20% outer + 10% inner -> 1 - 0.5*0.8*0.9 = 0.64.
            var wornGasMask = entities.SpawnEntity("ClothingMaskGas", testMap.MapCoords);
            var wornJacket = entities.SpawnEntity("ClothingOuterCoatBomber", testMap.MapCoords);
            Assert.That(inventory.TryEquip(uid, wornGasMask, "mask"), Is.True);
            Assert.That(inventory.TryEquip(uid, wornJacket, "outerClothing"), Is.True);
            Assert.That(diseases.GetClothingProtection(uid), Is.EqualTo(0.64f).Within(0.0001f),
                "Layers must multiply");

            // A scripted/admin guarantee (chance >= 1) bypasses clothing, as before.
            Assert.That(diseases.TryInfect(uid, virus, 1f), Is.True,
                "A guaranteed infection must bypass clothing protection");
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task HandsAndAdditionalMedicalOuterClothingProtect()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var inventory = entities.System<InventorySystem>();
        var diseases = server.ResolveDependency<IEntitySystemManager>().GetEntitySystem<SiriusDiseaseSystem>();

        EntityUid uid = default;

        void Equip(string prototype, string slot, float protection, string name)
        {
            var item = entities.SpawnEntity(prototype, testMap.MapCoords);
            Assert.That(inventory.TryEquip(uid, item, slot), Is.True, name);
            Assert.That(diseases.GetClothingProtection(uid), Is.EqualTo(protection).Within(0.0001f), name);
            Assert.That(inventory.TryUnequip(uid, slot), Is.True, name);
        }

        await server.WaitAssertion(() =>
        {
            uid = entities.SpawnEntity("MobHuman", testMap.MapCoords);

            Equip("ClothingHandsGlovesColorBlack", "gloves", 0.2f, "ordinary gloves");
            Equip("ClothingHandsGlovesFingerless", "gloves", 0.1f, "fingerless gloves");
            Equip("ClothingHandsGlovesLatex", "gloves", 0.5f, "latex gloves");
            Equip("ClothingHandsGlovesNitrile", "gloves", 0.7f, "nitrile gloves");
            Equip("ClothingHandsGlovesCombat", "gloves", 0f, "combat gloves");
            Equip("ClothingHandsGlovesPowerglove", "gloves", 0f, "power gloves");

            Equip("N14ClothingOuterCoatFollowerLab", "outerClothing", 0.75f, "Followers lab coat");
            Equip("N14ClothingOuterCoatFollowersArmored", "outerClothing", 0.75f, "Followers armored lab coat");
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task RadiationAndBioGearProtectIncludingHeadSlot()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var inventory = entities.System<InventorySystem>();
        var diseases = server.ResolveDependency<IEntitySystemManager>().GetEntitySystem<SiriusDiseaseSystem>();

        await server.WaitAssertion(() =>
        {
            var uid = entities.SpawnEntity("MobHuman", testMap.MapCoords);
            Assert.That(diseases.GetClothingProtection(uid), Is.EqualTo(0f).Within(0.0001f),
                "A naked character has no protection");

            // Radiation suit 80%, hood 50%: 1 - 0.2 * 0.5 = 0.9.
            var radSuit = entities.SpawnEntity("ClothingOuterSuitRad", testMap.MapCoords);
            var radHood = entities.SpawnEntity("ClothingHeadHatHoodRad", testMap.MapCoords);
            Assert.That(inventory.TryEquip(uid, radSuit, "outerClothing"), Is.True);
            Assert.That(diseases.GetClothingProtection(uid), Is.EqualTo(0.8f).Within(0.0001f),
                "Radiation suit");
            Assert.That(inventory.TryEquip(uid, radHood, "head"), Is.True);
            Assert.That(diseases.GetClothingProtection(uid), Is.EqualTo(0.9f).Within(0.0001f),
                "Radiation hood must add its head-slot protection");
            Assert.That(inventory.TryUnequip(uid, "head"), Is.True);
            Assert.That(inventory.TryUnequip(uid, "outerClothing"), Is.True);

            // Bio suit 90%, bio hood 60%: 1 - 0.1 * 0.4 = 0.96, capped at 95%.
            var bioSuit = entities.SpawnEntity("ClothingOuterBioGeneral", testMap.MapCoords);
            var bioHood = entities.SpawnEntity("ClothingHeadHatHoodBioGeneral", testMap.MapCoords);
            Assert.That(inventory.TryEquip(uid, bioSuit, "outerClothing"), Is.True);
            Assert.That(diseases.GetClothingProtection(uid), Is.EqualTo(0.9f).Within(0.0001f),
                "Bio suit");
            Assert.That(inventory.TryEquip(uid, bioHood, "head"), Is.True);
            Assert.That(diseases.GetClothingProtection(uid), Is.EqualTo(0.95f).Within(0.0001f),
                "Bio hood must add protection and the combined value is capped");
            Assert.That(inventory.TryUnequip(uid, "head"), Is.True);
            Assert.That(inventory.TryUnequip(uid, "outerClothing"), Is.True);

            // N14 hazmat suit 90% plus its mask 60% is also capped at 95%.
            var hazmatSuit = entities.SpawnEntity("N14ClothingOuterHazmatSuit", testMap.MapCoords);
            var hazmatMask = entities.SpawnEntity("N14ClothingMaskHazmatHelmet", testMap.MapCoords);
            Assert.That(inventory.TryEquip(uid, hazmatSuit, "outerClothing"), Is.True);
            Assert.That(inventory.TryEquip(uid, hazmatMask, "mask"), Is.True);
            Assert.That(diseases.GetClothingProtection(uid), Is.EqualTo(0.95f).Within(0.0001f),
                "Hazmat suit and mask must combine and cap");

            // The same helmet carried in a pocket does not protect because it is not worn.
            // Pockets only open once a jumpsuit is worn, and the jumpsuit itself adds 10%.
            Assert.That(inventory.TryUnequip(uid, "mask", silent: true), Is.True);
            var jumpsuit = entities.SpawnEntity("ClothingUniformJumpsuitColorGrey", testMap.MapCoords);
            Assert.That(inventory.TryEquip(uid, jumpsuit, "jumpsuit"), Is.True);
            var spareHelmet = entities.SpawnEntity("N14ClothingHeadHatHelmetRadHelmet", testMap.MapCoords);
            Assert.That(inventory.TryEquip(uid, spareHelmet, "pocket1"), Is.True);
            Assert.That(diseases.GetClothingProtection(uid), Is.EqualTo(0.91f).Within(0.0001f),
                "A helmet in a pocket must not add head protection");
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task DiseaseProtectionShowsInArmorExamine()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var diseases = server.ResolveDependency<IEntitySystemManager>().GetEntitySystem<SiriusDiseaseSystem>();

        string ExpectedValue(float value) => FormattedMessage.FromMarkupOrThrow(
            Loc.GetString("sirius-armor-examine-disease", ("value", value))).ToString();

        void AssertProtection(string prototype, SlotFlags slot, float value)
        {
            var item = entities.SpawnEntity(prototype, testMap.MapCoords);
            var ev = new ArmorExamineEvent(new FormattedMessage());
            entities.EventBus.RaiseLocalEvent(item, ref ev);

            var expected = ExpectedValue(value);
            Assert.Multiple(() =>
            {
                Assert.That(diseases.GetItemDiseaseProtection(item, slot), Is.EqualTo(value / 100f).Within(0.0001f));
                Assert.That(ev.Msg.ToString(), Does.Contain(expected),
                    $"{prototype} must show its actual disease protection in the armor examine");
            });
        }

        await server.WaitAssertion(() =>
        {
            var expected = ExpectedValue(90f);

            var bioSuit = entities.SpawnEntity("ClothingOuterBioGeneral", testMap.MapCoords);
            var ev = new ArmorExamineEvent(new FormattedMessage());
            entities.EventBus.RaiseLocalEvent(bioSuit, ref ev);
            Assert.That(ev.Msg.ToString(), Does.Contain(expected),
                "The bio suit must show its disease protection in the armor examine");

            AssertProtection("ClothingMaskGasSecurity", SlotFlags.MASK, 50f);
            AssertProtection("ClothingOuterCoatLab", SlotFlags.OUTERCLOTHING, 75f);
            AssertProtection("ClothingUniformJumpsuitColorGrey", SlotFlags.INNERCLOTHING, 10f);
            AssertProtection("ClothingHandsGlovesNitrile", SlotFlags.GLOVES, 70f);

            var combatGloves = entities.SpawnEntity("ClothingHandsGlovesCombat", testMap.MapCoords);
            var combatEv = new ArmorExamineEvent(new FormattedMessage());
            entities.EventBus.RaiseLocalEvent(combatGloves, ref combatEv);
            Assert.Multiple(() =>
            {
                Assert.That(diseases.GetItemDiseaseProtection(combatGloves, SlotFlags.GLOVES), Is.Zero);
                Assert.That(combatEv.Msg.ToString(), Does.Not.Contain("sirius-armor-examine-disease"));
                Assert.That(combatEv.Msg.ToString(), Does.Not.Contain(ExpectedValue(0f)));
                Assert.That(combatEv.Msg.ToString(), Does.Not.Contain(ExpectedValue(20f)));
            });

            var plainHelmet = entities.SpawnEntity("N14ClothingHeadHatHelmetFirefighterHelmet", testMap.MapCoords);
            var noProtection = new ArmorExamineEvent(new FormattedMessage());
            entities.EventBus.RaiseLocalEvent(plainHelmet, ref noProtection);
            Assert.That(noProtection.Msg.ToString(), Does.Not.Contain(expected),
                "Gear without disease protection must not show the extra line");
        });

        await pair.CleanReturnAsync();
    }
}
