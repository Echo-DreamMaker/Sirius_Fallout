// #Sirius Add: per-limb wound infection — infection rolls, treatment, immunity, stages and cures.
using System.Linq;
using Content.Server.Bed.Components;
using Content.Server.Body.Components;
using Content.Server.Chat.Systems;
using Content.Server.Medical;
using Content.Server.Medical.Components;
using Content.Server._Sirius.Dirtiness;
using Content.Shared._Misfits.Special;
using Content.Shared._Shitmed.Body.Events;
using Content.Shared._Shitmed.Targeting;
using Content.Shared._Sirius.Disease;
using Content.Shared._Sirius.Disease.Components;
using Content.Shared._Sirius.Dirtiness;
using Content.Shared.Alert;
using Content.Shared.Buckle.Components;
using Content.Shared.Body.Components;
using Content.Shared.Body.Part;
using Content.Shared.Body.Systems;
using Content.Shared.Chemistry.Components.SolutionManager;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chemistry.Hypospray.Events;
using Content.Shared.Damage;
using Content.Shared.IdentityManagement;
using Content.Shared.Medical;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Mood;
using Content.Shared.Movement.Systems;
using Content.Shared.Popups;
using Content.Shared.Standing;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._Sirius.Disease;

/// <summary>
/// #Sirius Add: wound infections are tracked per body part, not per character. Damage ratio,
/// bleeding and dirtiness decide whether a limb festers; bandages and stimpacks slow it down,
/// a fully healed limb builds immunity, and five severity levels drive symptoms.
/// </summary>
public sealed class SiriusWoundInfectionSystem : EntitySystem
{
    /// <summary>#Sirius Add: infection progress needed to kill the carrier.</summary>
    public const float MaxTicks = 100f;

    /// <summary>#Sirius Add: damage must stay stable this long before an infection is rolled.</summary>
    public const float StabilitySeconds = 30f;

    /// <summary>#Sirius Add: a change of this much damage restarts the stability window.</summary>
    public const float SignificantDamageChange = 5f;

    /// <summary>#Sirius Add: minimum wound damage considered for infection.</summary>
    public const float MinWoundDamage = 5f;

    /// <summary>#Sirius Add: negative damage is counted as medical treatment for this long.</summary>
    private const float TreatmentWindowSeconds = 4f;

    /// <summary>#Sirius Add: hypospray reagents heal over time, so keep the window open longer.</summary>
    private const float HyposprayTreatmentSeconds = 30f;

    /// <summary>#Sirius Add: bed rest speeds up immunity buildup and its rollback by 2x.</summary>
    public const float BedRestMultiplier = 2f;

    /// <summary>#Sirius Add: a mattress gives 1.5x immunity speed.</summary>
    public const float MattressRestMultiplier = 1.5f;

    /// <summary>#Sirius Add: a daybed/roll gives 1.25x immunity speed.</summary>
    public const float DaybedRestMultiplier = 1.25f;

    /// <summary>#Sirius Add: symptoms are rolled/reapplied once per second.</summary>
    private const float SymptomInterval = 1f;

    private static readonly float[] InfectionStageThresholds = { 0f, 20f, 40f, 60f, 80f };

    [Dependency] private readonly AlertsSystem _alerts = default!;
    [Dependency] private readonly ChatSystem _chat = default!;
    [Dependency] private readonly DamageableSystem _damageable = default!;
    [Dependency] private readonly IRobustRandom _random = default!;
    [Dependency] private readonly MobStateSystem _mobState = default!;
    [Dependency] private readonly MovementSpeedModifierSystem _movement = default!;
    [Dependency] private readonly SharedBodySystem _body = default!;
    [Dependency] private readonly IPrototypeManager _proto = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly SharedSolutionContainerSystem _solutions = default!;
    [Dependency] private readonly SharedSpecialSystem _special = default!;
    [Dependency] private readonly StandingStateSystem _standing = default!;
    [Dependency] private readonly VomitSystem _vomit = default!;

