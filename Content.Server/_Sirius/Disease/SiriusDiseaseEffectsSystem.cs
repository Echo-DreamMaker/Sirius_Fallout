// #Sirius Add: active-only modifiers for the expanded disease roster.
using System.Linq;
using Content.Server.Body.Systems;
using Content.Server.Humanoid;
using Content.Server.Speech.Components;
using Content.Shared._Misfits.Special;
using Content.Shared._Sirius.Disease;
using Content.Shared._Sirius.Disease.Components;
using Content.Shared._Sirius.Disease.Effects;
using Content.Shared.Buckle.Components;
using Content.Shared.Body.Part;
using Content.Shared.Damage;
using Content.Shared.FixedPoint;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Markings;
using Content.Shared.Movement.Systems;
using Content.Shared.Prototypes;
using Content.Shared.Speech;
using Content.Shared.Stunnable;
using Content.Shared.Weapons.Melee;
using Content.Shared.Weapons.Melee.Events;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Events;
using Robust.Shared.Maths;

namespace Content.Server._Sirius.Disease;

/// <summary>
/// #Sirius Add: turns disease effect data into movement, combat, damage and DoAfter modifiers.
/// Every modifier is keyed to an active disease, so recovery removes it immediately.
/// </summary>
public sealed partial class SiriusDiseaseEffectsSystem : EntitySystem
{
    [Dependency] private readonly IPrototypeManager _proto = default!;
    [Dependency] private readonly BloodstreamSystem _blood = default!;
    [Dependency] private readonly DamageableSystem _damageable = default!;
    [Dependency] private readonly MovementSpeedModifierSystem _movement = default!;
    [Dependency] private readonly SharedSpecialSystem _special = default!;
    [Dependency] private readonly SharedStunSystem _stun = default!;
    [Dependency] private readonly HumanoidAppearanceSystem _humanoid = default!;
    [Dependency] private readonly MarkingManager _markings = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SiriusDiseaseEffectsComponent, RefreshMovementSpeedModifiersEvent>(OnRefreshSpeed);
        SubscribeLocalEvent<SiriusDiseaseEffectsComponent, DamageModifyEvent>(OnDamageModify);
        SubscribeLocalEvent<SiriusDiseaseEffectsComponent, DamageChangedEvent>(OnDamageChanged);
        SubscribeLocalEvent<BodyPartComponent, TryChangePartDamageEvent>(OnPartDamage);
        SubscribeLocalEvent<GetMeleeAttackRateEvent>(OnMeleeRate);
        // #Sirius Fix: GetMeleeDamageEvent is raised on both weapon and user. Subscribing on the
        // disease anchor applies a melee modifier once instead of squaring it for held weapons.
        SubscribeLocalEvent<SiriusDiseaseEffectsComponent, GetMeleeDamageEvent>(OnMeleeDamage);
        SubscribeLocalEvent<GunRefreshModifiersEvent>(OnGunRefresh);
        SubscribeLocalEvent<SiriusDoAfterDelayEvent>(OnDoAfterDelay);
        SubscribeLocalEvent<SiriusDiseaseCarrierComponent, BuckledEvent>(OnBuckled);
        SubscribeLocalEvent<SiriusDiseaseCarrierComponent, UnbuckledEvent>(OnUnbuckled);
    }

    /// <summary>#Sirius Add: called by the core disease system when a disease is contracted.</summary>
    public void OnDiseaseAdded(EntityUid uid, ProtoId<SiriusDiseasePrototype> diseaseId)
    {
        if (!_proto.TryIndex(diseaseId, out var disease))
            return;

        // #Sirius Add: stage-gated SPECIAL bonuses are applied by RefreshSpecials, which reads
        // the newly written carrier instance. Blood mutation starts immediately on infection.
        RefreshSpecials(uid);
        foreach (var effect in disease.Effects.OfType<SiriusDiseaseBloodMutationEffect>())
            _blood.ChangeBloodReagent(uid, effect.Reagent);

        _movement.RefreshMovementSpeedModifiers(uid);
        RefreshFurry(uid);
    }

    /// <summary>#Sirius Add: called by the core disease system when a disease ends.</summary>
    public void OnDiseaseRemoved(EntityUid uid, ProtoId<SiriusDiseasePrototype> diseaseId)
    {
        ClearSpecials(uid, diseaseId);
        _movement.RefreshMovementSpeedModifiers(uid);
        RefreshFurry(uid);
    }

    /// <summary>
    /// #Sirius Add: staged effects such as the flu slowdowns are re-evaluated on stage changes.
    /// </summary>
    public void OnStageChanged(EntityUid uid)
    {
        // #Sirius Add: staged SPECIAL effects must follow the current virus stage.
        RefreshSpecials(uid);
        _movement.RefreshMovementSpeedModifiers(uid);
        RefreshFurry(uid);
    }

    /// <summary>
    /// #Sirius Add: the furry virus attaches its accent, voice and severe-stage markings while
    /// active and puts the original voice back the moment the disease is gone.
    /// </summary>
    private void RefreshFurry(EntityUid uid)
    {
        var speechEffects = ActiveEffects<SiriusDiseaseFurrySpeechEffect>(uid).ToList();
        var markingEffects = ActiveEffects<SiriusDiseaseFurryMarkingEffect>(uid).ToList();

        if (speechEffects.Count == 0 && markingEffects.Count == 0)
        {
            if (!TryComp<SiriusDiseaseFurryComponent>(uid, out var previous))
                return;

            if (previous.AddedOwoAccent)
                RemComp<OwOAccentComponent>(uid);

            if (TryComp<SpeechComponent>(uid, out var voice))
            {
                voice.SpeechVerb = previous.OriginalSpeechVerb ?? new ProtoId<SpeechVerbPrototype>("Default");
                voice.SpeechSounds = previous.OriginalSpeechSounds;
            }

            RemoveFurryMarkings(uid);
            RemComp<SiriusDiseaseFurryComponent>(uid);
            return;
        }

        var isNew = !TryComp<SiriusDiseaseFurryComponent>(uid, out var state);
        if (isNew)
        {
            state = AddComp<SiriusDiseaseFurryComponent>(uid);
            if (TryComp<SpeechComponent>(uid, out var original))
            {
                state.OriginalSpeechVerb = original.SpeechVerb;
                state.OriginalSpeechSounds = original.SpeechSounds;
            }

            state.AddedOwoAccent = !HasComp<OwOAccentComponent>(uid);
        }

        var wantsAccent = speechEffects.Any(effect => effect.Effect.OwOAccent);
        if (state!.AddedOwoAccent)
        {
            if (wantsAccent)
                EnsureComp<OwOAccentComponent>(uid);
            else
                RemComp<OwOAccentComponent>(uid);
        }

        if (TryComp<SpeechComponent>(uid, out var speech))
        {
            foreach (var (effect, _) in speechEffects)
            {
                if (effect.SpeechVerb is { } verb)
                    speech.SpeechVerb = verb;
                if (effect.SpeechSounds is { } sounds)
                    speech.SpeechSounds = sounds;
            }
        }

        var desired = markingEffects.SelectMany(effect => effect.Effect.Markings).Distinct().ToList();
        if (desired.Count == 0)
        {
            RemoveFurryMarkings(uid);
            return;
        }

        if (!TryComp<HumanoidAppearanceComponent>(uid, out var appearance))
            return;

        foreach (var markingId in desired)
        {
            if (!_markings.Markings.TryGetValue(markingId, out var prototype))
                continue;
            if (appearance.MarkingSet.Markings.TryGetValue(prototype.MarkingCategory, out var existing)
                && existing.Any(marking => marking.MarkingId == markingId))
                continue;

            var marking = prototype.AsMarking();
            // #Sirius Add: disease markings bypass the character creator's point budget.
            marking.Forced = true;
            appearance.MarkingSet.AddBack(prototype.MarkingCategory, marking);
        }

        Dirty(uid, appearance);
    }

    /// <summary>#Sirius Add: only markings owned by Sirius disease effects are removed.</summary>
    private void RemoveFurryMarkings(EntityUid uid)
    {
        if (!TryComp<HumanoidAppearanceComponent>(uid, out var appearance))
            return;

        var owned = _proto.EnumeratePrototypes<SiriusDiseasePrototype>()
            .SelectMany(proto => proto.Effects.OfType<SiriusDiseaseFurryMarkingEffect>())
            .SelectMany(effect => effect.Markings)
            .Distinct()
            .ToList();

        var removed = false;
        foreach (var markingId in owned)
        {
            if (!_markings.Markings.TryGetValue(markingId, out var prototype))
                continue;
            if (!appearance.MarkingSet.Markings.TryGetValue(prototype.MarkingCategory, out var existing))
                continue;

            var count = existing.RemoveAll(marking => marking.MarkingId == markingId);
            removed |= count > 0;
        }

        if (removed)
            Dirty(uid, appearance);
    }

    private void ClearSpecials(EntityUid uid, ProtoId<SiriusDiseasePrototype> diseaseId)
    {
        _special.ClearTemporaryModifiers(uid, SpecialSource(diseaseId));
    }

    private void RefreshSpecials(EntityUid uid)
    {
        if (!TryComp<SiriusDiseaseCarrierComponent>(uid, out var carrier))
            return;

        foreach (var id in carrier.Diseases.Keys)
            ClearSpecials(uid, id);

        foreach (var (id, instance) in carrier.Diseases)
        {
            if (!_proto.TryIndex(id, out var disease))
                continue;

            foreach (var effect in disease.Effects.OfType<SiriusDiseaseSpecialEffect>())
            {
                if (effect.Stages.Count > 0 && !effect.Stages.Contains(instance.Stage))
                    continue;
                if (disease.Stages.Count > 1 && instance.Stage <= 0 && effect.Stages.Count == 0)
                    continue;

                var amount = SiriusDiseaseSystem.ScaleDebuffInt(disease, instance.Stage, effect.Amount);
                if (amount == 0)
                    continue;
                _special.TryModifyTemporary(uid, effect.Stat, amount, source: SpecialSource(id));
            }
        }
    }

    private static string SpecialSource(ProtoId<SiriusDiseasePrototype> diseaseId) => $"sirius-disease:{diseaseId.Id}";

    private IEnumerable<(T Effect, float Scale)> ActiveEffects<T>(EntityUid uid) where T : SiriusDiseaseEffect
    {
        if (!TryComp<SiriusDiseaseCarrierComponent>(uid, out var carrier))
            yield break;

        foreach (var (id, instance) in carrier.Diseases)
        {
            if (!_proto.TryIndex(id, out var disease))
                continue;

            foreach (var effect in disease.Effects)
            {
                if (effect is not T typed)
                    continue;
                if (effect.Stages.Count > 0 && !effect.Stages.Contains(instance.Stage))
                    continue;
                if (disease.Stages.Count > 1 && instance.Stage <= 0 && effect.Stages.Count == 0
                    && !SiriusDiseaseSystemIsNonDebuff(effect))
                    continue;

                var scale = SiriusDiseaseSystem.GetDebuffScale(disease, instance.Stage);
                if (scale <= 0f)
                    continue;
                yield return (typed, scale);
            }
        }
    }

    private static bool SiriusDiseaseSystemIsNonDebuff(SiriusDiseaseEffect effect)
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

    private static float ScaleMultiplier(float multiplier, float scale)
    {
        return 1f + (multiplier - 1f) * scale;
    }

    private float Product<T>(EntityUid uid, Func<T, float> selector) where T : SiriusDiseaseEffect
    {
        var result = 1f;
        foreach (var (effect, scale) in ActiveEffects<T>(uid))
            result *= ScaleMultiplier(selector(effect), scale);

        return result <= 0f ? 1f : result;
    }

    private void OnRefreshSpeed(Entity<SiriusDiseaseEffectsComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        var modifier = Product<SiriusDiseaseSpeedEffect>(ent.Owner, effect => effect.Multiplier);
        if (MathHelper.CloseTo(modifier, 1f))
            return;

        args.ModifySpeed(modifier, modifier);
    }

    private void OnDamageModify(Entity<SiriusDiseaseEffectsComponent> ent, ref DamageModifyEvent args)
    {
        if (!args.Damage.AnyPositive())
            return;

        var damage = new DamageSpecifier(args.Damage);
        var modified = false;

        foreach (var (effect, scale) in ActiveEffects<SiriusDiseaseIncomingDamageEffect>(ent.Owner))
        {
            var multiplier = ScaleMultiplier(effect.Multiplier, scale);
            if (effect.DamageType is null)
            {
                damage *= multiplier;
                modified = true;
                continue;
            }

            if (!damage.DamageDict.TryGetValue(effect.DamageType, out var value) || value <= FixedPoint2.Zero)
                continue;

            damage.DamageDict[effect.DamageType] = value * multiplier;
            modified = true;
        }

        if (modified)
            args.Damage = damage;
    }

    private void OnDamageChanged(Entity<SiriusDiseaseEffectsComponent> ent, ref DamageChangedEvent args)
    {
        if (!args.DamageIncreased)
            return;

        foreach (var (effect, scale) in ActiveEffects<SiriusDiseaseBleedOnDamageEffect>(ent.Owner))
            _blood.TryModifyBleedAmount(ent.Owner, effect.Amount * scale);

        foreach (var (effect, scale) in ActiveEffects<SiriusDiseaseRadiationLossEffect>(ent.Owner))
        {
            var loss = new DamageSpecifier();
            loss.DamageDict["Radiation"] = FixedPoint2.New(-MathF.Abs(effect.Amount) * scale);
            _damageable.TryChangeDamage(ent.Owner, loss, ignoreResistances: true,
                interruptsDoAfters: false, doPartDamage: false);
        }

        foreach (var (effect, scale) in ActiveEffects<SiriusDiseaseInjurySlowEffect>(ent.Owner))
        {
            if (effect.StatusKey != "SlowedDown")
                continue;

            _stun.TrySlowdown(ent.Owner, TimeSpan.FromSeconds(effect.Duration * scale), true,
                ScaleMultiplier(effect.Multiplier, scale), ScaleMultiplier(effect.Multiplier, scale));
        }
    }

    private void OnPartDamage(Entity<BodyPartComponent> ent, ref TryChangePartDamageEvent args)
    {
        if (ent.Comp.Body is not { } body)
            return;

        var modifier = Product<SiriusDiseasePartDamageEffect>(body, effect => effect.Multiplier);
        if (MathHelper.CloseTo(modifier, 1f))
            return;

        args.Damage *= modifier;
    }

    private void OnMeleeRate(ref GetMeleeAttackRateEvent args)
    {
        // #Sirius Add: the event carries attacks per second, while the effect data is delay.
        var delay = Product<SiriusDiseaseMeleeRateEffect>(args.User, effect => effect.Multiplier);
        if (MathHelper.CloseTo(delay, 1f))
            return;

        args.Multipliers /= delay;
    }

    private void OnMeleeDamage(Entity<SiriusDiseaseEffectsComponent> ent, ref GetMeleeDamageEvent args)
    {
        var bareHands = SiriusDiseaseMeleeHelper.IsBareHands(EntityManager, args.User, args.Weapon);
        var weaponPrototype = MetaData(args.Weapon).EntityPrototype?.ID;
        var modifier = 1f;

        foreach (var (effect, scale) in ActiveEffects<SiriusDiseaseMeleeDamageEffect>(args.User))
        {
            if (!SiriusDiseaseMeleeHelper.AppliesTo(effect.RestrictWeapons, effect.AllowBareHands,
                    effect.Weapons, bareHands, weaponPrototype))
                continue;

            modifier *= ScaleMultiplier(effect.Multiplier, scale);
        }

        if (MathHelper.CloseTo(modifier, 1f))
            return;

        args.Damage *= modifier;
    }

    private void OnGunRefresh(ref GunRefreshModifiersEvent args)
    {
        var holder = Transform(args.Gun.Owner).ParentUid;
        if (holder == EntityUid.Invalid)
            return;

        var modifier = Product<SiriusDiseaseGunSpreadEffect>(holder, effect => effect.Multiplier);
        if (MathHelper.CloseTo(modifier, 1f))
            return;

        args.MinAngle = new Angle((double) args.MinAngle * modifier);
        args.MaxAngle = new Angle((double) args.MaxAngle * modifier);
        args.AngleIncrease = new Angle((double) args.AngleIncrease * modifier);
        args.AngleDecay = new Angle((double) args.AngleDecay * modifier);
        args.CameraRecoilScalar *= modifier;
    }

    private void OnDoAfterDelay(ref SiriusDoAfterDelayEvent args)
    {
        var modifier = Product<SiriusDiseaseDoAfterEffect>(args.User, effect => effect.Multiplier);
        if (MathHelper.CloseTo(modifier, 1f))
            return;

        args.Multiplier *= Math.Clamp(modifier, 0.1f, 10f);
    }

    private void OnBuckled(Entity<SiriusDiseaseCarrierComponent> ent, ref BuckledEvent args)
    {
        ent.Comp.BuckledTo = args.Strap.Owner;
    }

    private void OnUnbuckled(Entity<SiriusDiseaseCarrierComponent> ent, ref UnbuckledEvent args)
    {
        if (ent.Comp.BuckledTo == args.Strap.Owner)
            ent.Comp.BuckledTo = null;
    }
}
