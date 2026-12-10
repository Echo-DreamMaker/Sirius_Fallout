// #Sirius Add: core of the Sirius disease mechanic — infection, progression, spread and cures.
using System.Linq;
using Content.Server.Atmos.Components;
using Content.Server.Body.Components;
using Content.Server.Body.Systems;
using Content.Server.Chat.Systems;
using Content.Server.Forensics;
using Content.Server.Humanoid;
using Content.Server._Misfits.Atmos.Components;
using Content.Shared._N14.SuperMutant;
using Content.Server._Sirius.Dirtiness;
using Content.Shared._Sirius.Disease;
using Content.Shared._Sirius.Disease.Components;
using Content.Shared._Sirius.Disease.Effects;
using Content.Shared._Sirius.Dirtiness;
using Content.Shared._Sirius.Wet;
using Content.Shared.Alert;
using Content.Shared.Bed.Sleep;
using Content.Shared.Buckle.Components;
using Content.Shared.Body.Components;
using Content.Shared.Body.Organ;
using Content.Shared.Body.Part;
using Content.Shared.Body.Systems;
using Content.Shared.Chemistry.Components.SolutionManager;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chat;
using Content.Shared.Nutrition.Components;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.CombatMode;
using Content.Shared.Damage;
using Content.Shared.Examine;
using Content.Shared.FixedPoint;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.IdentityManagement;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Maps;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Nutrition.Components;
using Content.Shared.Popups;
using Content.Shared.Rejuvenate;
using Content.Shared.Showers;
using Content.Shared.Speech;
using Content.Shared.Standing;
using Content.Shared.StatusEffect;
using Content.Shared.Stunnable;
using Content.Shared.Weapons.Melee;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server._Sirius.Disease;

/// <summary>
/// #Sirius Add: ticks diseases on carriers, checks environmental sources, spreads viruses,
/// applies symptoms and cures. All disease types are defined in YAML as siriusDisease prototypes.
/// </summary>
public sealed partial class SiriusDiseaseSystem : EntitySystem
{
    /// <summary>#Sirius Add: how often environmental infection sources are rolled.</summary>
    public const float SourceCheckInterval = 5f;

    // #Sirius Add: viruses accumulate 100 abstract ticks; one tick is one disease TickTime.
    public const float VirusDeathTicks = 100f;
    public static readonly float[] VirusStageThresholds = { 0f, 31f, 61f };
    public const float ShowerIgnoreRange = 1.5f;

    // #Sirius Add: viral progression is four times slower than the shared disease clock.
    public const float VirusTickRateDivisor = 4f;

    // #Sirius Change: base disease and virus ticks are 2x slower.
    public const float BaseTickRateDivisor = 2f;

    // #Sirius Add: vaccinations need a five-minute observation window before they immunize.
    public const float VaccinationSeconds = 300f;

    // #Sirius Add: lethal disease damage is poison; lethal virus damage is cellular.
    public const float LethalDamageAmount = 300f;

    // #Sirius Change: base disease/virus source chances halved; character cleanliness influence doubled.
    public const float BaseDiseaseSourceChanceMultiplier = 0.5f;
    public const float CleanlinessChanceInfluencePerDelta = 0.20f;

    // #Sirius Change: infected carriers spread viruses at half their previous airborne chance.
    public const float VirusSpreadChanceMultiplier = 0.5f;

    // #Sirius Add: N14 Fixer pills are called Detoxin; Fixer in blood speeds ordinary recovery 4x.
    public const float DetoxinRecoveryMultiplier = 4f;
    public const string DetoxinReagent = "Fixer";

    // #Sirius Change: radiation sickness needs accumulated radiation; its per-unit chance starts at 10.
    public const float RadiationDiseaseMinRadiation = 10f;

    // #Sirius Change: any hands protection is checked in the gloves slot; combat hands are excluded.
    private const string HandsSlot = "gloves";
    private const float FingerlessHandsProtection = 0.10f;
    private const float NormalHandsProtection = 0.20f;
    private const float LatexHandsProtection = 0.50f;
    private const float MedicalHandsProtection = 0.50f;
    private const float NitrileHandsProtection = 0.70f;

    // #Sirius Add: disease protection from correctly worn clothing. Values are the fraction of
    // the infection chance removed; layers multiply and the combined reduction is capped at 95%.
    public const float FaceCoverProtection = 0.20f;
    public const float GasMaskProtection = 0.50f;
    public const float OuterClothingProtection = 0.20f;
    public const float MedicalCoatProtection = 0.75f;
    public const float InnerClothingProtection = 0.10f;
    public const float MaxClothingProtection = 0.95f;

    // #Sirius Add: inventory slot IDs used for worn-slot protection checks.
    private const string MaskSlot = "mask";
    private const string HeadSlot = "head";
    private const string OuterClothingSlot = "outerClothing";
    private const string InnerClothingSlot = "jumpsuit";

    [Dependency] private readonly IPrototypeManager _proto = default!;
    [Dependency] private readonly IRobustRandom _random = default!;
    [Dependency] private readonly ITileDefinitionManager _tiles = default!;
    [Dependency] private readonly AlertsSystem _alerts = default!;
    [Dependency] private readonly SharedMapSystem _maps = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;
    [Dependency] private readonly SiriusDiseaseEffectsSystem _effects = default!;
    [Dependency] private readonly SiriusDiseaseTransmissionSystem _transmission = default!;
    [Dependency] private readonly ChatSystem _chat = default!;
    [Dependency] private readonly EntityLookupSystem _lookup = default!;
    [Dependency] private readonly InventorySystem _inventory = default!;
    [Dependency] private readonly MobStateSystem _mobState = default!;
    [Dependency] private readonly DamageableSystem _damageable = default!;
    [Dependency] private readonly SharedBodySystem _body = default!;
    [Dependency] private readonly SharedPhysicsSystem _physics = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly SharedSolutionContainerSystem _solutions = default!;
    [Dependency] private readonly BloodstreamSystem _blood = default!;
    [Dependency] private readonly HumanoidAppearanceSystem _humanoid = default!;
    [Dependency] private readonly StandingStateSystem _standing = default!;
    [Dependency] private readonly SharedStunSystem _stun = default!;
    [Dependency] private readonly StatusEffectsSystem _status = default!;
    [Dependency] private readonly HungerSystem _hunger = default!;
    [Dependency] private readonly ThirstSystem _thirst = default!;
    [Dependency] private readonly SharedMeleeWeaponSystem _melee = default!;
    [Dependency] private readonly SharedCombatModeSystem _combat = default!;
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly SiriusWoundInfectionSystem _wounds = default!;
    [Dependency] private readonly SiriusOrganInfectionSystem _organs = default!;

    private readonly List<ProtoId<SiriusDiseasePrototype>> _diseaseIds = new();
    private readonly List<(EntityUid Uid, ProtoId<SiriusDiseasePrototype> Disease, float Chance, float Radius)> _spreads = new();

    public override void Initialize()
    {
        base.Initialize();

        // #Sirius Fix: only characters carry diseases now; animals and AI mobs can still be sources.
        SubscribeLocalEvent<MobStateComponent, MapInitEvent>(OnMobInit);
        SubscribeLocalEvent<SiriusDiseaseCarrierComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<SiriusDiseaseCarrierComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<SiriusDiseaseCarrierComponent, RejuvenateEvent>(OnRejuvenate);
        SubscribeLocalEvent<SiriusDiseaseCarrierComponent, MobStateChangedEvent>(OnMobStateChanged);
    }

    private void OnMobInit(Entity<MobStateComponent> ent, ref MapInitEvent args)
    {
        // #Sirius Fix: О(мобы) носителей → О(персонажи) носителей. NPC, звери, роботы и источники
        // больше не получают carrier/effects, поэтому три UPDATE-а не перебирают их каждый тик.
        if (SiriusDiseaseCharacter.IsEligible(ent.Owner, EntityManager))
        {
            EnsureComp<SiriusDiseaseCarrierComponent>(ent);
            EnsureComp<SiriusDiseaseEffectsComponent>(ent);
        }

        // #Sirius Add: источники всё равно должны помечаться, даже если они не болеют.
        _transmission.TryMakeAnimalCarrier(ent);
    }

    private void OnStartup(Entity<SiriusDiseaseCarrierComponent> ent, ref ComponentStartup args)
    {
        if (ent.Comp.Diseases.Count > 0)
            _alerts.ShowAlert(ent, ent.Comp.DiseaseAlert);
    }

    private void OnExamined(Entity<SiriusDiseaseCarrierComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        // #Sirius Change: examine never names a disease and never reveals severe or wound
        // infection status. Only mild-stage symptoms are noticeable outside the analyzer.
        foreach (var (id, instance) in ent.Comp.Diseases)
        {
            if (instance.Stage != 1 || !_proto.TryIndex(id, out var disease))
                continue;

            var text = disease.ExamineMild;
            if (text is not { } mild || string.IsNullOrEmpty(mild.Id))
                continue;

            args.PushMarkup($"[color=#d38b2a]{Loc.GetString(mild)}[/color]");
        }
    }