    public enum LimbTreatment : byte
    {
        None,
        Partial,
        Full,
    }

    public override void Initialize()
    {
        base.Initialize();

        // #Sirius Add: SiriusOrganInfectionSystem owns the shared carrier/Damageable subscriptions
        // and forwards them here — the event bus forbids two subscriptions to the same pair.
        SubscribeLocalEvent<SiriusDiseaseCarrierComponent, BodyPartRemovedEvent>(OnPartRemoved);
        SubscribeLocalEvent<SiriusDiseaseCarrierComponent, BodyPartDroppedEvent>(OnPartDropped);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<SiriusDiseaseCarrierComponent>();
        while (query.MoveNext(out var uid, out var carrier))
        {
            // #Sirius Fix: вторая линия защиты от carrier, оставшихся после старых сохранений.
            if (!SiriusDiseaseCharacter.IsEligible(uid, EntityManager))
                continue;
            if (_mobState.IsDead(uid))
                continue;

            carrier.MedicalTreatmentSeconds = MathF.Max(0f, carrier.MedicalTreatmentSeconds - frameTime);
            // #Sirius Fix: отдельный таймер ран — раньше раны и болезни сбрасывали общий accumulator.
            carrier.WoundEnvironmentAccumulator += frameTime;
            if (carrier.WoundEnvironmentAccumulator >= SiriusDiseaseSystem.SourceCheckInterval)
            {
                carrier.WoundEnvironmentAccumulator = 0f;
                CheckInfectionSources(uid, carrier);
            }

            if (carrier.WoundInfections.Count == 0)
            {
                // #Sirius Add: organ-only infections still drive the shared alert and mood effects.
                RefreshGlobalEffects(uid, carrier);
                continue;
            }

            var slots = carrier.WoundInfections.Keys.ToList();
            foreach (var slot in slots)
            {
                if (!carrier.WoundInfections.TryGetValue(slot, out var infection))
                    continue;

                var part = FindPart(uid, slot);
                if (part is null)
                {
                    ClearSlotEffects(uid, slot);
                    carrier.WoundInfections.Remove(slot);
                    continue;
                }

                // #Sirius Fix: часть может исчезнуть между поиском и чтением урона.
                var damage = DamageOf(part.Value);
                TrackDamage(uid, carrier, slot, ref infection, damage, frameTime);
                infection.Stage = GetInfectionStage(infection.Ticks);

                var treatment = GetTreatment(infection, damage);
                var dirt = GetDirtState(uid);
                var lying = IsLyingOnBed(uid);
                // #Sirius Change: the rest surface now sets the immunity/rollback speed instead of a flat lying bonus.
                var restMultiplier = GetRestImmunityMultiplier(uid);

                if (infection.Immune)
                {
                    // #Sirius Add: immunity stops the infection and slowly rolls the ticks back.
                    var recovery = 5f * restMultiplier;
                    infection.Ticks = MathF.Max(0f, infection.Ticks - recovery / 60f * frameTime);
                    if (infection.Ticks <= 0f)
                    {
                        ClearSlotEffects(uid, slot);
                        carrier.WoundInfections.Remove(slot);
                        _popup.PopupEntity(Loc.GetString("sirius-wound-cured"), uid, uid);
                        continue;
                    }
                }
                else
                {
                    var rate = InfectionTicksPerMinute(treatment, lying, dirt);
                    infection.Ticks = MathF.Min(MaxTicks, infection.Ticks + rate / 60f * frameTime);

                    if (treatment == LimbTreatment.Full)
                    {
                        // #Sirius Change: bed/mattress/daybed accelerate immunity buildup.
                        var immunityRate = ImmunityTicksPerMinute(HasAntiseptic(uid), dirt) * restMultiplier;
                        infection.ImmunityTicks = MathF.Min(MaxTicks, infection.ImmunityTicks + immunityRate / 60f * frameTime);
                        if (infection.ImmunityTicks >= MaxTicks)
                        {
                            infection.Immune = true;
                            _popup.PopupEntity(Loc.GetString("sirius-wound-immune", ("part", PartName(part.Value))), uid, uid);
                        }
                    }

                    if (infection.Ticks >= MaxTicks)
                    {
                        Kill(uid);
                        return;
                    }
                }

                ApplyStageEffects(uid, slot, part.Value, infection.Stage);

                infection.EffectAccumulator += frameTime;
                if (infection.EffectAccumulator >= SymptomInterval)
                {
                    infection.EffectAccumulator = 0f;
                    RollSymptoms(uid, part.Value, infection.Stage);
                }

                carrier.WoundInfections[slot] = infection;
            }

            // #Sirius Add: recompute after removals so the last cured part clears mood/crawl effects too.
            RefreshGlobalEffects(uid, carrier);

        }
    }

