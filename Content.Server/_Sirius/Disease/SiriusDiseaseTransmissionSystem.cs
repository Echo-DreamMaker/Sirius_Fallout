// #Sirius Add: disease transmission from infected animals, traps and ingested food.
using System.Linq;
using Content.Server.Body.Systems;
using Content.Server.Chat.Systems;
using Content.Server.Nutrition;
using Content.Server.Nutrition.Components;
using Content.Shared._Misfits.Grab;
using Content.Shared._Sirius.Disease;
using Content.Shared._Sirius.Disease.Components;
using Content.Shared.Carrying;
using Content.Shared.Damage;
using Content.Shared.Medical;
using Content.Shared.Mobs.Systems;
using Content.Shared.Pulling.Events;
using Content.Shared.NPC.Components;
using Content.Shared.NPC.Systems;
using Content.Shared.Tag;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._Sirius.Disease;

/// <summary>
/// #Sirius Add: marks a fraction of animals as carriers on MapInit and pushes their diseases
/// onto characters they hit, scream at, trap or eat. Cause lists live in the disease prototypes.
/// </summary>
public sealed partial class SiriusDiseaseTransmissionSystem : EntitySystem
{
    // #Sirius Change: 15% -> 7.5% -> 3.75% of eligible animals become disease carriers.
    public const float CarrierChance = 0.0375f;

    /// <summary>#Sirius Add: how long a meal counts for folk cures after it is eaten.</summary>
    public const float FoodMemoryDuration = 30f;

