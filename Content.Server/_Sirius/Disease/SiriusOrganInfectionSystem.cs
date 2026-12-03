// #Sirius Add: per-organ infection — host-part damage rolls, drug-gated immunity, stages and cures.
using System.Linq;
using Content.Server.Body.Components;
using Content.Server.Chat.Systems;
using Content.Server.Medical;
using Content.Server.Medical.Components;
using Content.Server._Sirius.Dirtiness;
using Content.Shared._Misfits.Special;
using Content.Shared._Shitmed.Targeting;
using Content.Shared._Sirius.Disease;
using Content.Shared._Sirius.Disease.Components;
using Content.Shared._Sirius.Dirtiness;
using Content.Shared.Alert;
using Content.Shared.Buckle.Components;
using Content.Shared.Body.Components;
using Content.Shared.Body.Events;
using Content.Shared.Body.Organ;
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
using Robust.Shared.Random;

namespace Content.Server._Sirius.Disease;

/// <summary>
/// #Sirius Add: organ infections mirror limb wound infections, but the organ itself cannot be
/// damaged. The damage of the part containing the organ drives the roll and treatment. Base
/// infection chance is half the wound chance (halved with it again), progression is twice as
/// slow, immunity is twice as fast and only starts after the matching drug has been taken.
/// Organ infections are analyzer-only.
/// </summary>
public sealed class SiriusOrganInfectionSystem : EntitySystem
{
    /// <summary>#Sirius Add: a drug stays usable for this long after it is detected in blood.</summary>
    public const float MedicineWindowSeconds = 30f;

    /// <summary>#Sirius Add: minimum host-part damage considered for an organ infection.</summary>
    public const float MinHostDamage = 5f;

    /// <summary>#Sirius Add: damage must stay stable this long before an organ infection is rolled.</summary>
    public const float StabilitySeconds = 30f;

    /// <summary>#Sirius Add: a change of this much host damage restarts the stability window.</summary>
    public const float SignificantDamageChange = 5f;

    /// <summary>#Sirius Add: negative damage is counted as treatment for this long.</summary>
    private const float TreatmentWindowSeconds = 4f;

    /// <summary>#Sirius Add: hypospray reagents heal over time, so keep the window open longer.</summary>
    private const float HyposprayTreatmentSeconds = 30f;

    /// <summary>#Sirius Add: symptoms are rolled/reapplied once per second.</summary>
    private const float SymptomInterval = 1f;

    [Dependency] private readonly AlertsSystem _alerts = default!;
    [Dependency] private readonly ChatSystem _chat = default!;
    [Dependency] private readonly DamageableSystem _damageable = default!;
    [Dependency] private readonly MobStateSystem _mobState = default!;
    [Dependency] private readonly MovementSpeedModifierSystem _movement = default!;
    [Dependency] private readonly IRobustRandom _random = default!;
    [Dependency] private readonly SharedBodySystem _body = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly SharedSolutionContainerSystem _solutions = default!;
    [Dependency] private readonly SharedSpecialSystem _special = default!;
    [Dependency] private readonly StandingStateSystem _standing = default!;
    [Dependency] private readonly VomitSystem _vomit = default!;
    [Dependency] private readonly SiriusDiseaseTransmissionSystem _transmission = default!;
    [Dependency] private readonly SiriusWoundInfectionSystem _wounds = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SiriusDiseaseCarrierComponent, DamageChangedEvent>(OnBodyDamaged);
        SubscribeLocalEvent<DamageableComponent, DamageChangedEvent>(OnPartDamaged);
        // #Sirius Add: HealingSystem owns DamageableComponent, so hook our own components like the wound system.
        SubscribeLocalEvent<SiriusDiseaseCarrierComponent, HealingDoAfterEvent>(OnBodyBandage, before: new[] { typeof(HealingSystem) });
        SubscribeLocalEvent<BodyPartComponent, HealingDoAfterEvent>(OnPartBandage, before: new[] { typeof(HealingSystem) });
        SubscribeLocalEvent<SiriusDiseaseCarrierComponent, TargetBeforeHyposprayInjectsEvent>(OnHyposprayUsed);
        SubscribeLocalEvent<SiriusDiseaseCarrierComponent, StandAttemptEvent>(OnStandAttempt);
        SubscribeLocalEvent<SiriusDiseaseCarrierComponent, RefreshMovementSpeedModifiersEvent>(OnRefreshSpeed);
        SubscribeLocalEvent<OrganComponent, OrganRemovedEvent>(OnOrganRemoved);
        SubscribeLocalEvent<OrganComponent, OrganRemovedFromBodyEvent>(OnOrganRemovedFromBody);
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