    /// <summary>#Sirius Add: admin heal removes every disease and virus without granting immunity.</summary>
    private void OnRejuvenate(Entity<SiriusDiseaseCarrierComponent> ent, ref RejuvenateEvent args)
    {
        ClearAll(ent.Owner, ent.Comp);
    }

    /// <summary>#Sirius Add: death ends every disease and ends any pending vaccination.</summary>
    private void OnMobStateChanged(Entity<SiriusDiseaseCarrierComponent> ent, ref MobStateChangedEvent args)
    {
        if (args.NewMobState != MobState.Dead)
            return;

        ClearAll(ent.Owner, ent.Comp);
    }

    /// <summary>
    /// #Sirius Add: clear all disease state at once. Admin heal and death never grant immunity,
    /// but existing immunities earned earlier in the round are preserved.
    /// </summary>
    public void ClearAll(EntityUid uid, SiriusDiseaseCarrierComponent carrier)
    {
        foreach (var id in carrier.Diseases.Keys.ToList())
            CureDisease(uid, carrier, id, grantImmunity: false, restoreBlood: true);

        CancelVaccinations(uid, carrier);
        _organs.ClearAll(uid, carrier);
        _wounds.ClearAll(uid, carrier);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        _spreads.Clear();
        var query = EntityQueryEnumerator<SiriusDiseaseCarrierComponent>();
        while (query.MoveNext(out var uid, out var carrier))
        {
            ProcessVaccinations(uid, carrier);

            // #Sirius Add: a dead body no longer carries a disease — the death event clears it.
            // Healthy mobs still need source checks — that is how they catch their first disease.
            if (_mobState.IsDead(uid))
                continue;

            // #Sirius Add: food stays in memory longer than one source check so folk cures
            // can see the meal even if the environment roll already cleared the short list.
            if (carrier.FoodMemorySeconds > 0f)
            {
                carrier.FoodMemorySeconds = MathF.Max(0f, carrier.FoodMemorySeconds - frameTime);
                if (carrier.FoodMemorySeconds == 0f)
                    carrier.RecentlyEatenFoods.Clear();
            }

            // #Sirius Add: an ointment treatment only counts for a short window after application.
            if (carrier.OintmentMemorySeconds > 0f)
                carrier.OintmentMemorySeconds = MathF.Max(0f, carrier.OintmentMemorySeconds - frameTime);

            carrier.EnvironmentAccumulator += frameTime;
            if (carrier.EnvironmentAccumulator >= SourceCheckInterval)
            {
                // #Sirius Add: drift is dropped instead of rolled over, like in the other Sirius systems.
                carrier.EnvironmentAccumulator = 0f;
                CheckSources(uid, carrier);
            }

            if (carrier.Diseases.Count == 0)
                continue;

            _diseaseIds.Clear();
            _diseaseIds.AddRange(carrier.Diseases.Keys);

            foreach (var id in _diseaseIds)
            {
                if (_mobState.IsDead(uid))
                    break;
                if (!_proto.TryIndex(id, out var disease))
                    continue;
                if (!carrier.Diseases.TryGetValue(id, out var instance))
                    continue;

                var isVirus = disease.Category == SiriusDiseaseCategory.Virus;
                var multiplier = GetSuppressorMultiplier(uid, disease);
                // #Sirius Add: Detoxin speeds ordinary time-based recovery without accelerating viruses toward lethal progression.
                if (!isVirus && GetReagentAmount(uid, DetoxinReagent) > 0f)
                    multiplier *= DetoxinRecoveryMultiplier;

                // #Sirius Change: any bed doubles ordinary recovery while a living patient is lying down.
                if (!isVirus && IsLyingOnAnyBed(uid))
                    multiplier *= 2f;

                // #Sirius Add: some viruses advance faster than the global tick clock, but every
                // virus is four times slower than diseases after the global balance pass.
                // #Sirius Change: base ticks slowed by 2x for diseases and viruses.
                var scaledTime = frameTime * multiplier * disease.TickRateMultiplier / BaseTickRateDivisor;
                if (isVirus)
                    scaledTime /= VirusTickRateDivisor;

                var ticks = instance.TickAccumulator + scaledTime;
                var ticked = ticks >= disease.TickTime;
                instance.TickAccumulator = ticked ? 0f : ticks;

                var previousStage = instance.Stage;
                if (isVirus)
                {
                    // #Sirius Add: viruses count abstract ticks, not seconds. One tick is one TickTime.
                    instance.Elapsed += scaledTime / MathF.Max(0.01f, disease.TickTime);
                    instance.Stage = GetVirusStage(instance.Elapsed);
                }
                else
                {
                    instance.Elapsed += scaledTime;
                    instance.Stage = GetStage(disease, instance.Elapsed);
                }

                if (instance.Stage != previousStage)
                {
                    // #Sirius Fix: the instance is a struct, so staged effects must see the new
                    // stage through the carrier dictionary, not the stale copy in the loop.
                    carrier.Diseases[id] = instance;
                    _effects.OnStageChanged(uid);
                }

                var targetPart = ResolveTarget(uid, disease, ref instance);
                if (targetPart == null && disease.Category is SiriusDiseaseCategory.Infection
                    or SiriusDiseaseCategory.OrganDisease)
                {
                    // #Sirius Add: a removed organ or severed limb takes its disease with it.
                    CureDisease(uid, carrier, id, grantImmunity: false);
                    continue;
                }

                var args = new SiriusDiseaseEffectArgs(uid, targetPart, disease, instance, EntityManager);

                // #Sirius Add: viruses are checked every frame so a completed folk cure acts at once.
                if ((ticked || isVirus) && CheckCure(uid, carrier, disease, instance, args))
                {
                    CureDisease(uid, carrier, id);
                    continue;
                }

                // #Sirius Add: cure is checked before death, so a last-second remedy saves the character.
                if (isVirus && instance.Elapsed >= disease.VirusDeathTicks)
                {
                    carrier.Diseases[id] = instance;

                    var lethalMutation = disease.Effects.OfType<SiriusDiseaseSpeciesMutationEffect>()
                        .FirstOrDefault(effect => effect.InsteadOfDeath);
                    var mutationChance = lethalMutation == null
                        ? 0f
                        : Math.Clamp(lethalMutation.Probability, 0f, 1f);

                    if (lethalMutation == null
                        || !_random.Prob(mutationChance)
                        || !TrySpeciesMutation(uid, disease, lethalMutation))
                    {
                        Kill(uid, isVirus: true);
                    }

                    break;
                }

                if (ticked)
                {
                    ApplyEffects(disease, instance, args);

                    // #Sirius Fix: an effect may cure the disease mid-tick (species mutation).
                    // Do not write the stale instance back and resurrect it.
                    if (!carrier.Diseases.ContainsKey(id))
                        continue;

                    if (isVirus)
                        _spreads.Add((uid, id, disease.SpreadChance, disease.SpreadRadius));

                    if (disease.Category == SiriusDiseaseCategory.Infection && disease.PartSpreadChance > 0f)
                        TrySpreadToPart(uid, disease, ref instance);
                }

                carrier.Diseases[id] = instance;
            }

        }

        // #Sirius Add: spread happens after the carrier query so EnsureComp cannot mutate it mid-iteration.
        foreach (var (uid, id, chance, radius) in _spreads)
        {
            if (!_mobState.IsDead(uid))
                SpreadVirus(uid, id, chance, radius);
        }
    }

    /// <summary>#Sirius Add: stage index from ascending thresholds. Extracted for unit tests.</summary>
    public static int GetStage(IReadOnlyList<float> stages, float elapsed)
    {
        // #Sirius Add: stages[i] is the moment stage i begins, so stage 0 starts at 0 seconds.
        var stage = 0;
        for (var i = 0; i < stages.Count; i++)
        {
            if (elapsed >= stages[i])
                stage = i;
        }

        return stage;
    }

    public static int GetStage(SiriusDiseasePrototype disease, float elapsed) => GetStage(disease.Stages, elapsed);

    /// <summary>
    /// #Sirius Add: virus stage from accumulated ticks. 0–30 incubation, 31–60 mild, 61+ severe.
    /// </summary>
    public static int GetVirusStage(float ticks) => GetStage(VirusStageThresholds, ticks);

    /// <summary>#Sirius Change: incubation has no debuffs; mild applies half; severe applies full.</summary>
    public static bool IsMildDebuffStage(SiriusDiseasePrototype disease, int stage)
    {
        return disease.Stages.Count >= 3 && stage == 1;
    }

    public static float GetDebuffScale(SiriusDiseasePrototype disease, int stage)
    {
        if (disease.Stages.Count <= 1)
            return 1f;
        if (stage <= 0)
            return 0f;
        if (IsMildDebuffStage(disease, stage))
            return 0.5f;
        return 1f;
    }

    public static int ScaleDebuffInt(SiriusDiseasePrototype disease, int stage, int amount)
    {
        if (amount == 0)
            return 0;

        var scale = GetDebuffScale(disease, stage);
        if (scale <= 0f)
            return 0;
        if (scale >= 1f)
            return amount;

        var scaled = (int) Math.Ceiling(Math.Abs(amount) * scale);
        return Math.Sign(amount) * scaled;
    }

