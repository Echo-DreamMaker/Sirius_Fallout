// #Misfits Add - Weapon durability.
//
// Data model:
//   * Every fitted part (grip/bolt/barrel/stock/drive/optics) carries a
//     WeaponPartDurabilityComponent whose Current survives assembly and
//     disassembly, because construction moves the part entity itself.
//   * The receiver/frame is the weapon body, so its health lives on the
//     weapon's WeaponDurabilityComponent and is copied across the entity swap
//     construction performs (see WeaponDurabilityConstructionSystem).
//   * Non-modular weapons (map-spawned guns, melee) carry all of their
//     durability on the body and use the monolithic wear/feature fields.
//   * Total/TotalMax are cached sums of body + fitted parts.
//
// Wear is server-authoritative: the shared shoot/melee/throw events also run on
// the client for prediction, so mutation is guarded with IsServer. What the
// client needs in order to predict consistently (spread and melee damage) is
// derived from damaged parts and pushed out as networked multipliers.
using System.Linq;
using System.Numerics;
using Content.Shared.Containers;
using Content.Shared.Damage;
using Content.Shared.Examine;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Popups;
using Content.Shared.Throwing;
using Content.Shared.Weapons.Melee.Events;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Events;
using Content.Shared.Weapons.Ranged.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Network;
using Robust.Shared.Random;

namespace Content.Shared._Sirius.Weapons.Durability;

public sealed partial class SharedWeaponDurabilitySystem : EntitySystem
{
    private const string StockContainer = "craft_stock";
    private const string GripContainer = "craft_grip";
    private const string MagazineContainer = "gun_magazine";
    private const string CraftMagazineContainer = "craft_magazine";

    // Fraction of the barrel's per-shot wear that is recoverable.
    private const float BarrelDeferredFraction = 0.9f;

    // Drawback thresholds, keyed to a part's (or the body's) remaining ratio.
    private const float LowThreshold = 0.5f;
    private const float CriticalThreshold = 0.25f;

    // Spread can only be seen as a multiplier of the base gun angles.
    private const float LowSpreadMultiplier = 1.5f;
    private const float CriticalSpreadMultiplier = 2f;

    [Dependency] private readonly SharedContainerSystem _container = default!;
    [Dependency] private readonly SharedHandsSystem _hands = default!;
    [Dependency] private readonly SharedGunSystem _gun = default!;
    [Dependency] private readonly INetManager _net = default!;
    [Dependency] private readonly IRobustRandom _random = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;

    private readonly List<(EntityUid Uid, WeaponPartDurabilityComponent Comp)> _parts = new();
    private readonly List<WeaponPartDestroyedEvent> _destroyedParts = new();