    /// <summary>#Sirius Add: stage index 1..5 from infection ticks.</summary>
    public static int GetInfectionStage(float ticks)
    {
        var stage = 1;
        for (var i = 0; i < InfectionStageThresholds.Length; i++)
        {
            if (ticks >= InfectionStageThresholds[i])
                stage = i + 1;
        }

        return Math.Clamp(stage, 1, 5);
    }

    /// <summary>
    /// #Sirius Fix: BodyPartComponent.SlotId is empty on normal human limbs — the actual
    /// slot lives in ParentSlot. Use one shared key so every limb gets its own state.
    /// </summary>
    public static string GetPartSlot(EntityUid uid, BodyPartComponent part)
    {
        if (part.ParentSlot is { } slot && !string.IsNullOrEmpty(slot.Id))
            return slot.Id;

        if (!string.IsNullOrEmpty(part.SlotId))
            return part.SlotId;

        return part.PartType == BodyPartType.Torso
            ? SharedBodySystem.BodyRootContainerId
            : uid.ToString();
    }

    /// <summary>#Sirius Change: near-destroyed limb (100% damage) gives a base 12.5% chance.</summary>
    public static float GetDamagePercent(float damage, float maxDamage)
    {
        if (maxDamage <= 0f)
            return 0f;

        return Math.Clamp(damage / maxDamage * 100f, 0f, 100f);
    }

    /// <summary>#Sirius Add: 2 units of bleeding is 100%, doubling the chance.</summary>
    public static float GetBleedingMultiplier(float bleedAmount)
    {
        return 1f + Math.Clamp(bleedAmount / 2f, 0f, 1f);
    }

    /// <summary>#Sirius Change: 10% of infection chance per cleanliness state; progression still moves 1 tick/minute per state.</summary>
    public static int DirtinessDelta(SiriusDirtyState state) => 3 - (int) state;

    public static float InfectionTicksPerMinute(LimbTreatment treatment, bool lyingOnBed, SiriusDirtyState dirt)
    {
        var baseRate = treatment switch
        {
            LimbTreatment.Full => lyingOnBed ? 1f : 2f,
            LimbTreatment.Partial => 5f,
            _ => 10f,
        };

        return MathF.Max(0f, baseRate + DirtinessDelta(dirt));
    }

    public static float ImmunityTicksPerMinute(bool antiseptic, SiriusDirtyState dirt)
    {
        var baseRate = antiseptic ? 4f : 2f;
        return MathF.Max(1f, baseRate + DirtinessDelta(dirt));
    }