    public static float ScaleDebuffFloat(SiriusDiseasePrototype disease, int stage, float amount, float neutral = 0f)
    {
        var scale = GetDebuffScale(disease, stage);
        if (scale <= 0f)
            return neutral;
        if (scale >= 1f)
            return amount;

        return neutral + (amount - neutral) * scale;
    }

    /// <summary>#Sirius Change: character cleanliness scales disease/virus catch chances. Doubled influence.</summary>
    public static float GetCleanlinessChanceMultiplier(SiriusDirtyState state)
    {
        var delta = SiriusWoundInfectionSystem.DirtinessDelta(state);
        return Math.Clamp(1f + delta * CleanlinessChanceInfluencePerDelta, 0.25f, 2.0f);
    }

    private float GetCleanlinessChanceMultiplier(EntityUid uid)
    {
        var state = TryComp(uid, out SiriusDirtyComponent? dirty)
            ? dirty.State
            : SiriusDirtyState.SlightlySmelly;
        return GetCleanlinessChanceMultiplier(state);
    }

    /// <summary>
    /// #Sirius Change: clean and dirty water chances are separate; showers never spread viruses.
    /// Extracted for tests so the halved 0.5%/1.5% numbers are guarded without a physics fixture.
    /// </summary>
    public static float GetWaterChance(
        float baseChance,
        float dirtyChance,
        float wetChance,
        bool ignoreShowers,
        bool inWater,
        bool dirty,
        bool wet,
        bool shower)
    {
        if (shower && ignoreShowers)
            return 0f;
        if (inWater)
            return dirty && dirtyChance > 0f ? dirtyChance : baseChance;

        return wet ? wetChance : 0f;
    }

    /// <summary>
    /// #Sirius Change: full analysis of every active disease — viruses, infections, organ
    /// diseases and ordinary illnesses all report their name, stage, progression, description
    /// and known treatments. Disease statuses are whole-body and ignore the selected limb.
    /// </summary>
    public List<string> GetAnalyzerLines(EntityUid uid, EntityUid? selectedPart)
    {
        var lines = new List<string>();
        if (!TryComp(uid, out SiriusDiseaseCarrierComponent? carrier))
            return lines;

        foreach (var (id, instance) in carrier.Diseases.OrderByDescending(pair => pair.Value.Stage))
        {
            if (!_proto.TryIndex(id, out var disease))
                continue;

            var stage = disease.Category == SiriusDiseaseCategory.Virus
                ? instance.Stage switch
                {
                    0 => Loc.GetString("sirius-virus-stage-incubation"),
                    1 => Loc.GetString("sirius-virus-stage-mild"),
                    _ => Loc.GetString("sirius-virus-stage-severe"),
                }
                : Loc.GetString("sirius-disease-stage-generic",
                    ("stage", instance.Stage + 1),
                    ("total", Math.Max(1, disease.Stages.Count)));

            var progress = disease.Category == SiriusDiseaseCategory.Virus
                ? Loc.GetString("sirius-disease-progress-virus",
                    ("ticks", MathF.Floor(instance.Elapsed)),
                    ("death", disease.VirusDeathTicks))
                : Loc.GetString("sirius-disease-progress-time",
                    ("seconds", MathF.Floor(instance.Elapsed)));

            var cures = disease.Cures.Count == 0
                ? Loc.GetString("sirius-disease-analyzer-no-cure")
                : string.Join(", ", disease.Cures.Select(GetCureLabel));

            lines.Add(Loc.GetString("sirius-disease-analyzer-line",
                ("category", Loc.GetString(GetCategoryLocId(disease.Category))),
                ("disease", Loc.GetString(disease.Name)),
                ("stage", stage),
                ("progress", progress),
                ("description", Loc.GetString(disease.Description)),
                ("cures", cures)));
        }

        return lines;
    }

    private static string GetCategoryLocId(SiriusDiseaseCategory category) => category switch
    {
        SiriusDiseaseCategory.Virus => "sirius-disease-category-virus",
        SiriusDiseaseCategory.Infection => "sirius-disease-category-infection",
        SiriusDiseaseCategory.OrganDisease => "sirius-disease-category-organ",
        _ => "sirius-disease-category-disease",
    };

    // #Sirius Fix: Loc is an instance member of EntitySystem, so cure labels must be built here.
    private string GetCureLabel(SiriusDiseaseCure cure) => cure switch
    {
        // #Sirius Change: a rolled course is shown as a range so the analyzer does not
        // advertise the unused MaxDuration of a random-duration disease.
        SiriusTimeCure time when time.Durations.Count > 0 => Loc.GetString("sirius-cure-time-random",
            ("min", MathF.Round(time.Durations.Min())),
            ("max", MathF.Round(time.Durations.Max()))),
        SiriusTimeCure time => Loc.GetString("sirius-cure-time",
            ("seconds", MathF.Round(time.MaxDuration))),
        SiriusReagentCure reagent => Loc.GetString("sirius-cure-reagent",
            ("reagent", reagent.Reagent),
            ("amount", MathF.Round(reagent.MinAmount))),
        SiriusHomeRemedyCure => Loc.GetString("sirius-cure-home"),
        SiriusLowBloodCure low => Loc.GetString("sirius-cure-low-blood", ("fraction", low.MaxFraction)),
        SiriusNoRadiationCure => Loc.GetString("sirius-cure-no-radiation"),
        SiriusWashedCure washed => Loc.GetString("sirius-cure-washed",
            ("cleanliness", MathF.Round(washed.MinCleanliness))),
        SiriusOintmentCure => Loc.GetString("sirius-cure-ointment"),
        SiriusShowerCure => Loc.GetString("sirius-cure-shower"),
        _ => Loc.GetString("sirius-cure-unknown"),
    };

    /// <summary>
    /// #Sirius Add: diseases kill with poison and viruses with cellular damage. The amount is
    /// deliberately modest so normal death thresholds and damage modifiers still apply.
    /// </summary>
    public static DamageSpecifier GetLethalDamage(bool isVirus)
    {
        var damage = new DamageSpecifier();
        damage.DamageDict[isVirus ? "Cellular" : "Poison"] = LethalDamageAmount;
        return damage;
    }

    private void Kill(EntityUid uid, bool isVirus)
    {
        _damageable.TryChangeDamage(uid, GetLethalDamage(isVirus), interruptsDoAfters: false, canSever: false);
    }

    /// <summary>#Sirius Add: roll a disease with a chance, respecting immunity and worn clothing.</summary>
    public bool TryInfect(
        EntityUid target,
        ProtoId<SiriusDiseasePrototype> diseaseId,
        float chance,
        EntityUid? targetPart = null,
        bool airborneVirus = false)
    {
        if (!TryComp(target, out SiriusDiseaseCarrierComponent? carrier))
            return false;
        // #Sirius Fix: вторая линия защиты — даже существующий carrier не должен болеть, если
        // это AI/NPC, животное-источник или негуманоид.
        if (!SiriusDiseaseCharacter.IsEligible(target, EntityManager))
            return false;
        if (carrier.Diseases.ContainsKey(diseaseId) || carrier.Immunities.Contains(diseaseId))
            return false;
        if (!_proto.TryIndex(diseaseId, out var disease))
            return false;
        // #Sirius Change: supermutants and nightkin no longer catch Disease/OrganDisease.
        if (IsImmuneToCategory(target, disease.Category))
            return false;
        if (chance <= 0f)
            return false;

        // #Sirius Change: base disease/virus catch chances halved, cleanliness influence doubled.
        var guaranteed = chance >= 1f;
        var state = TryComp(target, out SiriusDirtyComponent? dirty)
            ? dirty.State
            : SiriusDirtyState.SlightlySmelly;

        if (guaranteed)
        {
            if (!airborneVirus)
                return AddDiseaseInternal(target, carrier, disease, targetPart);

            // Original output was certain; infected airborne carriers now have half that chance.
            chance = VirusSpreadChanceMultiplier;
        }
        else
        {
            chance *= BaseDiseaseSourceChanceMultiplier * GetCleanlinessChanceMultiplier(state);

            // #Sirius Add: correctly worn clothing filters the airborne/contact route. A chance of
            // exactly 1 is a scripted/admin guarantee and stays untouched (tests rely on it).
            chance *= 1f - GetClothingProtection(target);

            if (airborneVirus)
                chance *= VirusSpreadChanceMultiplier;
        }

        if (chance < 1f && !_random.Prob(Math.Clamp(chance, 0f, 1f)))
            return false;

        return AddDiseaseInternal(target, carrier, disease, targetPart);
    }

    /// <summary>#Sirius Add: add a disease directly, bypassing the chance roll and clothing (admin, tests).</summary>
    public bool AddDisease(EntityUid target, ProtoId<SiriusDiseasePrototype> diseaseId, EntityUid? targetPart = null)
    {
        // #Sirius Fix: запрещаем прямое заражение NPC/животных до EnsureComp, иначе любые
        // administrators/tests снова создадут carrier у моба, который не должен болеть.
        if (!SiriusDiseaseCharacter.IsEligible(target, EntityManager))
            return false;
        if (!_proto.TryIndex(diseaseId, out var disease))
            return false;

        var carrier = EnsureComp<SiriusDiseaseCarrierComponent>(target);
        return AddDiseaseInternal(target, carrier, disease, targetPart);
    }