    public override void Initialize()
    {
        SubscribeLocalEvent<WeaponDurabilityComponent, ComponentInit>(OnWeaponInit);
        // #Sirius Fix - map-loaded weapons lose the prototype's craft_* containers
        // (see OnWeaponStartup), so restore them before ContainerFill runs.
        SubscribeLocalEvent<WeaponDurabilityComponent, ComponentStartup>(OnWeaponStartup);
        SubscribeLocalEvent<WeaponDurabilityComponent, MapInitEvent>(OnWeaponMapInit,
            after: new[] { typeof(ContainerFillSystem) });
        SubscribeLocalEvent<WeaponPartDurabilityComponent, ComponentInit>(OnPartInit);

        SubscribeLocalEvent<WeaponDurabilityComponent, BeforeDamageChangedEvent>(OnBeforeDamage);
        SubscribeLocalEvent<WeaponDurabilityComponent, AttemptShootEvent>(OnAttemptShoot);
        SubscribeLocalEvent<WeaponDurabilityComponent, AmmoShotEvent>(OnAmmoShot);
        SubscribeLocalEvent<WeaponDurabilityComponent, GunRefreshModifiersEvent>(OnGunRefreshModifiers);
        SubscribeLocalEvent<WeaponDurabilityComponent, ActivateInWorldEvent>(OnRack);
        SubscribeLocalEvent<WeaponDurabilityComponent, UseInHandEvent>(OnRack);

        SubscribeLocalEvent<WeaponDurabilityComponent, MeleeHitEvent>(OnMeleeHit);
        SubscribeLocalEvent<WeaponDurabilityComponent, GetMeleeDamageEvent>(OnGetMeleeDamage);
        SubscribeLocalEvent<WeaponDurabilityComponent, ThrowDoHitEvent>(OnThrowDoHit);

        SubscribeLocalEvent<WeaponDurabilityComponent, ExaminedEvent>(OnExamine);
        SubscribeLocalEvent<WeaponPartDurabilityComponent, ExaminedEvent>(OnPartExamine);

        // #Misfits Add - Repair interactions (tape/glue/welder/cleaning rod/whetstone).
        SubscribeLocalEvent<WeaponDurabilityComponent, InteractUsingEvent>(OnRepairInteract);
        SubscribeLocalEvent<WeaponPartDurabilityComponent, InteractUsingEvent>(OnPartRepairInteract);
        SubscribeLocalEvent<WeaponDurabilityComponent, WeaponCleaningRodRepairDoAfterEvent>(OnRodRepairFinished);
        // #Misfits Fix - the barrel can be swabbed while it is out of the weapon.
        SubscribeLocalEvent<WeaponPartDurabilityComponent, WeaponCleaningRodRepairDoAfterEvent>(OnPartRodRepairFinished);
        // #Misfits Add - tape/glue take a few seconds to apply to a loose part.
        SubscribeLocalEvent<WeaponPartDurabilityComponent, WeaponPartRepairDoAfterEvent>(OnLoosePartRepairFinished);
    }

    private void OnWeaponInit(EntityUid uid, WeaponDurabilityComponent comp, ComponentInit args)
    {
        if (float.IsNaN(comp.FrameCurrent))
            comp.FrameCurrent = comp.FrameMax;
    }

    private void OnPartInit(EntityUid uid, WeaponPartDurabilityComponent comp, ComponentInit args)
    {
        if (float.IsNaN(comp.Current))
            comp.Current = comp.Max;
    }

    /// <summary>
    ///     #Sirius Fix - map-saved entities carry their own ContainerContainer data,
    ///     which overrides the prototype's one wholesale (EntityDeserializer combines
    ///     the two mappings and the map value wins for the "containers" key). Weapons
    ///     baked into a map before they became modular therefore load with only the
    ///     six gun_* slots: the craft_* containers are gone, ContainerFill cannot seat
    ///     the factory parts, and OnAttemptShoot cancels every server-side shot while
    ///     the client still predicts it - phantom ammo, full-looking magazine, no damage.
    ///     Recreate the containers the prototype's ContainerFill expects. ComponentStartup
    ///     runs before MapInit, so the parts are in place by the time ContainerFill and
    ///     the durability recompute below run.
    /// </summary>
    private void OnWeaponStartup(EntityUid uid, WeaponDurabilityComponent comp, ComponentStartup args)
    {
        if (!comp.Modular)
            return;

        // #Sirius Fix: map data can replace ContainerContainer wholesale. Do not
        // require ContainerFill to recreate construction slots: saved/mapInit
        // weapons may have no ContainerFill callback at all.
        if (TryComp(uid, out ContainerFillComponent? fill))
        {
            foreach (var containerId in fill.Containers.Keys)
            {
                if (!containerId.StartsWith("craft_", StringComparison.Ordinal))
                    continue;

                if (_container.TryGetContainer(uid, containerId, out _))
                    continue;

                _container.MakeContainer<Container>(uid, containerId);
            }
        }

        // #Sirius Fix - a detachable magazine needs its construction slot even
        // when the prototype's ContainerFill does not seed it (the American 180
        // fills only grip/bolt/barrel). Map-saved weapons can lose that slot too,
        // and construction then has nowhere to put the magazine while stripping.
        if (_container.TryGetContainer(uid, MagazineContainer, out _)
            && !_container.TryGetContainer(uid, CraftMagazineContainer, out _))
        {
            _container.MakeContainer<Container>(uid, CraftMagazineContainer);
        }
    }