    /// <summary>#Sirius Add: directly infect a limb, bypassing the chance roll (admin/tests).</summary>
    public bool InfectPart(EntityUid uid, EntityUid part)
    {
        if (!SiriusDiseaseCharacter.IsEligible(uid, EntityManager))
            return false;
        // #Sirius Add: ghouls and glowing ghouls never develop wound infections.
        if (SiriusDiseaseSystem.IsImmuneToCategory(uid, SiriusDiseaseCategory.Infection, EntityManager))
            return false;
        if (!TryComp<BodyPartComponent>(part, out var partComp) || partComp.Body != uid)
            return false;

        var carrier = EnsureComp<SiriusDiseaseCarrierComponent>(uid);
        var slot = GetPartSlot(part, partComp);
        if (carrier.WoundInfections.ContainsKey(slot) || carrier.WoundInfections.Values.Any(state => state.Immune && state.WoundDamage > 0f))
            return false;

        var damage = DamageOf(part);
        carrier.WoundInfections[slot] = new SiriusWoundInfectionState(damage);
        carrier.WoundStability.Remove(slot);
        carrier.WoundBaselineDamage.Remove(slot);
        _alerts.ShowAlert(uid, carrier.DiseaseAlert);
        return true;
    }

    /// <summary>#Sirius Add: clear every limb infection without granting immunity (admin heal).</summary>
    public void ClearAll(EntityUid uid, SiriusDiseaseCarrierComponent carrier)
    {
        foreach (var slot in carrier.WoundInfections.Keys)
            ClearSlotEffects(uid, slot);

        carrier.WoundInfections.Clear();
        carrier.WoundStability.Clear();
        carrier.WoundBaselineDamage.Clear();
        carrier.MedicalTreatmentSeconds = 0f;
        // #Sirius Add: keep the old level so RefreshGlobalEffects can remove the mood/crawl effect.
        RefreshGlobalEffects(uid, carrier);
    }

    /// <summary>
    /// #Sirius Add: rebuild the shared disease alert and severity effects from both wound and
    /// organ infections. Called by both infection systems whenever their state changes.
    /// </summary>
    public void RefreshGlobalEffects(EntityUid uid, SiriusDiseaseCarrierComponent carrier)
    {
        var worstWound = carrier.WoundInfections.Values.Count == 0
            ? 0
            : carrier.WoundInfections.Values.Max(state => state.Stage);
        var worstOrgan = carrier.OrganInfections.Values.Count == 0
            ? 0
            : carrier.OrganInfections.Values.Max(state => state.Stage);
        var worstStage = Math.Max(worstWound, worstOrgan);

        if (carrier.WoundInfections.Count == 0 && carrier.OrganInfections.Count == 0)
            _alerts.ClearAlert(uid, carrier.DiseaseAlert);
        else
            _alerts.ShowAlert(uid, carrier.DiseaseAlert);

        if (carrier.LastInfectionMoodLevel != worstStage)
            UpdateGlobalEffects(uid, carrier, worstStage);
    }

    /// <summary>#Sirius Add: localized strings for the health analyzer's disease section.</summary>
    public List<string> GetAnalyzerLines(EntityUid uid, EntityUid? selectedPart)
    {
        var lines = new List<string>();
        if (!TryComp(uid, out SiriusDiseaseCarrierComponent? carrier))
            return lines;

        foreach (var (slot, state) in carrier.WoundInfections.OrderByDescending(pair => pair.Value.Stage))
        {
            var part = FindPart(uid, slot);
            if (part is null || selectedPart != null && part != selectedPart)
                continue;

            var treatment = GetTreatment(state, DamageOf(part.Value));
            var treatmentName = treatment switch
            {
                LimbTreatment.Full => Loc.GetString("sirius-wound-treatment-full"),
                LimbTreatment.Partial => Loc.GetString("sirius-wound-treatment-partial"),
                _ => Loc.GetString("sirius-wound-treatment-none"),
            };

            lines.Add(Loc.GetString("sirius-wound-analyzer-line",
                ("part", PartName(part.Value)),
                ("stage", state.Stage),
                ("ticks", MathF.Round(state.Ticks)),
                ("immunity", MathF.Round(state.ImmunityTicks)),
                ("treatment", treatmentName),
                ("status", state.Immune
                    ? Loc.GetString("sirius-wound-immune-status")
                    : Loc.GetString("sirius-wound-active-status"))));
        }

        return lines;
    }