    private bool AddDiseaseInternal(
        EntityUid target,
        SiriusDiseaseCarrierComponent carrier,
        SiriusDiseasePrototype disease,
        EntityUid? targetPart)
    {
        if (carrier.Diseases.ContainsKey(disease.ID))
            return false;
        // #Sirius Change: supermutants and nightkin no longer catch Disease/OrganDisease.
        if (IsImmuneToCategory(target, disease.Category))
            return false;

        var slot = ResolveTargetSlot(disease, target, targetPart);
        var instance = new SiriusDiseaseInstance(0f, 0, slot);

        // #Sirius Change: roll one duration per infection instead of spawning a duplicate
        // disease prototype for every possible course.
        foreach (var timeCure in disease.Cures.OfType<SiriusTimeCure>())
        {
            if (timeCure.Durations.Count == 0)
                continue;

            instance.TimeCureDuration = _random.Pick(timeCure.Durations);
            break;
        }

        carrier.Diseases[disease.ID] = instance;
        _alerts.ShowAlert(target, carrier.DiseaseAlert);
        _effects.OnDiseaseAdded(target, disease.ID);

        _popup.PopupEntity(
            Loc.GetString("sirius-disease-contracted", ("disease", Loc.GetString(disease.Name))),
            target,
            target);

        return true;
    }

    /// <summary>#Sirius Add: remove a disease. Recovery grants immunity; losing an organ does not.</summary>
    public void CureDisease(
        EntityUid uid,
        SiriusDiseaseCarrierComponent carrier,
        ProtoId<SiriusDiseasePrototype> diseaseId,
        bool grantImmunity = true,
        bool restoreBlood = true)
    {
        if (!carrier.Diseases.Remove(diseaseId))
            return;

        _proto.TryIndex(diseaseId, out var cured);

        // #Sirius Add: recovery restores normal blood; becoming a super mutant keeps it mutated.
        if (restoreBlood && cured != null)
        {
            foreach (var mutation in cured.Effects.OfType<SiriusDiseaseBloodMutationEffect>())
            {
                if (mutation.RestoreOnCure)
                    _blood.ChangeBloodReagent(uid, mutation.RestoreReagent);
            }
        }

        _effects.OnDiseaseRemoved(uid, diseaseId);
        carrier.ExposureSeconds.Remove(diseaseId);

        // #Sirius Change: ordinary recovery immunizes against a disease for the round. Viruses
        // leave without immunity after alternative treatment — only vaccines and vaccinations
        // grant a full viral immunity.
        if (grantImmunity && cured != null && cured.Category != SiriusDiseaseCategory.Virus)
            carrier.Immunities.Add(diseaseId);

        if (cured != null)
        {
            _popup.PopupEntity(
                Loc.GetString("sirius-disease-cured", ("disease", Loc.GetString(cured.Name))),
                uid,
                uid);
        }

        if (carrier.Diseases.Count == 0)
            _alerts.ClearAlert(uid, carrier.DiseaseAlert);

    }

    /// <summary>#Sirius Add: a vaccine grants full viral immunity and cures an active case.</summary>
    public void Vaccinate(EntityUid uid, ProtoId<SiriusDiseasePrototype> diseaseId)
    {
        // #Sirius Fix: вакцины и прививки тоже только для персонажей.
        if (!SiriusDiseaseCharacter.IsEligible(uid, EntityManager))
            return;

        var carrier = EnsureComp<SiriusDiseaseCarrierComponent>(uid);
        carrier.Immunities.Add(diseaseId);
        if (carrier.Diseases.ContainsKey(diseaseId))
            CureDisease(uid, carrier, diseaseId, grantImmunity: false);
    }

    /// <summary>
    /// #Sirius Add: start a prophylactic vaccination. It does nothing if the character is
    /// already infected or immune; immunity is only awarded when the timer expires cleanly.
    /// </summary>
    public bool StartVaccination(EntityUid uid, ProtoId<SiriusDiseasePrototype> diseaseId, string statusKey)
    {
        if (!SiriusDiseaseCharacter.IsEligible(uid, EntityManager))
            return false;
        if (!_proto.TryIndex(diseaseId, out var disease) || disease.Category != SiriusDiseaseCategory.Virus)
            return false;

        var carrier = EnsureComp<SiriusDiseaseCarrierComponent>(uid);
        if (carrier.Diseases.ContainsKey(diseaseId) || carrier.Immunities.Contains(diseaseId)
                                                  || carrier.Vaccinations.ContainsKey(statusKey))
            return false;

        if (!_status.TryAddStatusEffect(uid, statusKey,
                TimeSpan.FromSeconds(VaccinationSeconds), refresh: true))
            return false;

        carrier.Vaccinations[statusKey] =
            new SiriusVaccinationState(diseaseId, _timing.CurTime + TimeSpan.FromSeconds(VaccinationSeconds));

        _popup.PopupEntity(
            Loc.GetString("sirius-disease-vaccination-started", ("disease", Loc.GetString(disease.Name))),
            uid,
            uid);
        return true;
    }

    /// <summary>#Sirius Add: remove pending vaccinations without granting immunity.</summary>
    public void CancelVaccinations(EntityUid uid, SiriusDiseaseCarrierComponent carrier)
    {
        foreach (var key in carrier.Vaccinations.Keys)
            _status.TryRemoveStatusEffect(uid, key);

        carrier.Vaccinations.Clear();
    }

    private void ProcessVaccinations(EntityUid uid, SiriusDiseaseCarrierComponent carrier)
    {
        if (carrier.Vaccinations.Count == 0)
            return;

        var now = _timing.CurTime;
        foreach (var (key, state) in carrier.Vaccinations.ToList())
        {
            if (now < state.ExpiresAt)
                continue;

            carrier.Vaccinations.Remove(key);
            if (!carrier.Diseases.ContainsKey(state.Disease) && _proto.TryIndex(state.Disease, out var disease))
            {
                carrier.Immunities.Add(state.Disease);
                _popup.PopupEntity(
                    Loc.GetString("sirius-disease-vaccination-ready", ("disease", Loc.GetString(disease.Name))),
                    uid,
                    uid);
            }

        }
    }

    private void ApplyEffects(
        SiriusDiseasePrototype disease,
        SiriusDiseaseInstance instance,
        SiriusDiseaseEffectArgs args)
    {
        foreach (var effect in disease.Effects)
        {
            if (effect.Stages.Count > 0 && !effect.Stages.Contains(instance.Stage))
                continue;
            if (disease.Stages.Count > 1 && instance.Stage <= 0 && effect.Stages.Count == 0
                && !IsNonDebuffEffect(effect))
                continue;
            if (effect is SiriusDiseaseSpeciesMutationEffect { InsteadOfDeath: true })
                continue;
            if (!_random.Prob(effect.Probability))
                continue;

            var scale = SiriusDiseaseSystem.GetDebuffScale(disease, instance.Stage);

            // #Sirius Add: chat emotes and cough fits are server-only.
            if (effect is SiriusDiseaseEmoteEffect emote)
                _chat.TryEmoteWithChat(args.Target, emote.EmoteId, forceEmote: true);
            else if (effect is SiriusDiseaseCoughEffect cough)
            {
                _chat.TryEmoteWithChat(args.Target, cough.EmoteId, forceEmote: true);
                _stun.TryStun(args.Target, TimeSpan.FromSeconds(cough.StunDuration * scale), refresh: true);
            }
            else if (effect is SiriusDiseaseRageStrikeEffect strike)
                TryRageStrike(args.Target, strike);
            else if (effect is SiriusDiseaseBloodMutationEffect bloodMutation)
                _blood.ChangeBloodReagent(args.Target, bloodMutation.Reagent);
            else if (effect is SiriusDiseaseSpeciesMutationEffect speciesMutation)
                TrySpeciesMutation(args.Target, disease, speciesMutation);
            else if (effect is SiriusDiseaseFurrySpeechEffect furrySpeech)
            {
                // #Sirius Add: involuntary phrases go through the normal speech pipeline, so
                // the virus accent, voice and synthesised sound all apply to them as well.
                if (furrySpeech.Phrases.Count > 0)
                    _chat.TrySendInGameICMessage(args.Target, Loc.GetString(_random.Pick(furrySpeech.Phrases)),
                        InGameICChatType.Speak, hideChat: false, checkRadioPrefix: false);
            }
            else if (effect is SiriusDiseaseDamageEffect damageEffect)
            {
                // #Sirius Change: mild phase applies half debuff damage.
                var spec = new DamageSpecifier();
                foreach (var (type, amount) in damageEffect.Damage)
                    spec.DamageDict[type] = amount * scale;

                var damageTarget = damageEffect.TargetOnly && args.TargetPart is { } part
                    ? part
                    : args.Target;
                _damageable.TryChangeDamage(damageTarget, spec, interruptsDoAfters: false, canSever: false);
            }
            else if (effect is SiriusDiseaseNutritionEffect nutrition)
            {
                if (nutrition.Kind == SiriusNutritionKind.Hunger)
                {
                    _hunger.ModifyHunger(args.Target, nutrition.Amount * scale);
                }
                else if (TryComp(args.Target, out ThirstComponent? thirst))
                {
                    _thirst.ModifyThirst(args.Target, thirst, nutrition.Amount * scale);
                }
            }
            else if (effect is SiriusDiseaseStatusEffectEffect status)
            {
                _status.TryAddStatusEffect(
                    args.Target,
                    status.Key,
                    TimeSpan.FromSeconds(status.Duration * scale),
                    status.Refresh);
            }
            else
                effect.Effect(args);
        }
    }