    private void OnWeaponMapInit(EntityUid uid, WeaponDurabilityComponent comp, MapInitEvent args)
    {
        // ContainerFillSystem normally runs immediately before us, but map-saved
        // mapInit entities can skip its callback. Never leave a modular gun
        // without its vital parts: a server-side missing-part cancellation after
        // local ammo prediction creates a phantom round with no damage.
        // #Sirius Fix: restore factory parts after construction slots exist.
        if (_net.IsServer && comp.Modular)
            EnsureFactoryParts(uid);

        Recompute(uid, comp);

        if (_net.IsServer)
            UpdateModifiers(uid, comp);
    }

    /// <summary>
    /// Recreates missing factory parts for modular weapons whose map data or
    /// saved mapInit state suppressed ContainerFillSystem. Existing parts are
    /// never duplicated, and player-fitted/custom parts are left untouched.
    /// </summary>
    private void EnsureFactoryParts(EntityUid uid)
    {
        if (!TryComp(uid, out ContainerFillComponent? fill))
            return;

        var coords = new EntityCoordinates(uid, Vector2.Zero);
        foreach (var (containerId, prototypes) in fill.Containers)
        {
            if (!containerId.StartsWith("craft_", StringComparison.Ordinal) || prototypes.Count == 0)
                continue;

            var container = _container.TryGetContainer(uid, containerId, out var existing)
                ? existing
                : _container.MakeContainer<Container>(uid, containerId);

            // A map may already contain fitted parts, or ContainerFillSystem may
            // already have run. Only fill empty construction slots.
            if (container.ContainedEntities.Count > 0)
                continue;

            foreach (var proto in prototypes)
            {
                var part = Spawn(proto.Id, coords);
                if (_container.Insert(part, container))
                    continue;

                QueueDel(part);
            }
        }
    }

    #region Damage intake

    private void OnBeforeDamage(EntityUid uid, WeaponDurabilityComponent comp, ref BeforeDamageChangedEvent args)
    {
        var amount = args.Damage.GetTotal().Float();
        if (amount <= 0f)
            return;

        GetParts(uid, _parts);

        var share = amount / (_parts.Count + 1);

        comp.FrameCurrent = MathF.Max(0f, comp.FrameCurrent - share);
        foreach (var (partUid, part) in _parts)
            part.Current = MathF.Max(0f, part.Current - share);

        AfterWear(uid, comp);

        // The weapon never accumulates ordinary damage; it only wears parts.
        args.Cancelled = true;
    }

    #endregion

    #region Shooting

    private void OnAttemptShoot(EntityUid uid, WeaponDurabilityComponent comp, ref AttemptShootEvent args)
    {
        // A jam already known to the client cancels deterministically on both sides.
        if (comp.Jammed)
        {
            args.Cancelled = true;
            args.Message = Loc.GetString("misfits-weapon-jammed");
            return;
        }

        if (!_net.IsServer)
            return;

        // Map-loaded weapons can reach shot validation with restored containers
        // but no factory parts. Materialize them before checking vital roles.
        // #Sirius Fix: do not cancel a locally predicted shot just because
        // ContainerFill was skipped for a saved mapInit entity.
        if (comp.Modular)
        {
            EnsureFactoryParts(uid);
            Recompute(uid, comp);
            UpdateModifiers(uid, comp);
        }

        GetParts(uid, _parts);

        if (comp.Modular)
        {
            // #Misfits Fix - modular energy weapons carry no barrel part at
            // all (their receivers only take drive/bolt/optics/stock), so
            // requiring a Barrel here cancelled every shot server-side while
            // the client still predicted the beam. A barrel-less modular
            // weapon aims through its optics instead.
            if (!HasPart(_parts, WeaponPartRole.Barrel) && !HasPart(_parts, WeaponPartRole.Optics))
            {
                args.Cancelled = true;
                args.Message = Loc.GetString("misfits-weapon-no-barrel");
                return;
            }

            if (!HasPart(_parts, WeaponPartRole.Bolt))
            {
                args.Cancelled = true;
                args.Message = Loc.GetString("misfits-weapon-no-bolt");
                return;
            }
        }

        var jamRatio = comp.Modular
            ? PartRatio(_parts, WeaponPartRole.Bolt)
            : HasFeature(comp, WeaponFeatures.Jam) ? Ratio(comp) : 1f;

        var chance = FeatureChance(args.User, JamChance(jamRatio));
        if (chance > 0f && _random.Prob(chance))
        {
            comp.Jammed = true;
            Dirty(uid, comp);
            args.Cancelled = true;
            args.Message = Loc.GetString("misfits-weapon-jammed");
        }
    }