    private void CheckInfectionSources(EntityUid uid, SiriusDiseaseCarrierComponent carrier)
    {
        var dirty = GetDirtState(uid);
        // #Sirius Change: 10% of infection chance per cleanliness state (2x cleanliness influence).
        var dirtyChance = DirtinessDelta(dirty) * 0.10f;
        TryComp<BloodstreamComponent>(uid, out var blood);

        foreach (var part in _body.GetBodyChildren(uid))
        {
            var slot = GetPartSlot(part.Id, part.Component);
            if (carrier.WoundInfections.ContainsKey(slot))
                continue;

            if (!TryComp<DamageableComponent>(part.Id, out var damageable))
                continue;

            var damage = damageable.TotalDamage.Float();
            if (damage < MinWoundDamage)
            {
                carrier.WoundStability.Remove(slot);
                carrier.WoundBaselineDamage.Remove(slot);
                continue;
            }

            var baseline = carrier.WoundBaselineDamage.TryGetValue(slot, out var previous)
                ? previous
                : damage;
            if (MathF.Abs(damage - baseline) >= SignificantDamageChange)
            {
                baseline = damage;
                carrier.WoundStability[slot] = 0f;
            }
            else
            {
                carrier.WoundStability.TryGetValue(slot, out var stable);
                carrier.WoundStability[slot] = stable + SiriusDiseaseSystem.SourceCheckInterval;
            }

            carrier.WoundBaselineDamage[slot] = baseline;
            if (carrier.WoundStability[slot] < StabilitySeconds)
                continue;

            // #Sirius Change: base infection chance halved, cleanliness influence doubled (10% per state).
            // Near-destroyed limb = 6.25%, 100% bleeding doubles it; maximum is 45%.
            var maxDamage = Math.Max(part.Component.SeverIntegrity, 1f);
            var chance = GetDamagePercent(damage, maxDamage) / 1600f;
            chance *= blood is null ? 1f : GetBleedingMultiplier(blood.BleedAmount);
            chance += dirtyChance;

            // #Sirius Add: correctly worn clothing reduces the wound infection roll too.
            chance *= 1f - EntitySystem.Get<SiriusDiseaseSystem>().GetClothingProtection(uid);

            if (chance > 0f && _random.Prob(Math.Clamp(chance, 0f, 0.45f)))
                InfectPart(uid, part.Id);
        }
    }

    private void TrackDamage(
        EntityUid uid,
        SiriusDiseaseCarrierComponent carrier,
        string slot,
        ref SiriusWoundInfectionState infection,
        float damage,
        float frameTime)
    {
        var change = damage - infection.LastDamage;
        if (MathF.Abs(change) >= SignificantDamageChange)
        {
            // #Sirius Add: a big change reopens the roll window, and a worse wound resets treatment.
            infection.StabilitySeconds = 0f;
            if (change > 0f)
            {
                infection.WoundDamage = damage;
                infection.TreatedDamage = 0f;
            }
        }
        else
        {
            infection.StabilitySeconds += frameTime;
        }

        infection.LastDamage = damage;
    }

    public void HandlePartDamaged(Entity<DamageableComponent> entity, ref DamageChangedEvent args)
    {
        if (!TryComp(entity.Owner, out BodyPartComponent? part) ||
            part.Body is not { } body ||
            !TryComp(body, out SiriusDiseaseCarrierComponent? carrier))
            return;

        var delta = args.DamageDelta?.GetTotal().Float() ?? 0f;
        if (delta == 0f)
            return;

        var slot = GetPartSlot(entity.Owner, part);
        if (carrier.WoundInfections.TryGetValue(slot, out var infection))
        {
            if (delta < 0f && carrier.MedicalTreatmentSeconds > 0f)
                infection.TreatedDamage += -delta;

            carrier.WoundInfections[slot] = infection;
        }

        // #Sirius Add: candidate limbs use the same "no significant change" rule.
        if (MathF.Abs(delta) >= SignificantDamageChange)
        {
            carrier.WoundStability[slot] = 0f;
            carrier.WoundBaselineDamage[slot] = DamageOf(entity.Owner);
        }
    }