    // #Sirius Change: non-debuff flavor/transmission effects may apply in incubation if explicitly unstaged.
    private static bool IsNonDebuffEffect(SiriusDiseaseEffect effect)
    {
        return effect is SiriusDiseasePopupEffect
            or SiriusDiseaseEmoteEffect
            or SiriusDiseaseCoughEffect
            or SiriusDiseaseBloodMutationEffect
            or SiriusDiseaseSpeciesMutationEffect
            or SiriusDiseaseFurrySpeechEffect
            or SiriusDiseaseFurryMarkingEffect
            or SiriusDiseaseContactSpreadEffect
            or SiriusDiseaseMeleeSpreadEffect
            or SiriusDiseaseRageStrikeEffect;
    }

    /// <summary>
    /// #Sirius Add: rabies victims sometimes lash out at a random living target in melee range.
    /// The real melee attack path is used, so damage, modifiers and hit events stay consistent.
    /// </summary>
    private void TryRageStrike(EntityUid uid, SiriusDiseaseRageStrikeEffect effect)
    {
        if (!_melee.TryGetWeapon(uid, out var weapon, out var melee))
            return;

        var radius = MathF.Min(effect.Radius, melee.Range);
        var candidates = _lookup.GetEntitiesInRange(uid, radius)
            .Where(target => target != uid && _mobState.IsAlive(target))
            .ToList();
        if (candidates.Count == 0)
            return;

        // #Sirius Fix: a rabies fit is involuntary, so it must work without the player having
        // toggled combat mode. Restore the previous mode after the swing.
        var wasInCombat = _combat.IsInCombatMode(uid);
        if (!wasInCombat)
        {
            EnsureComp<CombatModeComponent>(uid);
            _combat.SetInCombatMode(uid, true);
        }

        try
        {
            _melee.AttemptLightAttack(uid, weapon, melee, _random.Pick(candidates));
        }
        finally
        {
            if (!wasInCombat)
                _combat.SetInCombatMode(uid, false);
        }
    }

    /// <summary>
    /// #Sirius Add: replace a carrier's species instead of killing them. The virus leaves;
    /// individual effects decide whether recovery grants immunity.
    /// </summary>
    private bool TrySpeciesMutation(
        EntityUid uid,
        SiriusDiseasePrototype disease,
        SiriusDiseaseSpeciesMutationEffect effect)
    {
        if (!_mobState.IsAlive(uid)
            || !_proto.HasIndex<SpeciesPrototype>(effect.Species)
            || !TryComp<HumanoidAppearanceComponent>(uid, out var appearance))
        {
            return false;
        }

        var alreadyMutated = appearance.Species.Id == effect.Species;
        if (!alreadyMutated)
            _humanoid.SetSpecies(uid, effect.Species);

        if (effect.Species == "SuperMutant")
            EnsureComp<SuperMutantComponent>(uid);

        var selfKey = effect.Species == "SuperMutant"
            ? "sirius-disease-evolution-transform-self"
            : "sirius-disease-furry-transform-self";
        var othersKey = effect.Species == "SuperMutant"
            ? "sirius-disease-evolution-transform-others"
            : "sirius-disease-furry-transform-others";

        _popup.PopupEntity(Loc.GetString(selfKey), uid, uid, PopupType.LargeCaution);
        _popup.PopupEntity(
            Loc.GetString(othersKey, ("target", Identity.Name(uid, EntityManager))),
            uid,
            Filter.PvsExcept(uid),
            true,
            PopupType.LargeCaution);

        if (!TryComp(uid, out SiriusDiseaseCarrierComponent? carrier))
            return false;

        CureDisease(
            uid,
            carrier,
            disease.ID,
            grantImmunity: effect.GrantImmunity,
            restoreBlood: false);
        if (effect.GrantImmunity)
            carrier.Immunities.Add(disease.ID);

        // The Furry cure path restores old speech; restore Vulpkanin's own voice after it.
        if (effect.Species == "Vulpkanin" && TryComp(uid, out SpeechComponent? speech))
        {
            speech.SpeechVerb = "Vulpkanin";
            speech.SpeechSounds = "Vulpkanin";
        }

        return true;
    }

    private bool CheckCure(
        EntityUid uid,
        SiriusDiseaseCarrierComponent carrier,
        SiriusDiseasePrototype disease,
        SiriusDiseaseInstance instance,
        SiriusDiseaseEffectArgs args)
    {
        foreach (var cure in disease.Cures)
        {
            if (cure.Stages.Count > 0 && !cure.Stages.Contains(instance.Stage))
                continue;

            // #Sirius Add: reagent checks need the server-only BloodstreamComponent.
            if (cure is SiriusReagentCure reagent)
            {
                if (GetReagentAmount(uid, reagent.Reagent) >= reagent.MinAmount)
                    return true;
                continue;
            }

            // #Sirius Add: bed rest, hydration and soup/broth are the folk cure.
            if (cure is SiriusHomeRemedyCure home && HasAllHomeRemedy(uid, carrier, home))
                return true;

            // #Sirius Add: soap restores cleanliness and washes away skin-borne viruses.
            if (cure is SiriusWashedCure washed && HasWashedCure(uid, washed))
                return true;

            // #Sirius Add: topical ointments and a plain shower are alternative virus cures.
            if (cure is SiriusOintmentCure && carrier.OintmentMemorySeconds > 0f)
                return true;
            if (cure is SiriusShowerCure shower && HasShowerCure(uid, shower))
                return true;

            // #Sirius Add: draining almost all blood starves the engineered virus.
            if (cure is SiriusLowBloodCure lowBlood
                && HasComp<BloodstreamComponent>(uid)
                && _blood.GetBloodLevelPercentage(uid) < lowBlood.MaxFraction)
            {
                return true;
            }

            if (cure.Cure(args))
                return true;
        }

        return false;
    }

    private float GetSuppressorMultiplier(EntityUid uid, SiriusDiseasePrototype disease)
    {
        var multiplier = 1f;
        foreach (var suppressor in disease.Suppressors)
        {
            if (GetReagentAmount(uid, suppressor.Reagent) >= suppressor.MinAmount)
                multiplier = MathF.Min(multiplier, suppressor.Multiplier);
        }

        if (TryComp(uid, out SiriusDiseaseCarrierComponent? carrier))
        {
            foreach (var home in disease.HomeRemedySuppressors)
            {
                if (HasAnyHomeRemedy(uid, carrier, home))
                    multiplier = MathF.Min(multiplier, home.Multiplier);
            }
        }

        return Math.Clamp(multiplier, 0.01f, 1f);
    }

    private bool HasAllHomeRemedy(EntityUid uid, SiriusDiseaseCarrierComponent carrier, SiriusHomeRemedyCure cure)
    {
        if (cure.RequireRest && !IsResting(uid, carrier))
            return false;
        if (cure.MinThirst > 0f && !IsHydrated(uid, cure.MinThirst))
            return false;
        if (cure.RequireAnyFood && carrier.RecentlyEatenFoods.Count == 0)
            return false;
        if (cure.Foods.Count > 0 && !carrier.RecentlyEatenFoods.Overlaps(cure.Foods))
            return false;

        return true;
    }

    private bool HasShowerCure(EntityUid uid, SiriusShowerCure cure)
    {
        // #Sirius Add: a running shower is a light rinse; soap is tracked by its own status.
        if (!IsInActiveShower(uid))
            return false;
        if (!cure.RequireNoSoap)
            return true;

        return !_status.HasStatusEffect(uid, SiriusDirtySystem.WashedKey)
               && !HasComp<SiriusWashedComponent>(uid);
    }

    private bool HasWashedCure(EntityUid uid, SiriusWashedCure cure)
    {
        // #Sirius Add: the washed status comes from soap, never from plain water or a shower.
        return TryComp<SiriusDirtyComponent>(uid, out var dirt)
               && dirt.Cleanliness >= cure.MinCleanliness
               && _status.HasStatusEffect(uid, SiriusDirtySystem.WashedKey)
               && HasComp<SiriusWashedComponent>(uid);
    }

    private bool HasAnyHomeRemedy(
        EntityUid uid,
        SiriusDiseaseCarrierComponent carrier,
        SiriusHomeRemedySuppressor suppressor)
    {
        if (suppressor.CheckRest && IsResting(uid, carrier))
            return true;
        if (suppressor.MinThirst > 0f && IsHydrated(uid, suppressor.MinThirst))
            return true;
        if (suppressor.Foods.Count > 0 && carrier.RecentlyEatenFoods.Overlaps(suppressor.Foods))
            return true;

        return false;
    }