    private void OnAmmoShot(EntityUid uid, WeaponDurabilityComponent comp, AmmoShotEvent args)
    {
        if (!_net.IsServer)
            return;

        GetParts(uid, _parts);

        if (comp.Modular)
        {
            var noStock = HasStockSlot(uid) && !HasPart(_parts, WeaponPartRole.Stock);
            comp.FrameCurrent = MathF.Max(0f, comp.FrameCurrent - (noStock ? 1.5f : 0.5f));

            foreach (var (_, part) in _parts)
            {
                var wear = PartShotWear(part.Role, noStock);
                part.Current = MathF.Max(0f, part.Current - wear);

                if (part.Role is WeaponPartRole.Barrel or WeaponPartRole.Optics)
                    part.Deferred += wear * BarrelDeferredFraction;
            }
        }
        else
        {
            comp.FrameCurrent = MathF.Max(0f, comp.FrameCurrent - comp.ShotWear);
        }

        // A worn/replaced grip can slip out of the user's hands.
        // #Misfits Fix - modular energy weapons integrate the grip into the
        // frame (no craft_grip slot at all); reading their absent grip part
        // as ratio 0 made every shot a coin flip on dropping the weapon
        // once lasers could actually fire server-side.
        var dropRatio = comp.Modular
            ? HasGripSlot(uid) ? PartRatio(_parts, WeaponPartRole.Grip) : 1f
            : HasFeature(comp, WeaponFeatures.Drop) ? Ratio(comp) : 1f;

        var dropChance = FeatureChance(GetHolder(uid), DropChance(dropRatio));
        if (dropChance > 0f && _random.Prob(dropChance))
            Drop(uid);

        AfterWear(uid, comp);
    }

    private void OnRack(EntityUid uid, WeaponDurabilityComponent comp, ActivateInWorldEvent args)
    {
        ClearJam(uid, comp);
    }

    private void OnRack(EntityUid uid, WeaponDurabilityComponent comp, UseInHandEvent args)
    {
        ClearJam(uid, comp);
    }

    private void ClearJam(EntityUid uid, WeaponDurabilityComponent comp)
    {
        if (!comp.Jammed || !_net.IsServer)
            return;

        comp.Jammed = false;
        Dirty(uid, comp);
    }

    #endregion

    #region Spread

    private void OnGunRefreshModifiers(EntityUid uid, WeaponDurabilityComponent comp, ref GunRefreshModifiersEvent args)
    {
        if (comp.SpreadMultiplier <= 1f)
            return;

        args.MinAngle *= comp.SpreadMultiplier;
        args.MaxAngle *= comp.SpreadMultiplier;
        args.AngleIncrease *= comp.SpreadMultiplier;
    }

    #endregion

    #region Melee / throwing

    private void OnMeleeHit(EntityUid uid, WeaponDurabilityComponent comp, MeleeHitEvent args)
    {
        if (!_net.IsServer || !args.IsHit)
            return;

        GetParts(uid, _parts);

        if (comp.Modular)
        {
            comp.FrameCurrent = MathF.Max(0f, comp.FrameCurrent - 1f);
            foreach (var (_, part) in _parts)
            {
                var wear = part.Role == WeaponPartRole.Stock ? 2f : 1f;
                part.Current = MathF.Max(0f, part.Current - wear);
            }
        }
        else
        {
            comp.FrameCurrent = MathF.Max(0f, comp.FrameCurrent - comp.MeleeWear);
            if (comp.Recoverable)
                comp.Deferred += comp.MeleeWear * BarrelDeferredFraction;
        }

        // #Misfits Fix - same grip-slot guard as the shot path: modular energy
        // weapons have no craft_grip container, so an absent grip part must not
        // read as a destroyed one here either.
        var dropRatio = comp.Modular
            ? HasGripSlot(uid) ? PartRatio(_parts, WeaponPartRole.Grip) : 1f
            : HasFeature(comp, WeaponFeatures.Drop) ? Ratio(comp) : 1f;

        var dropChance = FeatureChance(args.User, DropChance(dropRatio));
        if (dropChance > 0f && _random.Prob(dropChance))
            Drop(uid);

        AfterWear(uid, comp);
    }