    public void HandleBodyDamaged(Entity<SiriusDiseaseCarrierComponent> ent, ref DamageChangedEvent args)
    {
        // #Sirius Add: body-wide healing (stimpacks) reaches every limb; keep the treatment
        // window alive until the part-level DamageChangedEvent events arrive.
        if (!args.DamageIncreased && args.DamageDelta is not null)
            ent.Comp.MedicalTreatmentSeconds = MathF.Max(ent.Comp.MedicalTreatmentSeconds, TreatmentWindowSeconds);
    }

    public void HandleBodyBandage(Entity<SiriusDiseaseCarrierComponent> ent, ref HealingDoAfterEvent args)
    {
        // #Sirius Add: body-wide bandaging heals limbs through DamageChangedEvent.
        if (!args.Cancelled)
            MarkTreatment(ent.Owner);
    }

    public void HandlePartBandage(Entity<BodyPartComponent> part, ref HealingDoAfterEvent args)
    {
        // #Sirius Add: targeted bandaging raises the event on the limb, not on the carrier.
        if (!args.Cancelled && part.Comp.Body is { } body)
            MarkTreatment(body);
    }

    public void MarkTreatment(EntityUid uid)
    {
        if (TryComp(uid, out SiriusDiseaseCarrierComponent? carrier))
            carrier.MedicalTreatmentSeconds = TreatmentWindowSeconds;
    }

    public void HandleHyposprayUsed(Entity<SiriusDiseaseCarrierComponent> ent, ref TargetBeforeHyposprayInjectsEvent args)
    {
        ent.Comp.MedicalTreatmentSeconds = HyposprayTreatmentSeconds;
    }

    private void OnPartRemoved(Entity<SiriusDiseaseCarrierComponent> ent, ref BodyPartRemovedEvent args)
    {
        RemoveSlot(ent.Owner, ent.Comp, args.Slot);
    }

    private void OnPartDropped(Entity<SiriusDiseaseCarrierComponent> ent, ref BodyPartDroppedEvent args)
    {
        var slot = GetPartSlot(args.Part.Owner, args.Part.Comp);
        if (!ent.Comp.WoundInfections.ContainsKey(slot))
            return;

        // #Sirius Add: an amputated infected limb disappears instead of becoming an item.
        RemoveSlot(ent.Owner, ent.Comp, slot);
        QueueDel(args.Part.Owner);
    }

    private void RemoveSlot(EntityUid uid, SiriusDiseaseCarrierComponent carrier, string slot)
    {
        if (!carrier.WoundInfections.Remove(slot))
            return;

        ClearSlotEffects(uid, slot);
        carrier.WoundStability.Remove(slot);
        carrier.WoundBaselineDamage.Remove(slot);
        if (carrier.WoundInfections.Count == 0)
            _alerts.ClearAlert(uid, carrier.DiseaseAlert);
    }

    public void HandleStandAttempt(Entity<SiriusDiseaseCarrierComponent> ent, ref StandAttemptEvent args)
    {
        // #Sirius Add: stage 5 forces the character to crawl.
        if (ent.Comp.WoundInfections.Values.Any(state => state.Stage >= 5))
            args.Cancel();
    }