    /// <summary>#Sirius Add: any down strap bed counts while a living patient is lying down.</summary>
    private bool IsLyingOnAnyBed(EntityUid uid)
    {
        if (_mobState.IsDead(uid) || !_standing.IsDown(uid))
            return false;
        if (!TryComp<BuckleComponent>(uid, out var buckle) || buckle.BuckledTo is not { } strap)
            return false;
        if (!TryComp<StrapComponent>(strap, out var strapComponent))
            return false;

        return strapComponent.Position == StrapPosition.Down;
    }

    private bool IsResting(EntityUid uid, SiriusDiseaseCarrierComponent carrier)
    {
        // #Sirius Add: sleeping counts; lying down on a buckled bed counts as bed rest too.
        if (HasComp<SleepingComponent>(uid))
            return true;
        if (carrier.BuckledTo is not { } strap || !HasComp<StrapComponent>(strap))
            return false;

        return _standing.IsDown(uid);
    }

    private bool IsHydrated(EntityUid uid, float minThirst)
    {
        return TryComp<ThirstComponent>(uid, out var thirst) && thirst.CurrentThirst >= minThirst;
    }

    private float GetReagentAmount(EntityUid uid, string reagent)
    {
        if (!TryComp<BloodstreamComponent>(uid, out var blood))
            return 0f;
        if (!_solutions.ResolveSolution(uid, blood.ChemicalSolutionName, ref blood.ChemicalSolution, out var solution))
            return 0f;

        return solution.GetTotalPrototypeQuantity(reagent).Float();
    }

    private void CheckSources(EntityUid uid, SiriusDiseaseCarrierComponent carrier)
    {
        // #Sirius Add: wetness and water contact are shared by every source check.
        if (_status.HasStatusEffect(uid, SiriusDirtySystem.WetKey))
            carrier.WetSeconds += SourceCheckInterval;
        else
            carrier.WetSeconds = 0f;

        var (inWater, dirtyWater) = GetWaterContact(uid);
        var wet = _status.HasStatusEffect(uid, SiriusDirtySystem.WetKey);
        var shower = IsInActiveShower(uid);
        var cleanlinessMultiplier = GetCleanlinessChanceMultiplier(uid);
        // #Sirius Add: correctly worn clothing filters every passive environmental source.
        var protection = 1f - GetClothingProtection(uid);

        foreach (var disease in _proto.EnumeratePrototypes<SiriusDiseasePrototype>())
        {
            if (disease.Sources.Count == 0)
                continue;
            if (carrier.Diseases.ContainsKey(disease.ID) || carrier.Immunities.Contains(disease.ID))
                continue;

            foreach (var source in disease.Sources)
            {
                switch (source)
                {
                    case SiriusWetSource wetSource:
                        if (carrier.WetSeconds >= wetSource.MinSeconds
                            && _random.Prob(source.Chance * BaseDiseaseSourceChanceMultiplier * cleanlinessMultiplier * protection))
                            AddDisease(uid, disease.ID);
                        break;

                    case SiriusWaterSource waterSource:
                        var chance = GetWaterChance(
                            waterSource.BaseChance,
                            waterSource.DirtyChance,
                            waterSource.WetChance,
                            waterSource.IgnoreShowers,
                            inWater,
                            dirtyWater,
                            wet,
                            shower);

                        // #Sirius Add: legacy carrier modifier only applies when a disease is named.
                        if (!string.IsNullOrEmpty(waterSource.CarrierDisease)
                            && waterSource.CarrierChance > 0f
                            && carrier.Diseases.Keys.Any(id => id.Id == waterSource.CarrierDisease))
                            chance = waterSource.CarrierChance;

                        if (chance > 0f && _random.Prob(chance * BaseDiseaseSourceChanceMultiplier * cleanlinessMultiplier))
                            AddDisease(uid, disease.ID);
                        break;

                    // #Sirius Change: wound infections moved to SiriusWoundInfectionSystem,
                    // where they are tracked per limb with treatment and immunity.
                    case SiriusWoundSource:
                        break;

                    case SiriusReagentAbuseSource abuseSource:
                        var exposed = carrier.ExposureSeconds.TryGetValue(disease.ID, out var previous)
                            ? previous
                            : 0f;
                        var hasReagent = false;
                        foreach (var reagent in abuseSource.Reagents)
                        {
                            if (GetReagentAmount(uid, reagent) >= abuseSource.MinAmount)
                            {
                                hasReagent = true;
                                break;
                            }
                        }

                        exposed = hasReagent ? exposed + SourceCheckInterval : 0f;
                        carrier.ExposureSeconds[disease.ID] = exposed;
                        if (exposed >= abuseSource.MinSeconds
                            && _random.Prob(source.Chance * BaseDiseaseSourceChanceMultiplier * cleanlinessMultiplier * protection))
                            AddDisease(uid, disease.ID);
                        break;

                    // #Sirius Change: radiation sickness needs 10 accumulated radiation; chance grows per counted unit.
                    case SiriusRadiationSource:
                        var radiation = GetRadiation(uid);
                        if (radiation >= RadiationDiseaseMinRadiation)
                        {
                            var countedUnits = radiation - RadiationDiseaseMinRadiation + 1f;
                            var radiationChance = Math.Clamp(
                                source.Chance * countedUnits * cleanlinessMultiplier * protection,
                                0f,
                                1f);
                            if (radiationChance > 0f && _random.Prob(radiationChance))
                                AddDisease(uid, disease.ID);
                        }
                        break;

                    case SiriusIngestionSource ingestionSource:
                        if (carrier.RecentlyEatenFoods.Overlaps(ingestionSource.Prototypes)
                            && _random.Prob(source.Chance * BaseDiseaseSourceChanceMultiplier * cleanlinessMultiplier * protection))
                            AddDisease(uid, disease.ID);
                        break;

                    case SiriusReagentSource reagentSource:
                        foreach (var reagent in reagentSource.Reagents)
                        {
                            if (GetReagentAmount(uid, reagent) >= reagentSource.MinAmount
                                && _random.Prob(source.Chance * BaseDiseaseSourceChanceMultiplier * cleanlinessMultiplier * protection))
                            {
                                AddDisease(uid, disease.ID);
                                break;
                            }
                        }
                        break;

                    case SiriusPoisonWaterSource:
                        if (IsInPoisonWater(uid)
                            && _random.Prob(source.Chance * BaseDiseaseSourceChanceMultiplier * cleanlinessMultiplier * protection))
                            AddDisease(uid, disease.ID);
                        break;

                    case SiriusSwampTileSource:
                        if (IsOnSwampTile(uid) && !HasGasHeadProtection(uid)
                            && _random.Prob(source.Chance * BaseDiseaseSourceChanceMultiplier * cleanlinessMultiplier * protection))
                            AddDisease(uid, disease.ID);
                        break;

                    case SiriusSleepingMattressSource:
                        if (IsSleepingOnBareMattress(uid, carrier)
                            && _random.Prob(source.Chance * BaseDiseaseSourceChanceMultiplier * cleanlinessMultiplier * protection))
                            AddDisease(uid, disease.ID);
                        break;

                    // #Sirius Add: these are event-driven in SiriusDiseaseTransmissionSystem.
                    case SiriusSpikeTrapSource:
                    case SiriusAnimalAttackSource:
                    case SiriusAnimalScreamSource:
                        break;
                }

                // #Sirius Add: one source per check is enough; do not stack infections.
                if (carrier.Diseases.ContainsKey(disease.ID))
                    break;
            }
        }

        // #Sirius Add: the food list is cleared by FoodMemorySeconds, not here, so cures can see it.
    }

    private void SpreadVirus(EntityUid uid, ProtoId<SiriusDiseasePrototype> id, float chance, float radius)
    {
        // #Sirius Add: the source's mask filters what they exhale; the disease decides how much.
        // The target's own clothing is applied inside TryInfect.
        if (_inventory.TryGetSlotEntity(uid, "mask", out _))
        {
            if (_proto.TryIndex(id, out var proto))
                chance *= proto.MaskProtection;
        }

        if (chance <= 0f)
            return;

        // #Sirius Add: only living mobs with a carrier can catch viruses.
        foreach (var target in _lookup.GetEntitiesInRange(uid, radius))
        {
            if (!_mobState.IsAlive(target))
                continue;
            TryInfect(target, id, chance, airborneVirus: true);
        }
    }

    /// <summary>#Sirius Add: rare chance for a wound infection to move to another body part.</summary>
    private void TrySpreadToPart(EntityUid uid, SiriusDiseasePrototype disease, ref SiriusDiseaseInstance instance)
    {
        if (!_random.Prob(disease.PartSpreadChance))
            return;

        var currentSlot = instance.TargetSlot;
        var parts = _body.GetBodyChildren(uid)
            .Where(part => SiriusWoundInfectionSystem.GetPartSlot(part.Id, part.Component) != currentSlot)
            .ToList();
        if (parts.Count == 0)
            return;

        var next = _random.Pick(parts);
        instance.TargetSlot = SiriusWoundInfectionSystem.GetPartSlot(next.Id, next.Component);
    }