            carrier.OrganMedicalTreatmentSeconds = MathF.Max(0f, carrier.OrganMedicalTreatmentSeconds - frameTime);
            carrier.OrganEnvironmentAccumulator += frameTime;
            if (carrier.OrganEnvironmentAccumulator >= SiriusDiseaseSystem.SourceCheckInterval)
            {
                // #Sirius Add: drift is dropped instead of rolled over, like the other Sirius sources.
                carrier.OrganEnvironmentAccumulator = 0f;
                CheckInfectionSources(uid, carrier);
            }

            if (carrier.OrganInfections.Count == 0)
            {
                _wounds.RefreshGlobalEffects(uid, carrier);
                continue;
            }

            var slots = carrier.OrganInfections.Keys.ToList();
            foreach (var slot in slots)
            {
                if (!carrier.OrganInfections.TryGetValue(slot, out var infection))
                    continue;

                var organ = FindOrgan(uid, slot);
                if (organ is null)
                {
                    ClearSlot(uid, carrier, slot, clearAlert: false);
                    continue;
                }

                var host = _body.GetParentPartOrNull(organ.Value);
                if (host is not { } hostUid || !TryComp<BodyPartComponent>(hostUid, out var part))
                {
                    // #Sirius Add: an infected organ outside a body part disappears with its disease.
                    ClearSlot(uid, carrier, slot, clearAlert: false);
                    QueueDel(organ.Value);
                    continue;
                }

                var damage = DamageOf(hostUid);
                TrackDamage(uid, carrier, slot, ref infection, damage, frameTime);
                infection.Stage = SiriusWoundInfectionSystem.GetInfectionStage(infection.Ticks);

                var treatment = GetTreatment(infection, damage);
                var dirt = GetDirtState(uid);
                var lying = IsLyingOnBed(uid);
                // #Sirius Change: reuse the wound rest-surface multiplier for organ immunity and rollback.
                var restMultiplier = _wounds.GetRestImmunityMultiplier(uid);
                var medicine = MedicineForPart(part.PartType);
                if (medicine is not null && HasReagent(uid, medicine))
                    infection.MedicineSeconds = MedicineWindowSeconds;
                else
                    infection.MedicineSeconds = MathF.Max(0f, infection.MedicineSeconds - frameTime);

                if (infection.Immune)
                {
                    // #Sirius Change: the same rest-surface rollback as limbs — the drug only gates building immunity.
                    var recovery = 5f * restMultiplier;
                    infection.Ticks = MathF.Max(0f, infection.Ticks - recovery / 60f * frameTime);
                    if (infection.Ticks <= 0f)
                    {
                        ClearSlot(uid, carrier, slot, clearAlert: false);
                        _popup.PopupEntity(Loc.GetString("sirius-organ-cured"), uid, uid);
                        continue;
                    }
                }
                else
                {
                    var rate = InfectionTicksPerMinute(treatment, lying, dirt);
                    infection.Ticks = MathF.Min(SiriusWoundInfectionSystem.MaxTicks,
                        infection.Ticks + rate / 60f * frameTime);

                    if (treatment == SiriusWoundInfectionSystem.LimbTreatment.Full &&
                        medicine is not null && infection.MedicineSeconds > 0f)
                    {
                        // #Sirius Change: bed/mattress/daybed accelerate immunity buildup here too.
                        var immunityRate = ImmunityTicksPerMinute(HasReagent(uid, "Antiseptic"), dirt) * restMultiplier;
                        infection.ImmunityTicks = MathF.Min(SiriusWoundInfectionSystem.MaxTicks,
                            infection.ImmunityTicks + immunityRate / 60f * frameTime);
                        if (infection.ImmunityTicks >= SiriusWoundInfectionSystem.MaxTicks)
                        {
                            infection.Immune = true;
                            _popup.PopupEntity(
                                Loc.GetString("sirius-organ-immune", ("organ", OrganName(organ.Value))),
                                uid, uid);
                        }
                    }

                    if (infection.Ticks >= SiriusWoundInfectionSystem.MaxTicks)
                    {
                        Kill(uid);
                        return;
                    }
                }

                ApplyStageEffects(uid, slot, hostUid, infection.Stage);

                infection.EffectAccumulator += frameTime;
                if (infection.EffectAccumulator >= SymptomInterval)
                {
                    infection.EffectAccumulator = 0f;
                    RollSymptoms(uid, organ.Value, infection.Stage);
                }

                carrier.OrganInfections[slot] = infection;
            }