    public void HandleRefreshSpeed(Entity<SiriusDiseaseCarrierComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        float? modifier = null;
        foreach (var (slot, state) in ent.Comp.WoundInfections)
        {
            var part = FindPart(ent.Owner, slot);
            if (part is null || state.Stage < 2)
                continue;
            if (_body.GetTargetBodyPart((part.Value, Comp<BodyPartComponent>(part.Value))) is not { } target)
                continue;
            if (target is not (TargetBodyPart.LeftLeg or TargetBodyPart.RightLeg or TargetBodyPart.LeftFoot or TargetBodyPart.RightFoot))
                continue;

            var legModifier = state.Stage >= 4 ? 0.85f : 0.95f;
            modifier = modifier is null ? legModifier : MathF.Min(modifier.Value, legModifier);
        }

        if (modifier is { } speed)
            args.ModifySpeed(speed, speed);
    }

    private void ApplyStageEffects(EntityUid uid, string slot, EntityUid part, int stage)
    {
        // #Sirius Add: modifiers are rebuilt from the current stage, so healing/cure removes them.
        _special.ClearTemporaryModifiers(uid, source: Source(slot));
        if (stage < 2)
            return;

        var source = Source(slot);
        void Stat(SpecialStat stat, int amount) => _special.TryModifyTemporary(uid, stat, amount, source: source);

        switch (_body.GetTargetBodyPart((part, Comp<BodyPartComponent>(part))))
        {
            case TargetBodyPart.LeftArm:
            case TargetBodyPart.RightArm:
            case TargetBodyPart.LeftHand:
            case TargetBodyPart.RightHand:
                Stat(SpecialStat.Strength, -1);
                Stat(SpecialStat.Agility, -1);
                if (stage >= 4)
                {
                    Stat(SpecialStat.Strength, -1);
                    Stat(SpecialStat.Agility, -1);
                }
                break;

            case TargetBodyPart.Head:
                Stat(SpecialStat.Perception, -1);
                Stat(SpecialStat.Intelligence, -1);
                if (stage >= 4)
                {
                    Stat(SpecialStat.Intelligence, -1);
                    Stat(SpecialStat.Charisma, -2);
                }
                break;

            case TargetBodyPart.LeftLeg:
            case TargetBodyPart.RightLeg:
            case TargetBodyPart.LeftFoot:
            case TargetBodyPart.RightFoot:
                Stat(SpecialStat.Agility, -1);
                if (stage >= 4)
                    Stat(SpecialStat.Agility, -1);
                _movement.RefreshMovementSpeedModifiers(uid);
                break;
        }

        if (stage >= 3)
            Stat(SpecialStat.Endurance, -1);
    }

    private void RollSymptoms(EntityUid uid, EntityUid part, int stage)
    {
        switch (stage)
        {
            case 1:
                // #Sirius Change: symptom chances halved.
                if (_random.Prob(0.075f))
                    _popup.PopupEntity(Loc.GetString("sirius-wound-itch", ("part", PartName(part))), uid, uid);
                break;

            case 5:
                if (_random.Prob(0.125f))
                    _chat.TryEmoteWithChat(uid, "Scream", forceEmote: true, ignoreActionBlocker: true);
                if (_random.Prob(0.05f))
                    _vomit.Vomit(uid);
                break;
        }
    }

    private void UpdateGlobalEffects(EntityUid uid, SiriusDiseaseCarrierComponent carrier, int worstStage)
    {
        if (carrier.LastInfectionMoodLevel >= 3)
            RaiseLocalEvent(uid, new MoodRemoveEffectEvent("SurgeryPain"));

        carrier.LastInfectionMoodLevel = worstStage;
        if (worstStage >= 3)
        {
            var modifier = worstStage switch
            {
                5 => 3f,
                4 => 2f,
                _ => 1f,
            };
            RaiseLocalEvent(uid, new MoodEffectEvent("SurgeryPain", effectModifier: modifier));
        }

        if (worstStage >= 5 && !_standing.IsDown(uid))
            _standing.Down(uid, playSound: false, dropHeldItems: false);

        _movement.RefreshMovementSpeedModifiers(uid);
    }