    private string? ResolveTargetSlot(SiriusDiseasePrototype disease, EntityUid uid, EntityUid? targetPart)
    {
        if (disease.Category == SiriusDiseaseCategory.Infection)
        {
            if (targetPart is { } part && TryComp<BodyPartComponent>(part, out var partComp)
                && partComp.Body == uid)
                return SiriusWoundInfectionSystem.GetPartSlot(part, partComp);

            var first = _body.GetBodyChildren(uid).FirstOrDefault();
            return first.Component is { } comp
                ? SiriusWoundInfectionSystem.GetPartSlot(first.Id, comp)
                : null;
        }

        if (disease.Category == SiriusDiseaseCategory.OrganDisease)
        {
            if (targetPart is { } organ && TryComp<OrganComponent>(organ, out var organComp)
                && organComp.Body == uid)
                return organComp.SlotId;

            if (disease.TargetOrganSlot is { } slot)
                return slot;

            var first = _body.GetBodyOrgans(uid).FirstOrDefault();
            return first.Component?.SlotId;
        }

        return null;
    }

    /// <summary>#Sirius Add: resolve the infected part/organ entity from the stored slot.</summary>
    private EntityUid? ResolveTarget(EntityUid uid, SiriusDiseasePrototype disease, ref SiriusDiseaseInstance instance)
    {
        if (disease.Category is not (SiriusDiseaseCategory.Infection or SiriusDiseaseCategory.OrganDisease))
        {
            instance.TargetSlot = null;
            return null;
        }

        if (instance.TargetSlot is { } slot)
        {
            if (disease.Category == SiriusDiseaseCategory.Infection)
            {
                foreach (var part in _body.GetBodyChildren(uid))
                {
                    if (SiriusWoundInfectionSystem.GetPartSlot(part.Id, part.Component) == slot && part.Component.Body == uid)
                        return part.Id;
                }
            }
            else
            {
                foreach (var organ in _body.GetBodyOrgans(uid))
                {
                    if (organ.Component.SlotId == slot && organ.Component.Body == uid)
                        return organ.Id;
                }
            }
        }

        // #Sirius Add: slot disappeared (severed limb, removed organ) — there is nothing to infect.
        return null;
    }

    /// <summary>#Sirius Add: same map, same water solution logic as the Sirius dirtiness system.</summary>
    private (bool InWater, bool Dirty) GetWaterContact(EntityUid uid)
    {
        var inWater = false;
        var dirty = false;
        if (!TryComp<PhysicsComponent>(uid, out var body))
            return (false, false);

        foreach (var other in _physics.GetContactingEntities(uid, body))
        {
            if (!TryComp<SolutionContainerManagerComponent>(other, out var manager))
                continue;

            foreach (var (_, solutionEntity) in _solutions.EnumerateSolutions((other, manager)))
            {
                var solution = solutionEntity.Comp.Solution;
                if (solution.GetTotalPrototypeQuantity("WaterDirty") > FixedPoint2.Zero
                    || solution.GetTotalPrototypeQuantity("WaterSalt") > FixedPoint2.Zero
                    || solution.GetTotalPrototypeQuantity("WaterIrradiated") > FixedPoint2.Zero)
                    dirty = true;
                else if (solution.GetTotalPrototypeQuantity("Water") > FixedPoint2.Zero)
                    inWater = true;
            }
        }

        if (dirty)
            inWater = true;
        return (inWater, dirty);
    }

    /// <summary>
    /// #Sirius Add: active showers use the same proximity rule as the dirtiness system.
    /// Public so tests can verify that running water is excluded from virus sources.
    /// </summary>
    public bool IsInActiveShower(EntityUid uid)
    {
        if (!TryComp<TransformComponent>(uid, out var xform))
            return false;

        var showerQuery = EntityQueryEnumerator<ShowerComponent>();
        while (showerQuery.MoveNext(out var showerUid, out var shower))
        {
            if (!shower.ToggleShower || !TryComp<TransformComponent>(showerUid, out var showerXform))
                continue;
            if (showerXform.MapID != xform.MapID)
                continue;

            var distance = (_transform.GetWorldPosition(showerXform) - _transform.GetWorldPosition(xform)).Length();
            if (distance <= ShowerIgnoreRange)
                return true;
        }

        return false;
    }

    /// <summary>#Sirius Add: accumulated radiation damage currently present in the body.</summary>
    private float GetRadiation(EntityUid uid)
    {
        if (!TryComp<DamageableComponent>(uid, out var damageable)
            || !damageable.Damage.DamageDict.TryGetValue("Radiation", out var radiation))
            return 0f;

        return MathF.Max(0f, radiation.Float());
    }

    /// <summary>#Sirius Add: dirty or irradiated water, but not clean water.</summary>
    private bool IsInPoisonWater(EntityUid uid)
    {
        if (!TryComp<PhysicsComponent>(uid, out var body))
            return false;

        foreach (var other in _physics.GetContactingEntities(uid, body))
        {
            if (!TryComp<SolutionContainerManagerComponent>(other, out var manager))
                continue;

            foreach (var (_, solutionEntity) in _solutions.EnumerateSolutions((other, manager)))
            {
                var solution = solutionEntity.Comp.Solution;
                if (solution.GetTotalPrototypeQuantity("WaterDirty") > FixedPoint2.Zero
                    || solution.GetTotalPrototypeQuantity("WaterIrradiated") > FixedPoint2.Zero)
                    return true;
            }
        }

        return false;
    }

    /// <summary>#Sirius Add: swamp tiles stand in for the Slag Wasteland region.</summary>
    private bool IsOnSwampTile(EntityUid uid) =>
        GetTileId(uid)?.StartsWith("FloorSwampland", StringComparison.OrdinalIgnoreCase) == true;

    /// <summary>
    /// #Sirius Add: combined infection-chance reduction from clothing worn in its intended
    /// slots. Masks/scarves 20%, medical masks 40%, gas masks 50%, headgear 0-60% depending on
    /// the authored component, outer clothing 20%, medical and lab coats 75%, any inner clothing
    /// 10%. Layers multiply, capped at 95%.
    /// </summary>
    public float GetClothingProtection(EntityUid uid)
    {
        var mask = GetMaskProtection(uid);
        var head = GetHeadProtection(uid);
        var outer = GetOuterProtection(uid);
        var inner = GetInnerProtection(uid);
        var hands = GetHandsProtection(uid);

        var immunity = 1f;
        immunity *= 1f - mask;
        immunity *= 1f - head;
        immunity *= 1f - outer;
        immunity *= 1f - inner;
        immunity *= 1f - hands;
        return Math.Clamp(1f - immunity, 0f, MaxClothingProtection);
    }

    /// <summary>#Sirius Add: a healthy super mutant or nightkin never catches these categories.</summary>
    public static bool IsImmuneToCategory(EntityUid uid, SiriusDiseaseCategory category, IEntityManager entities)
    {
        // #Sirius Add: ghouls and glowing ghouls never catch diseases, viruses,
        // wound infections or organ diseases.
        if (IsGhoul(uid, entities))
            return true;

        // #Sirius Change: viruses and wound infections still affect super mutants.
        if (category is not (SiriusDiseaseCategory.Disease or SiriusDiseaseCategory.OrganDisease))
            return false;

        return IsSuperMutant(uid, entities);
    }

    /// <summary>#Sirius Add: ghoul and glowing ghoul species IDs, checked like <see cref="IsSuperMutant"/>.</summary>
    public static bool IsGhoul(EntityUid uid, IEntityManager entities)
    {
        return entities.TryGetComponent(uid, out HumanoidAppearanceComponent? appearance)
               && (appearance.Species.Id == "Ghoul" || appearance.Species.Id == "GhoulGlowing");
    }

    /// <summary>#Sirius Add: both the marker component and the species IDs are checked, because
    /// Nightkin has its own species ID while sharing the SuperMutant body.</summary>
    public static bool IsSuperMutant(EntityUid uid, IEntityManager entities)
    {
        if (entities.HasComponent<SuperMutantComponent>(uid))
            return true;

        return entities.TryGetComponent(uid, out HumanoidAppearanceComponent? appearance)
               && (appearance.Species.Id == "SuperMutant" || appearance.Species.Id == "Nightkin");
    }

    private bool IsImmuneToCategory(EntityUid uid, SiriusDiseaseCategory category) =>
        IsImmuneToCategory(uid, category, EntityManager);

    /// <summary>
    /// #Sirius Add: protection this item contributes when worn in <paramref name="slot"/>.
    /// Uses the same fallbacks and maxima as infection checks, for armor inspection and shared callers.
    /// </summary>
    public float GetItemDiseaseProtection(EntityUid item, SlotFlags slot)
    {
        return slot switch
        {
            SlotFlags.MASK => GetProtectionValue(item, FaceCoverProtection, isMask: true),
            SlotFlags.HEAD => GetProtectionValue(item, 0f),
            SlotFlags.OUTERCLOTHING => GetProtectionValue(
                item,
                OuterClothingProtection,
                isMedicalCoat: IsMedicalCoat(item)),
            SlotFlags.INNERCLOTHING => Math.Clamp(
                MathF.Max(InnerClothingProtection, GetProtectionValue(item, InnerClothingProtection)),
                0f,
                1f),
            SlotFlags.GLOVES => GetHandsItemProtection(item),
            _ => 0f,
        };
    }