    private void OnGetMeleeDamage(EntityUid uid, WeaponDurabilityComponent comp, ref GetMeleeDamageEvent args)
    {
        if (comp.DamageMultiplier < 1f)
            args.Damage *= comp.DamageMultiplier;
    }

    private void OnThrowDoHit(EntityUid uid, WeaponDurabilityComponent comp, ThrowDoHitEvent args)
    {
        if (!_net.IsServer)
            return;

        GetParts(uid, _parts);

        if (comp.Modular)
        {
            var noStock = HasStockSlot(uid) && !HasPart(_parts, WeaponPartRole.Stock);
            comp.FrameCurrent = MathF.Max(0f, comp.FrameCurrent - (noStock ? 2f : 1f));

            foreach (var (_, part) in _parts)
            {
                var wear = part.Role == WeaponPartRole.Stock ? 2f : (noStock ? 2f : 1f);
                part.Current = MathF.Max(0f, part.Current - wear);
            }
        }
        else
        {
            comp.FrameCurrent = MathF.Max(0f, comp.FrameCurrent - comp.ThrowWear);
        }

        AfterWear(uid, comp);
    }

    #endregion

    #region Examine

    private void OnExamine(EntityUid uid, WeaponDurabilityComponent comp, ExaminedEvent args)
    {
        if (!_net.IsServer || comp.TotalMax <= 0f)
            return;

        var ratio = comp.Total / comp.TotalMax;
        args.PushMarkup(Loc.GetString("misfits-weapon-durability-examine",
            ("state", Loc.GetString(WeaponDurabilityCondition.StateKey(ratio))),
            ("color", WeaponDurabilityCondition.StateColor(ratio))));
    }

    private void OnPartExamine(EntityUid uid, WeaponPartDurabilityComponent comp, ExaminedEvent args)
    {
        if (!_net.IsServer || comp.Max <= 0f)
            return;

        var ratio = MathHelper.Clamp01(comp.Current / comp.Max);
        args.PushMarkup(Loc.GetString("misfits-weapon-part-examine",
            ("state", Loc.GetString(WeaponDurabilityCondition.StateKey(ratio))),
            ("color", WeaponDurabilityCondition.StateColor(ratio))));

        // Only the barrel (and, on barrel-less energy weapons, the optics)
        // takes recoverable fouling, and a cleaning rod is the only thing
        // that puts it back.
        // #Misfits Fix - optics on barrel-less modular energy weapons take the
        // same recoverable shot fouling, so they show it too.
        if (comp.Role is not (WeaponPartRole.Barrel or WeaponPartRole.Optics) || comp.Deferred <= 0f)
            return;

        var fouledKey = comp.Role == WeaponPartRole.Optics
            ? "misfits-weapon-part-examine-fouled-optics"
            : "misfits-weapon-part-examine-fouled";
        args.PushMarkup(Loc.GetString(fouledKey));
    }

    #endregion

    #region Core

    /// <summary>
    ///     Carries body health across the entity swap construction performs when
    ///     a weapon is built up or stripped down. Called by
    ///     WeaponDurabilityConstructionSystem (construction events are
    ///     server-only).
    /// </summary>
    public void TransferFrame(EntityUid old, EntityUid @new)
    {
        if (!TryComp<WeaponDurabilityComponent>(old, out var oldComp))
            return;

        var @newComp = EnsureComp<WeaponDurabilityComponent>(@new);
        @newComp.FrameMax = oldComp.FrameMax;
        @newComp.FrameCurrent = oldComp.FrameCurrent;
        @newComp.Jammed = oldComp.Jammed;

        // The containers have already moved to the new entity by the time this
        // is called, so the totals can be refreshed right away.
        Recompute(@new, @newComp);
        UpdateModifiers(@new, @newComp);
    }