    private void ClearSlotEffects(EntityUid uid, string slot)
    {
        _special.ClearTemporaryModifiers(uid, source: Source(slot));
        _movement.RefreshMovementSpeedModifiers(uid);
    }

    private static string Source(string slot) => $"SiriusWoundInfection:{slot}";

    private LimbTreatment GetTreatment(SiriusWoundInfectionState state, float damage)
    {
        if (damage <= 1f)
            return LimbTreatment.Full;
        if (state.WoundDamage > 0f && state.TreatedDamage >= state.WoundDamage * 0.5f)
            return LimbTreatment.Partial;
        return LimbTreatment.None;
    }

    private SiriusDirtyState GetDirtState(EntityUid uid)
    {
        return TryComp(uid, out Content.Shared._Sirius.Dirtiness.SiriusDirtyComponent? dirty)
            ? dirty.State
            : SiriusDirtyState.SlightlySmelly;
    }

    private bool IsLyingOnBed(EntityUid uid)
    {
        if (!TryComp<BuckleComponent>(uid, out var buckle) || buckle.BuckledTo is not { } strap)
            return false;
        if (!HasComp<StrapComponent>(strap))
            return false;

        return _standing.IsDown(uid);
    }

    /// <summary>
    /// #Sirius Add: the surface a carrier lies on controls how fast immunity builds and rolls back.
    /// Bed gives 2x, mattress 1.5x, daybed/roll 1.25x; anything else gives no bonus.
    /// </summary>
    public float GetRestImmunityMultiplier(EntityUid uid)
    {
        if (!TryComp<BuckleComponent>(uid, out var buckle) || buckle.BuckledTo is not { } strap)
            return 1f;
        if (!TryComp<StrapComponent>(strap, out var strapComp) || strapComp.Position != StrapPosition.Down)
            return 1f;
        if (!_standing.IsDown(uid))
            return 1f;

        var prototype = MetaData(strap).EntityPrototype;
        if (prototype is null)
            return 1f;

        var id = prototype.ID;
        if (id.Equals("Mattress", StringComparison.OrdinalIgnoreCase)
            || id.StartsWith("N14BedMattress", StringComparison.OrdinalIgnoreCase))
            return MattressRestMultiplier;

        foreach (var parent in _proto.EnumerateParents(prototype, includeSelf: true))
        {
            var parentId = parent.ID;
            if (parentId is "RollerBed" or "N14Bedroll")
                return DaybedRestMultiplier;
            if (parentId == "Bed" || HasComp<StasisBedComponent>(strap))
                return BedRestMultiplier;
        }

        return 1f;
    }

    private bool HasAntiseptic(EntityUid uid)
    {
        if (!TryComp<BloodstreamComponent>(uid, out var blood))
            return false;
        if (!_solutions.ResolveSolution(uid, blood.ChemicalSolutionName, ref blood.ChemicalSolution, out var solution))
            return false;

        return solution.GetTotalPrototypeQuantity("Antiseptic") > 0;
    }

    private float DamageOf(EntityUid part)
    {
        return TryComp<DamageableComponent>(part, out var damageable)
            ? damageable.TotalDamage.Float()
            : 0f;
    }

    private EntityUid? FindPart(EntityUid uid, string slot)
    {
        foreach (var part in _body.GetBodyChildren(uid))
        {
            if (GetPartSlot(part.Id, part.Component) == slot && part.Component.Body == uid)
                return part.Id;
        }

        return null;
    }

    private string PartName(EntityUid part)
    {
        var name = Identity.Name(part, EntityManager);
        return string.IsNullOrEmpty(name) ? "?" : name;
    }

    private void Kill(EntityUid uid)
    {
        // #Sirius Change: lethal wound disease damage is 300 Poison instead of 1000 Cellular.
        _damageable.TryChangeDamage(uid, SiriusDiseaseSystem.GetLethalDamage(isVirus: false),
            interruptsDoAfters: false, canSever: false);
    }
}