    [Dependency] private readonly IPrototypeManager _proto = default!;
    [Dependency] private readonly IRobustRandom _random = default!;
    [Dependency] private readonly EntityLookupSystem _lookup = default!;
    [Dependency] private readonly NpcFactionSystem _factions = default!;
    [Dependency] private readonly TagSystem _tags = default!;
    [Dependency] private readonly BloodstreamSystem _blood = default!;
    [Dependency] private readonly MobStateSystem _mobState = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<EmoteEvent>(OnEmote);
        SubscribeLocalEvent<FoodComponent, BeforeFullyEatenEvent>(OnFoodEaten);
        // #Sirius Fix: MeleeHitEvent is directed at the weapon, so a broadcast subscription
        // never sees it. MeleeWeaponComponent is already taken by SpecialCombatSystem, so the
        // universal TransformComponent anchor catches both held weapons and bare hands.
        SubscribeLocalEvent<TransformComponent, MeleeHitEvent>(OnMeleeHit);
        // #Sirius Add: direct-contact infections (pick up, pull, grab) and topical treatment.
        SubscribeLocalEvent<SiriusDiseaseCarrierComponent, CarryDoAfterEvent>(OnCarry);
        SubscribeLocalEvent<SiriusDiseaseCarrierComponent, StartPullAttemptEvent>(OnStartPull);
        SubscribeLocalEvent<SiriusDiseaseCarrierComponent, GrabAttemptEvent>(OnGrabAttempt);
        // #Sirius Fix: healing is subscribed once by SiriusOrganInfectionSystem, which forwards
        // to HandleHealingDone. Two subscriptions on the same component/event crash EntityEventBus.
    }

    /// <summary>#Sirius Change: 3.75% of animals and wild ghouls become disease carriers on MapInit.</summary>
    public void TryMakeAnimalCarrier(EntityUid uid)
    {
        if (HasComp<SiriusDiseaseAnimalCarrierComponent>(uid))
            return;

        var prototype = MetaData(uid).EntityPrototype?.ID;
        var diseases = new List<ProtoId<SiriusDiseasePrototype>>();
        if (prototype is not null)
        {
            foreach (var (id, _, _) in AttackSources(prototype))
                if (!diseases.Contains(id))
                    diseases.Add(id);
            foreach (var (id, _, _) in ScreamSources(prototype))
                if (!diseases.Contains(id))
                    diseases.Add(id);
        }

        var animal = _factions.IsMember(uid, "WastelandAnimal")
                     || _factions.IsMember(uid, "WastelandInsect")
                     || _factions.IsMember(uid, "Feral")
                     || _factions.IsMember(uid, "Deathclaw");
        if (!animal && diseases.Count == 0)
            return;
        if (!_random.Prob(CarrierChance))
            return;

        // #Sirius Fix: маркер не networked — Dirty здесь only ASSERT в DebugOpt.
        var marker = AddComp<SiriusDiseaseAnimalCarrierComponent>(uid);
        marker.Diseases = diseases;
    }

    /// <summary>
    /// #Sirius Add: called by the single carrier damage subscriber in the organ infection system.
    /// </summary>
    public void HandleBodyDamaged(Entity<SiriusDiseaseCarrierComponent> ent, ref DamageChangedEvent args)
    {
        if (!args.DamageIncreased)
            return;

        var target = ent.Owner;
        var origin = args.Origin;
        // #Sirius Fix: источник урона мог быть удалён до обработки события — MetaData() на нём
        // бросает и роняет сервер.
        if (origin is not { } originUid || originUid == target || !EntityManager.EntityExists(originUid))
            return;

        var attackerPrototype = MetaData(originUid).EntityPrototype?.ID;
        if (attackerPrototype is not null)
        {
            // #Sirius Change: ordinary animal diseases need the 3.75% carrier marker; endemic ones
            // such as rabies roll their own (halved) chance on every bite from the right species.
            TryComp<SiriusDiseaseAnimalCarrierComponent>(originUid, out var marker);
            var diseaseSystem = EntitySystem.Get<SiriusDiseaseSystem>();
            foreach (var (id, chance, ignoreCarrier) in AttackSources(attackerPrototype))
            {
                if (!ignoreCarrier && (marker is null || !marker.Diseases.Contains(id)))
                    continue;

                diseaseSystem.TryInfect(target, id, chance);
            }
        }

        if (attackerPrototype is null)
            return;

        var traps = TrapSources(attackerPrototype).ToList();
        if (traps.Count == 0)
            return;

        var diseases = EntitySystem.Get<SiriusDiseaseSystem>();
        foreach (var (id, chance) in traps)
            diseases.TryInfect(target, id, chance);
    }

    private void OnEmote(ref EmoteEvent args)
    {
        if (args.Emote.ID != "Scream")
            return;

        // #Sirius Add: EmoteEvent has no entity, so scan screaming carriers by proximity.
        var markerQuery = AllEntityQuery<SiriusDiseaseAnimalCarrierComponent>();
        while (markerQuery.MoveNext(out var uid, out var marker))
        {
            var prototype = MetaData(uid).EntityPrototype?.ID;
            if (prototype is null || marker.Diseases.Count == 0)
                continue;

            foreach (var (id, chance, radius) in ScreamSources(prototype))
            {
                if (!marker.Diseases.Contains(id))
                    continue;

                foreach (var target in _lookup.GetEntitiesInRange<SiriusDiseaseCarrierComponent>(
                             Transform(uid).Coordinates, radius))
                {
                    if (target.Owner == uid)
                        continue;
                    EntitySystem.Get<SiriusDiseaseSystem>().TryInfect(target.Owner, id, chance);
                }
            }
        }
    }

    /// <summary>
    /// #Sirius Add: bare-handed melee spreads a virus only to the entities actually hit.
    /// Unlike the generic virus radius, this ignores masks and never travels through the air.
    /// </summary>
    private void OnMeleeHit(Entity<TransformComponent> weapon, ref MeleeHitEvent args)
    {
        if (!args.IsHit || args.HitEntities.Count == 0)
            return;
        if (!SiriusDiseaseMeleeHelper.IsBareHands(EntityManager, args.User, args.Weapon))
            return;
        if (!TryComp<SiriusDiseaseCarrierComponent>(args.User, out var carrier))
            return;

        var diseaseSystem = EntitySystem.Get<SiriusDiseaseSystem>();
        foreach (var (id, instance) in carrier.Diseases)
        {
            if (!_proto.TryIndex(id, out var disease))
                continue;

            foreach (var effect in disease.Effects)
            {
                float chance;
                switch (effect)
                {
                    case SiriusDiseaseMeleeSpreadEffect melee:
                        chance = melee.Chance;
                        break;
                    case SiriusDiseaseContactSpreadEffect contact:
                        chance = contact.Chance;
                        break;
                    default:
                        continue;
                }

                if (effect.Stages.Count > 0 && !effect.Stages.Contains(instance.Stage))
                    continue;

                foreach (var target in args.HitEntities)
                {
                    if (target == args.User)
                        continue;
                    diseaseSystem.TryInfect(target, id, chance);
                }
            }
        }
    }

    /// <summary>
    /// #Sirius Add: being picked up is close contact for both the carrier and the carried.
    /// </summary>
    private void OnCarry(Entity<SiriusDiseaseCarrierComponent> carried, ref CarryDoAfterEvent args)
    {
        if (args.Cancelled || args.User == carried.Owner)
            return;

        TryContactSpread(args.User, carried.Owner);
        TryContactSpread(carried.Owner, args.User);
    }

    /// <summary>#Sirius Add: starting a pull puts the two mobs in contact.</summary>
    private void OnStartPull(EntityUid uid, SiriusDiseaseCarrierComponent component, StartPullAttemptEvent args)
    {
        TryContactSpread(args.Puller, args.Pulled);
        TryContactSpread(args.Pulled, args.Puller);
    }

    /// <summary>#Sirius Add: Misfits grab escalation is another close-contact interaction.</summary>
    private void OnGrabAttempt(Entity<SiriusDiseaseCarrierComponent> target, ref GrabAttemptEvent args)
    {
        TryContactSpread(args.Puller, args.Target);
        TryContactSpread(args.Target, args.Puller);
    }

    /// <summary>#Sirius Add: finishing a healing DoAfter arms topical cures or transfuses blood.</summary>
    public void HandleHealingDone(Entity<SiriusDiseaseCarrierComponent> target, ref HealingDoAfterEvent args)
    {
        if (args.Cancelled || args.Used is not { } used)
            return;

        if (_tags.HasTag(used, "Ointment"))
            HandleTopicalTreatment(target.Owner, target.Comp);

        HandleTransfusion(target.Owner, used);
    }

    /// <summary>#Sirius Add: public hook so tests can simulate finishing a topical DoAfter.</summary>
    public void HandleTopicalTreatment(EntityUid target, SiriusDiseaseCarrierComponent? carrier = null)
    {
        if (!TryComp(target, out carrier))
            return;

        carrier.OintmentMemorySeconds = 10f;
    }

    /// <summary>
    /// #Sirius Add: a tagged blood pack replaces the recipient's blood with the mutating
    /// reagent and rolls every virus that declares that transfusion as a source.
    /// </summary>
    public void HandleTransfusion(EntityUid target, EntityUid used)
    {
        if (!_mobState.IsAlive(target))
            return;

        var diseaseSystem = EntitySystem.Get<SiriusDiseaseSystem>();
        foreach (var (id, chance, reagent) in TransfusionSources(used))
        {
            _blood.ChangeBloodReagent(target, reagent);
            diseaseSystem.TryInfect(target, id, chance);
        }
    }

    /// <summary>
    /// #Sirius Add: roll every active contact-spread disease from one participant onto the other.
    /// Dead carriers do not infect anyone.
    /// </summary>
    private void TryContactSpread(EntityUid source, EntityUid target)
    {
        if (source == target || !_mobState.IsAlive(source) || !_mobState.IsAlive(target))
            return;
        if (!TryComp<SiriusDiseaseCarrierComponent>(source, out var carrier))
            return;

        var diseaseSystem = EntitySystem.Get<SiriusDiseaseSystem>();
        foreach (var (id, instance) in carrier.Diseases)
        {
            if (!_proto.TryIndex(id, out var disease))
                continue;

            foreach (var effect in disease.Effects)
            {
                if (effect is not SiriusDiseaseContactSpreadEffect contact)
                    continue;
                if (effect.Stages.Count > 0 && !effect.Stages.Contains(instance.Stage))
                    continue;

                diseaseSystem.TryInfect(target, id, contact.Chance);
            }
        }
    }

    private void OnFoodEaten(Entity<FoodComponent> food, ref BeforeFullyEatenEvent args)
    {
        if (!TryComp<SiriusDiseaseCarrierComponent>(args.User, out var carrier))
            return;

        // #Sirius Add: remember both the exact food and the Soup tag used by folk cures.
        var prototype = MetaData(food.Owner).EntityPrototype?.ID;
        if (prototype is not null)
            carrier.RecentlyEatenFoods.Add(prototype);
        if (_tags.HasTag(food.Owner, "Soup"))
            carrier.RecentlyEatenFoods.Add("Soup");

        carrier.FoodMemorySeconds = FoodMemoryDuration;
    }

    private IEnumerable<(ProtoId<SiriusDiseasePrototype> Id, float Chance, bool IgnoreCarrier)> AttackSources(string creature)
    {
        foreach (var disease in _proto.EnumeratePrototypes<SiriusDiseasePrototype>())
        {
            foreach (var source in disease.Sources)
            {
                if (source is SiriusAnimalAttackSource attack && attack.Creatures.Contains(creature))
                    yield return (disease.ID, source.Chance, attack.IgnoreCarrier);
            }
        }
    }

    private IEnumerable<(ProtoId<SiriusDiseasePrototype> Id, float Chance, float Radius)> ScreamSources(string creature)
    {
        foreach (var disease in _proto.EnumeratePrototypes<SiriusDiseasePrototype>())
        {
            foreach (var source in disease.Sources)
            {
                if (source is SiriusAnimalScreamSource scream && scream.Creatures.Contains(creature))
                    yield return (disease.ID, source.Chance, scream.Radius);
            }
        }
    }

    private IEnumerable<(ProtoId<SiriusDiseasePrototype> Id, float Chance)> TrapSources(string trap)
    {
        foreach (var disease in _proto.EnumeratePrototypes<SiriusDiseasePrototype>())
        {
            foreach (var source in disease.Sources)
            {
                if (source is SiriusSpikeTrapSource spikes && spikes.Prototypes.Contains(trap))
                    yield return (disease.ID, source.Chance);
            }
        }
    }

    private IEnumerable<(ProtoId<SiriusDiseasePrototype> Id, float Chance, string Reagent)> TransfusionSources(EntityUid used)
    {
        foreach (var disease in _proto.EnumeratePrototypes<SiriusDiseasePrototype>())
        {
            foreach (var source in disease.Sources)
            {
                if (source is not SiriusTransfusionSource transfusion)
                    continue;
                if (!transfusion.Tags.Any(tag => _tags.HasTag(used, tag)))
                    continue;

                yield return (disease.ID, source.Chance, transfusion.Reagent);
            }
        }
    }
}