            _wounds.RefreshGlobalEffects(uid, carrier);
        }
    }

    /// <summary>#Sirius Change: base chance halved and cleanliness influence doubled — 1.5625% at a destroyed host part, 25% ceiling.</summary>
    public static float GetInfectionChance(float damage, float maxDamage, float bleedAmount, SiriusDirtyState dirt)
    {
        var chance = SiriusWoundInfectionSystem.GetDamagePercent(damage, maxDamage) / 6400f;
        chance *= SiriusWoundInfectionSystem.GetBleedingMultiplier(bleedAmount);
        chance += SiriusWoundInfectionSystem.DirtinessDelta(dirt) * 0.05f;
        return Math.Clamp(chance, 0f, 0.25f);
    }

    /// <summary>#Sirius Add: base progression is half the wound rate; dirtiness still applies.</summary>
    public static float InfectionTicksPerMinute(
        SiriusWoundInfectionSystem.LimbTreatment treatment,
        bool lyingOnBed,
        SiriusDirtyState dirt)
    {
        var baseRate = treatment switch
        {
            SiriusWoundInfectionSystem.LimbTreatment.Full => lyingOnBed ? 0.5f : 1f,
            SiriusWoundInfectionSystem.LimbTreatment.Partial => 2.5f,
            _ => 5f,
        };

        return MathF.Max(0f, baseRate + SiriusWoundInfectionSystem.DirtinessDelta(dirt));
    }

    /// <summary>#Sirius Add: base immunity is double the wound rate; the drug gate is checked by the caller.</summary>
    public static float ImmunityTicksPerMinute(bool antiseptic, SiriusDirtyState dirt)
    {
        var baseRate = antiseptic ? 8f : 4f;
        return MathF.Max(1f, baseRate + SiriusWoundInfectionSystem.DirtinessDelta(dirt));
    }

    /// <summary>#Sirius Add: the drug required to start immunity. Extend this map for future organs.</summary>
    public static string? MedicineForPart(BodyPartType partType) => partType switch
    {
        BodyPartType.Torso => "Antidote",
        BodyPartType.Head => "HealingPowder",
        _ => null,
    };

    /// <summary>#Sirius Add: organ slots are stable across rounds, unlike entity UIDs.</summary>
    public static string GetOrganSlot(EntityUid uid, OrganComponent organ)
    {
        return string.IsNullOrEmpty(organ.SlotId) ? uid.ToString() : organ.SlotId;
    }

    public static SiriusWoundInfectionSystem.LimbTreatment GetTreatment(
        SiriusOrganInfectionState state,
        float hostDamage)
    {
        if (hostDamage <= 1f)
            return SiriusWoundInfectionSystem.LimbTreatment.Full;
        if (state.HostDamage > 0f && state.TreatedDamage >= state.HostDamage * 0.5f)
            return SiriusWoundInfectionSystem.LimbTreatment.Partial;
        return SiriusWoundInfectionSystem.LimbTreatment.None;
    }

    /// <summary>#Sirius Add: directly infect an organ, bypassing the chance roll (admin/tests).</summary>
    public bool InfectOrgan(EntityUid uid, EntityUid organ)
    {
        if (!SiriusDiseaseCharacter.IsEligible(uid, EntityManager))
            return false;
        // #Sirius Change: supermutants and nightkin are immune to organ diseases.
        if (SiriusDiseaseSystem.IsImmuneToCategory(uid, SiriusDiseaseCategory.OrganDisease, EntityManager))
            return false;
        if (!TryComp<OrganComponent>(organ, out var organComp) || organComp.Body != uid)
            return false;

        var carrier = EnsureComp<SiriusDiseaseCarrierComponent>(uid);
        var slot = GetOrganSlot(organ, organComp);
        if (carrier.OrganInfections.ContainsKey(slot) ||
            carrier.OrganInfections.Values.Any(state => state.Immune && state.HostDamage > 0f))
            return false;

        var host = _body.GetParentPartOrNull(organ);
        carrier.OrganInfections[slot] = new SiriusOrganInfectionState(DamageOf(host));
        carrier.OrganStability.Remove(slot);
        carrier.OrganBaselineDamage.Remove(slot);
        _wounds.RefreshGlobalEffects(uid, carrier);
        return true;
    }

    /// <summary>#Sirius Add: clear every organ infection without granting immunity (admin heal).</summary>
    public void ClearAll(EntityUid uid, SiriusDiseaseCarrierComponent carrier)
    {
        foreach (var slot in carrier.OrganInfections.Keys)
            ClearSlotEffects(uid, slot);

        carrier.OrganInfections.Clear();
        carrier.OrganStability.Clear();
        carrier.OrganBaselineDamage.Clear();
        carrier.OrganMedicalTreatmentSeconds = 0f;
        _wounds.RefreshGlobalEffects(uid, carrier);
    }

    /// <summary>#Sirius Add: localized analyzer lines. Organ infections are never shown by examine.</summary>
    public List<string> GetAnalyzerLines(EntityUid uid, EntityUid? selectedPart)
    {
        var lines = new List<string>();
        if (!TryComp(uid, out SiriusDiseaseCarrierComponent? carrier))
            return lines;

        foreach (var (slot, state) in carrier.OrganInfections.OrderByDescending(pair => pair.Value.Stage))
        {
            var organ = FindOrgan(uid, slot);
            if (organ is null)
                continue;

            var host = _body.GetParentPartOrNull(organ.Value);
            if (host is null || selectedPart != null && host != selectedPart)
                continue;

            var treatment = GetTreatment(state, DamageOf(host.Value));
            var treatmentName = treatment switch
            {
                SiriusWoundInfectionSystem.LimbTreatment.Full => Loc.GetString("sirius-wound-treatment-full"),
                SiriusWoundInfectionSystem.LimbTreatment.Partial => Loc.GetString("sirius-wound-treatment-partial"),
                _ => Loc.GetString("sirius-wound-treatment-none"),
            };

            lines.Add(Loc.GetString("sirius-organ-analyzer-line",
                ("organ", OrganName(organ.Value)),
                ("part", PartName(host.Value)),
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
        var blood = TryComp(uid, out BloodstreamComponent? bloodstream) ? bloodstream.BleedAmount : 0f;

        foreach (var organ in _body.GetBodyOrgans(uid))
        {
            if (organ.Component.Body != uid)
                continue;

            var slot = GetOrganSlot(organ.Id, organ.Component);
            if (carrier.OrganInfections.ContainsKey(slot))
                continue;

            var host = _body.GetParentPartOrNull(organ.Id);
            if (host is not { } hostUid || !TryComp<DamageableComponent>(hostUid, out var damageable))
            {
                carrier.OrganStability.Remove(slot);
                carrier.OrganBaselineDamage.Remove(slot);
                continue;
            }

            var damage = damageable.TotalDamage.Float();
            if (damage < MinHostDamage)
            {
                carrier.OrganStability.Remove(slot);
                carrier.OrganBaselineDamage.Remove(slot);
                continue;
            }

            var baseline = carrier.OrganBaselineDamage.TryGetValue(slot, out var previous)
                ? previous
                : damage;
            if (MathF.Abs(damage - baseline) >= SignificantDamageChange)
            {
                baseline = damage;
                carrier.OrganStability[slot] = 0f;
            }
            else
            {
                carrier.OrganStability.TryGetValue(slot, out var stable);
                carrier.OrganStability[slot] = stable + SiriusDiseaseSystem.SourceCheckInterval;
            }

            carrier.OrganBaselineDamage[slot] = baseline;
            if (carrier.OrganStability[slot] < StabilitySeconds)
                continue;

            var maxDamage = Math.Max(Comp<BodyPartComponent>(hostUid).SeverIntegrity, 1f);
            var chance = GetInfectionChance(damage, maxDamage, blood, dirty);
            // #Sirius Add: correctly worn clothing reduces the organ infection roll too.
            chance *= 1f - EntitySystem.Get<SiriusDiseaseSystem>().GetClothingProtection(uid);
            if (chance > 0f && _random.Prob(Math.Clamp(chance, 0f, 1f)))
                InfectOrgan(uid, organ.Id);
        }
    }

    private void TrackDamage(
        EntityUid uid,
        SiriusDiseaseCarrierComponent carrier,
        string slot,
        ref SiriusOrganInfectionState infection,
        float damage,
        float frameTime)
    {
        var change = damage - infection.LastDamage;
        if (MathF.Abs(change) >= SignificantDamageChange)
        {
            infection.StabilitySeconds = 0f;
            if (change > 0f)
            {
                infection.HostDamage = damage;
                infection.TreatedDamage = 0f;
            }
        }
        else
        {
            infection.StabilitySeconds += frameTime;
        }

        infection.LastDamage = damage;
    }

    private void OnPartDamaged(Entity<DamageableComponent> entity, ref DamageChangedEvent args)
    {
        // #Sirius Add: this is the single subscriber for both infection systems.
        _wounds.HandlePartDamaged(entity, ref args);

        if (!TryComp(entity.Owner, out BodyPartComponent? part) ||
            part.Body is not { } body ||
            !TryComp(body, out SiriusDiseaseCarrierComponent? carrier))
            return;

        var delta = args.DamageDelta?.GetTotal().Float() ?? 0f;
        if (delta == 0f)
            return;

        foreach (var organ in _body.GetBodyOrgans(body))
        {
            if (_body.GetParentPartOrNull(organ.Id) != entity.Owner)
                continue;

            var slot = GetOrganSlot(organ.Id, organ.Component);
            if (carrier.OrganInfections.TryGetValue(slot, out var infection))
            {
                if (delta < 0f && carrier.OrganMedicalTreatmentSeconds > 0f)
                    infection.TreatedDamage += -delta;
                carrier.OrganInfections[slot] = infection;
            }

            // #Sirius Add: candidate organs use the same "no significant change" rule.
            if (MathF.Abs(delta) >= SignificantDamageChange)
            {
                carrier.OrganStability[slot] = 0f;
                carrier.OrganBaselineDamage[slot] = DamageOf(entity.Owner);
            }
        }
    }

    private void OnBodyDamaged(Entity<SiriusDiseaseCarrierComponent> ent, ref DamageChangedEvent args)
    {
        // #Sirius Add: this is the single carrier damage subscriber for all Sirius disease systems.
        _transmission.HandleBodyDamaged(ent, ref args);
        _wounds.HandleBodyDamaged(ent, ref args);

        // #Sirius Add: body-wide healing (stimpacks) reaches every organ through part damage events.
        if (!args.DamageIncreased && args.DamageDelta is not null)
            ent.Comp.OrganMedicalTreatmentSeconds = MathF.Max(ent.Comp.OrganMedicalTreatmentSeconds, TreatmentWindowSeconds);
    }

    private void OnBodyBandage(Entity<SiriusDiseaseCarrierComponent> ent, ref HealingDoAfterEvent args)
    {
        _wounds.HandleBodyBandage(ent, ref args);
        _transmission.HandleHealingDone(ent, ref args);
        if (!args.Cancelled)
            MarkTreatment(ent.Owner);
    }

    private void OnPartBandage(Entity<BodyPartComponent> part, ref HealingDoAfterEvent args)
    {
        _wounds.HandlePartBandage(part, ref args);
        if (!args.Cancelled && part.Comp.Body is { } body)
            MarkTreatment(body);
    }

    private void MarkTreatment(EntityUid uid)
    {
        if (TryComp(uid, out SiriusDiseaseCarrierComponent? carrier))
            carrier.OrganMedicalTreatmentSeconds = TreatmentWindowSeconds;
    }

    private void OnHyposprayUsed(Entity<SiriusDiseaseCarrierComponent> ent, ref TargetBeforeHyposprayInjectsEvent args)
    {
        _wounds.HandleHyposprayUsed(ent, ref args);
        ent.Comp.OrganMedicalTreatmentSeconds = HyposprayTreatmentSeconds;
    }

    private void OnStandAttempt(Entity<SiriusDiseaseCarrierComponent> ent, ref StandAttemptEvent args)
    {
        _wounds.HandleStandAttempt(ent, ref args);
        if (ent.Comp.OrganInfections.Values.Any(state => state.Stage >= 5))
            args.Cancel();
    }

    private void OnRefreshSpeed(Entity<SiriusDiseaseCarrierComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        _wounds.HandleRefreshSpeed(ent, ref args);
        float? modifier = null;
        foreach (var (slot, state) in ent.Comp.OrganInfections)
        {
            if (state.Stage < 2)
                continue;

            var organ = FindOrgan(ent.Owner, slot);
            if (organ is null || _body.GetParentPartOrNull(organ.Value) is not { } host)
                continue;

            var organSpeed = state.Stage >= 4 ? 0.85f : 0.95f;
            modifier = modifier is null ? organSpeed : MathF.Min(modifier.Value, organSpeed);
        }

        if (modifier is { } speed)
            args.ModifySpeed(speed, speed);
    }

    private void OnOrganRemoved(Entity<OrganComponent> ent, ref OrganRemovedEvent args)
    {
        TryDeleteInfectedOrgan(ent.Owner, ent.Comp, ent.Comp.Body);
    }

    private void OnOrganRemovedFromBody(Entity<OrganComponent> ent, ref OrganRemovedFromBodyEvent args)
    {
        TryDeleteInfectedOrgan(ent.Owner, ent.Comp, args.OldBody);
    }

    private void TryDeleteInfectedOrgan(EntityUid organ, OrganComponent organComp, EntityUid? body)
    {
        if (body is not { } bodyUid || !TryComp(bodyUid, out SiriusDiseaseCarrierComponent? carrier))
            return;

        var slot = GetOrganSlot(organ, organComp);
        if (!carrier.OrganInfections.ContainsKey(slot))
            return;

        // #Sirius Add: game convention — an infected organ is destroyed when removed.
        ClearSlot(bodyUid, carrier, slot, clearAlert: false);
        QueueDel(organ);
    }

    private void ClearSlot(EntityUid uid, SiriusDiseaseCarrierComponent carrier, string slot, bool clearAlert)
    {
        if (!carrier.OrganInfections.Remove(slot))
            return;

        ClearSlotEffects(uid, slot);
        carrier.OrganStability.Remove(slot);
        carrier.OrganBaselineDamage.Remove(slot);
        if (clearAlert || carrier.OrganInfections.Count == 0 && carrier.WoundInfections.Count == 0)
            _alerts.ClearAlert(uid, carrier.DiseaseAlert);
        _wounds.RefreshGlobalEffects(uid, carrier);
    }

    private void ApplyStageEffects(EntityUid uid, string slot, EntityUid host, int stage)
    {
        // #Sirius Add: modifiers are rebuilt from the current stage, so healing/cure removes them.
        var source = Source(slot);
        _special.ClearTemporaryModifiers(uid, source: source);
        if (stage < 2)
            return;

        void Stat(SpecialStat stat, int amount) => _special.TryModifyTemporary(uid, stat, amount, source: source);

        switch (_body.GetTargetBodyPart((host, Comp<BodyPartComponent>(host))))
        {
            case TargetBodyPart.Head:
                Stat(SpecialStat.Perception, -1);
                Stat(SpecialStat.Intelligence, -1);
                if (stage >= 4)
                {
                    Stat(SpecialStat.Intelligence, -1);
                    Stat(SpecialStat.Charisma, -2);
                }
                break;

            default:
                Stat(SpecialStat.Endurance, -1);
                if (stage >= 4)
                {
                    Stat(SpecialStat.Endurance, -1);
                    Stat(SpecialStat.Strength, -1);
                }
                break;
        }

        if (stage >= 3)
            Stat(SpecialStat.Endurance, -1);
    }

    private void RollSymptoms(EntityUid uid, EntityUid organ, int stage)
    {
        switch (stage)
        {
            case 1:
                // #Sirius Change: symptom chances halved.
                if (_random.Prob(0.075f))
                    _popup.PopupEntity(Loc.GetString("sirius-organ-itch", ("organ", OrganName(organ))), uid, uid);
                break;

            case 5:
                if (_random.Prob(0.125f))
                    _chat.TryEmoteWithChat(uid, "Scream", forceEmote: true, ignoreActionBlocker: true);
                if (_random.Prob(0.05f))
                    _vomit.Vomit(uid);
                break;
        }
    }

    private void ClearSlotEffects(EntityUid uid, string slot)
    {
        _special.ClearTemporaryModifiers(uid, source: Source(slot));
        _movement.RefreshMovementSpeedModifiers(uid);
    }

    private static string Source(string slot) => $"SiriusOrganInfection:{slot}";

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

    private bool HasReagent(EntityUid uid, string reagent)
    {
        if (!TryComp<BloodstreamComponent>(uid, out var blood))
            return false;
        if (!_solutions.ResolveSolution(uid, blood.ChemicalSolutionName, ref blood.ChemicalSolution, out var solution))
            return false;

        return solution.GetTotalPrototypeQuantity(reagent) > 0;
    }

    private float DamageOf(EntityUid? part)
    {
        return part is { } uid && TryComp<DamageableComponent>(uid, out var damageable)
            ? damageable.TotalDamage.Float()
            : 0f;
    }

    private EntityUid? FindOrgan(EntityUid uid, string slot)
    {
        foreach (var organ in _body.GetBodyOrgans(uid))
        {
            if (GetOrganSlot(organ.Id, organ.Component) == slot && organ.Component.Body == uid)
                return organ.Id;
        }

        return null;
    }

    private string OrganName(EntityUid organ)
    {
        var name = Identity.Name(organ, EntityManager);
        return string.IsNullOrEmpty(name) ? "?" : name;
    }

    private string PartName(EntityUid part)
    {
        var name = Identity.Name(part, EntityManager);
        return string.IsNullOrEmpty(name) ? "?" : name;
    }

    private void Kill(EntityUid uid)
    {
        // #Sirius Change: lethal organ disease damage is 300 Poison instead of 1000 Cellular.
        _damageable.TryChangeDamage(uid, SiriusDiseaseSystem.GetLethalDamage(isVirus: false),
            interruptsDoAfters: false, canSever: false);
    }
}