    private float GetMaskProtection(EntityUid uid)
    {
        if (!_inventory.TryGetSlotEntity(uid, MaskSlot, out var mask))
            return 0f;

        // #Sirius Add: components sit on the item itself, so a mask in a pocket never counts.
        return GetItemDiseaseProtection(mask.Value, SlotFlags.MASK);
    }

    private float GetHeadProtection(EntityUid uid)
    {
        if (!_inventory.TryGetSlotEntity(uid, HeadSlot, out var head))
            return 0f;

        return GetItemDiseaseProtection(head.Value, SlotFlags.HEAD);
    }

    private float GetOuterProtection(EntityUid uid)
    {
        if (!_inventory.TryGetSlotEntity(uid, OuterClothingSlot, out var worn))
            return 0f;

        // #Sirius Add: any worn outer layer gives 20%; medical/lab coats give 75%.
        return GetItemDiseaseProtection(worn.Value, SlotFlags.OUTERCLOTHING);
    }

    private float GetWornProtection(EntityUid uid, string slot, float fallback)
    {
        if (!_inventory.TryGetSlotEntity(uid, slot, out var worn))
            return 0f;

        return GetProtectionValue(worn.Value, fallback);
    }

    /// <summary>#Sirius Change: every worn inner layer has a baseline 10% disease protection.</summary>
    private float GetInnerProtection(EntityUid uid)
    {
        if (!_inventory.TryGetSlotEntity(uid, InnerClothingSlot, out var worn))
            return 0f;

        return GetItemDiseaseProtection(worn.Value, SlotFlags.INNERCLOTHING);
    }

    /// <summary>
    /// #Sirius Change: worn hands have disease protection. Ordinary gloves 20%; fingerless 10%;
    /// latex and medical 50%; nitrile 70%. Combat hands and powered/knuckle variants are excluded.
    /// </summary>
    private float GetHandsProtection(EntityUid uid)
    {
        if (!_inventory.TryGetSlotEntity(uid, HandsSlot, out var worn))
            return 0f;

        return GetItemDiseaseProtection(worn.Value, SlotFlags.GLOVES);
    }

    private float GetHandsItemProtection(EntityUid item)
    {
        if (IsCombatHands(item))
            return 0f;

        var prototypeId = MetaData(item).EntityPrototype?.ID ?? string.Empty;
        var protection = NormalHandsProtection;

        if (prototypeId.Contains("Fingerless", StringComparison.OrdinalIgnoreCase))
        {
            protection = FingerlessHandsProtection;
        }
        else if (prototypeId.Contains("Nitrile", StringComparison.OrdinalIgnoreCase)
                 || FiberIs(item, "fibers-nitrile"))
        {
            protection = NitrileHandsProtection;
        }
        else if (prototypeId.Contains("Latex", StringComparison.OrdinalIgnoreCase)
                 || FiberIs(item, "fibers-latex"))
        {
            protection = LatexHandsProtection;
        }
        else if (IsMedicalHands(item, prototypeId))
        {
            protection = MedicalHandsProtection;
        }

        if (TryComp(item, out SiriusDiseaseProtectionComponent? authored))
            protection = MathF.Max(protection, Math.Clamp(authored.Protection, 0f, 1f));

        return Math.Clamp(protection, 0f, 1f);
    }

    private bool FiberIs(EntityUid item, string material)
    {
        return TryComp(item, out FiberComponent? fiber) && fiber.FiberMaterial.Id == material;
    }

    private bool IsMedicalHands(EntityUid item, string prototypeId)
    {
        if (prototypeId.Contains("Medical", StringComparison.OrdinalIgnoreCase)
            || prototypeId.Contains("Sterile", StringComparison.OrdinalIgnoreCase)
            || prototypeId.Contains("Surgical", StringComparison.OrdinalIgnoreCase))
            return true;

        return FiberIs(item, "fibers-sterile") || FiberIs(item, "fibers-medical");
    }

    private bool IsCombatHands(EntityUid item)
    {
        if (HasComp<MeleeWeaponComponent>(item))
            return true;

        var id = MetaData(item).EntityPrototype?.ID ?? string.Empty;
        if (id.Contains("Knuckle", StringComparison.OrdinalIgnoreCase)
            || id.Contains("PowerFist", StringComparison.OrdinalIgnoreCase)
            || id.Contains("Power-Fist", StringComparison.OrdinalIgnoreCase)
            || id.Contains("Powerglove", StringComparison.OrdinalIgnoreCase)
            || id.Contains("PowerGauntlet", StringComparison.OrdinalIgnoreCase)
            || id.Contains("PAGauntlets", StringComparison.OrdinalIgnoreCase))
            return true;

        return id is "ClothingHandsGlovesCombat"
            or "ClothingHandsMercGlovesCombat"
            or "ClothingHandsGlovesPowerglove"
            or "N14ClothingHandsGlovesCombat"
            or "N14ClothingPAGauntlets";
    }

    private float GetProtectionValue(
        EntityUid item,
        float fallback,
        bool isMask = false,
        bool isMedicalCoat = false)
    {
        // #Sirius Add: prototype-authored values win, so medical coats and gas masks can differ
        // from the generic 20% without a hardcoded ID list. The fallbacks cover clothing that
        // has not been given the component yet.
        if (isMedicalCoat)
        {
            if (TryComp(item, out SiriusDiseaseProtectionComponent? medicalProtection))
            {
                return Math.Clamp(
                    MathF.Max(medicalProtection.Protection, MedicalCoatProtection),
                    0f,
                    1f);
            }

            return MedicalCoatProtection;
        }

        if (TryComp(item, out SiriusDiseaseProtectionComponent? protection))
            return Math.Clamp(protection.Protection, 0f, 1f);

        // #Sirius Add: GasFilterMask is the reliable marker for a gas mask; plain BreathMask
        // covers scarves, bandanas and balaclavas, which must stay at the generic 20%.
        if (isMask && HasComp<GasFilterMaskComponent>(item))
            return GasMaskProtection;

        return fallback;
    }

    /// <summary>#Sirius Add: fallback classifier for medical/lab coats that lack the component.</summary>
    private bool IsMedicalCoat(EntityUid item)
    {
        return MetaData(item).EntityPrototype?.ID is
            "ClothingOuterCoatLab" or "ClothingOuterCoatLabChem" or "ClothingOuterCoatLabViro"
            or "ClothingOuterCoatLabGene" or "ClothingOuterCoatLabCmo" or "ClothingOuterCoatRnd"
            or "ClothingOuterCoatRobo" or "ClothingOuterCoatRD" or "ClothingOuterCoatAMG"
            or "ClothingOuterCoatLabSeniorResearcher" or "ClothingOuterCoatLabSeniorPhysician"
            or "N14ClothingOuterCoatLab" or "N14ClothingOuterCoatFollowerLab"
            or "N14ClothingOuterBrotherhoodMidwestMedicalScribeRobes"
            or "MisfitsClothingOuterNCRMedicLabCoat" or "ClothingSuperMutantLabcoat"
            or "MisfitsFOTASuperMutantArmoredLabcoat" or "N14ClothingOuterCoatFollowersArmored";
    }

    /// <summary>
    /// #Sirius Add: a gas mask or filtering helmet protects from swamp fumes.
    /// </summary>
    private bool HasGasHeadProtection(EntityUid uid)
    {
        if (_inventory.TryGetSlotEntity(uid, "head", out var head)
            && (HasComp<GasFilterMaskComponent>(head) || HasComp<BreathToolComponent>(head)))
            return true;

        return _inventory.TryGetSlotEntity(uid, "mask", out var mask)
               && (HasComp<GasFilterMaskComponent>(mask) || HasComp<BreathToolComponent>(mask));
    }

    /// <summary>#Sirius Add: sleeping on a mattress lying on bare dirt or swamp ground.</summary>
    private bool IsSleepingOnBareMattress(EntityUid uid, SiriusDiseaseCarrierComponent carrier)
    {
        if (!HasComp<SleepingComponent>(uid) || carrier.BuckledTo is not { } strap)
            return false;
        if (!HasComp<StrapComponent>(strap))
            return false;

        var prototype = MetaData(strap).EntityPrototype?.ID;
        if (prototype is null
            || !prototype.StartsWith("N14BedMattress", StringComparison.OrdinalIgnoreCase)
            && prototype != "Mattress")
            return false;

        var tile = GetTileId(strap);
        return tile is "FloorDirtNew" or "FloorDirtIndoors"
               || tile?.StartsWith("FloorSwampland", StringComparison.OrdinalIgnoreCase) == true;
    }

    private string? GetTileId(EntityUid uid)
    {
        var xform = Transform(uid);
        if (xform.GridUid is not { } gridUid || !TryComp(gridUid, out MapGridComponent? grid))
            return null;

        if (!_maps.TryGetTileRef(gridUid, grid, xform.Coordinates, out var tileRef))
            return null;

        return _tiles.TryGetDefinition(tileRef.Tile.TypeId, out var tileDef)
            ? tileDef.ID
            : null;
    }
}