    private void AfterWear(EntityUid uid, WeaponDurabilityComponent comp)
    {
        var weaponReplaced = DestroyWornParts(uid);

        // #Sirius Change - a broken stock can swap the weapon entity through
        // construction. The new entity has had the durability transferred to it;
        // recomputing the old one here would dirty an entity queued for deletion.
        if (weaponReplaced)
            return;

        Recompute(uid, comp);
        UpdateModifiers(uid, comp);
        TryCollapse(uid, comp);
    }

    /// <summary>
    ///     Removes any fitted part worn down to zero and lets the server decide
    ///     what the destruction means: a stock swaps the weapon to its NoStock
    ///     prototype, while any other failure spills the gun and deletes it.
    /// </summary>
    /// <returns>True when a handler replaced the weapon entity.</returns>
    private bool DestroyWornParts(EntityUid uid)
    {
        if (!TryComp<ContainerManagerComponent>(uid, out var manager))
            return false;

        _destroyedParts.Clear();

        foreach (var container in manager.Containers.Values.ToArray())
        {
            foreach (var contained in container.ContainedEntities.ToArray())
            {
                if (!TryComp<WeaponPartDurabilityComponent>(contained, out var part) || part.Current > 0f)
                    continue;

                _container.Remove(contained, container, reparent: true);
                _destroyedParts.Add(new WeaponPartDestroyedEvent(uid, contained, part.Role, part.BurstDamage));
                QueueDel(contained);
            }
        }

        if (_destroyedParts.Count == 0)
            return false;

        // A barrel must burst before a simultaneous stock swap replaces the
        // weapon entity; the stock comes last so the swap still has a target.
        _destroyedParts.Sort((left, right) => DestructionPriority(left.Role).CompareTo(DestructionPriority(right.Role)));

        // #Sirius Fix - a destroyed non-stock part makes the receiver unusable.
        // Do not also swap it to a stockless variant when the same wear tick
        // destroyed both the stock and something vital.
        var fatal = false;
        foreach (var ev in _destroyedParts)
        {
            if (ev.Role == WeaponPartRole.Stock)
                continue;

            fatal = true;
            break;
        }

        var weaponReplaced = false;
        foreach (var ev in _destroyedParts)
        {
            if (fatal && ev.Role == WeaponPartRole.Stock)
                continue;

            RaiseLocalEvent(uid, ev);
            weaponReplaced |= ev.Handled;
        }

        return weaponReplaced;
    }

    private static int DestructionPriority(WeaponPartRole role)
    {
        return role switch
        {
            WeaponPartRole.Barrel => 0,
            WeaponPartRole.Stock => 2,
            _ => 1,
        };
    }

    private void Drop(EntityUid uid)
    {
        if (!_net.IsServer)
            return;

        var holder = Transform(uid).ParentUid;
        if (holder.IsValid())
            _hands.TryDrop(holder, uid, checkActionBlocker: false);
    }

    private void UpdateModifiers(EntityUid uid, WeaponDurabilityComponent comp)
    {
        float spread;
        float damage;

        if (comp.Modular)
        {
            GetParts(uid, _parts);
            // #Misfits Fix - barrel-less modular weapons (energy guns) aim
            // through their optics: reading the absent Barrel role here
            // computed a 0 ratio and doubled their spread out of the box.
            var spreadRole = HasPart(_parts, WeaponPartRole.Barrel)
                ? WeaponPartRole.Barrel
                : WeaponPartRole.Optics;
            spread = SpreadMultiplier(PartRatio(_parts, spreadRole));
            damage = 1f;
        }
        else
        {
            spread = HasFeature(comp, WeaponFeatures.Spread) ? SpreadMultiplier(Ratio(comp)) : 1f;
            damage = HasFeature(comp, WeaponFeatures.DamageDown) ? DamageMultiplier(Ratio(comp)) : 1f;
        }

        if (MathHelper.CloseTo(comp.SpreadMultiplier, spread) && MathHelper.CloseTo(comp.DamageMultiplier, damage))
            return;

        comp.SpreadMultiplier = spread;
        comp.DamageMultiplier = damage;
        Dirty(uid, comp);

        if (TryComp<GunComponent>(uid, out _))
            _gun.RefreshModifiers(uid);
    }

    private void Recompute(EntityUid uid, WeaponDurabilityComponent comp)
    {
        GetParts(uid, _parts);

        var total = comp.FrameCurrent;
        var max = comp.FrameMax;
        foreach (var (_, part) in _parts)
        {
            total += part.Current;
            max += part.Max;
        }

        comp.Total = MathF.Max(0f, total);
        comp.TotalMax = max;
    }

    private void TryCollapse(EntityUid uid, WeaponDurabilityComponent comp)
    {
        if (comp.FrameCurrent > 0f && comp.Total > 0f)
            return;

        if (TryComp<ContainerManagerComponent>(uid, out var manager))
        {
            foreach (var container in manager.Containers.Values.ToArray())
                _container.EmptyContainer(container);
        }

        QueueDel(uid);
    }

    private void GetParts(EntityUid uid, List<(EntityUid Uid, WeaponPartDurabilityComponent Comp)> buffer)
    {
        buffer.Clear();

        if (!TryComp<ContainerManagerComponent>(uid, out var manager))
            return;

        foreach (var container in manager.Containers.Values)
        {
            foreach (var contained in container.ContainedEntities)
            {
                if (TryComp<WeaponPartDurabilityComponent>(contained, out var part))
                    buffer.Add((contained, part));
            }
        }
    }

    private bool HasStockSlot(EntityUid uid)
    {
        return _container.TryGetContainer(uid, StockContainer, out _);
    }

    private bool HasGripSlot(EntityUid uid)
    {
        return _container.TryGetContainer(uid, GripContainer, out _);
    }

    private static bool HasPart(List<(EntityUid Uid, WeaponPartDurabilityComponent Comp)> parts, WeaponPartRole role)
    {
        foreach (var (_, part) in parts)
        {
            if (part.Role == role)
                return true;
        }

        return false;
    }

    private static float PartRatio(List<(EntityUid Uid, WeaponPartDurabilityComponent Comp)> parts, WeaponPartRole role)
    {
        foreach (var (_, part) in parts)
        {
            if (part.Role == role && part.Max > 0f)
                return MathHelper.Clamp01(part.Current / part.Max);
        }

        // No part of this role fitted: treat it as entirely worn.
        return 0f;
    }

    private static float Ratio(WeaponDurabilityComponent comp)
    {
        return comp.FrameMax <= 0f ? 0f : MathHelper.Clamp01(comp.FrameCurrent / comp.FrameMax);
    }

    private static bool HasFeature(WeaponDurabilityComponent comp, WeaponFeatures feature)
    {
        return (comp.Features & feature) != 0;
    }

    private static float DropChance(float ratio)
    {
        if (ratio < CriticalThreshold)
            return 0.5f;
        if (ratio < LowThreshold)
            return 0.25f;
        return 0f;
    }

    private static float JamChance(float ratio)
    {
        if (ratio < CriticalThreshold)
            return 0.4f;
        if (ratio < LowThreshold)
            return 0.2f;
        return 0f;
    }

    private static float SpreadMultiplier(float ratio)
    {
        if (ratio < CriticalThreshold)
            return CriticalSpreadMultiplier;
        if (ratio < LowThreshold)
            return LowSpreadMultiplier;
        return 1f;
    }

    private static float DamageMultiplier(float ratio)
    {
        if (ratio < CriticalThreshold)
            return 0.5f;
        if (ratio < LowThreshold)
            return 0.75f;
        return 1f;
    }

    private static float PartShotWear(WeaponPartRole role, bool noStock)
    {
        return role switch
        {
            WeaponPartRole.Barrel or WeaponPartRole.Optics => 2f,
            WeaponPartRole.Stock => 1f,
            _ => noStock ? 1.5f : 0.5f,
        };
    }

    #endregion
}
