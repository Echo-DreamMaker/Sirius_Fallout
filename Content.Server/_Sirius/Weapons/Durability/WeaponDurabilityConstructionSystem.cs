// #Misfits Add - Server half of the weapon durability system.
//
// Construction swaps the weapon entity for a different prototype when it is
// built up or stripped down, so the body's durability has to be carried across
// by hand. The construction event is server-only, hence this little system
// living on the server while the rest of the logic is shared.
using Content.Server.Construction;
using Content.Server.Construction.Completions;
using Content.Server.Explosion.EntitySystems;
using Content.Shared._Sirius.Weapons.Durability;
using Content.Shared.Damage;
using Content.Shared.Hands.EntitySystems;
using Robust.Server.Containers;
using Robust.Shared.Containers;

namespace Content.Server._Sirius.Weapons.Durability;

public sealed class WeaponDurabilityConstructionSystem : EntitySystem
{
    [Dependency] private readonly ConstructionSystem _construction = default!;
    [Dependency] private readonly ContainerSystem _container = default!;
    [Dependency] private readonly DamageableSystem _damageable = default!;
    [Dependency] private readonly ExplosionSystem _explosion = default!;
    [Dependency] private readonly SharedHandsSystem _hands = default!;
    [Dependency] private readonly SharedWeaponDurabilitySystem _durability = default!;

    public override void Initialize()
    {
        SubscribeLocalEvent<ConstructionChangeEntityEvent>(OnConstructionChangeEntity);
        SubscribeLocalEvent<WeaponDurabilityComponent, WeaponPartDestroyedEvent>(OnWeaponPartDestroyed);
    }

    private void OnConstructionChangeEntity(ConstructionChangeEntityEvent args)
    {
        _durability.TransferFrame(args.Old, args.New);
    }

    /// <summary>
    ///     #Sirius Add - applies the consequence of a part reaching zero. A
    ///     broken stock follows the saw edge to the weapon's NoStock prototype.
    ///     Any other failure makes the receiver unusable: a barrel burst hurts
    ///     the holder first, then every remaining part, the magazine, the
    ///     chambered round and any attachments are dropped and the weapon
    ///     itself is deleted.
    /// </summary>
    private void OnWeaponPartDestroyed(EntityUid uid, WeaponDurabilityComponent comp, WeaponPartDestroyedEvent args)
    {
        if (!Exists(uid) || TerminatingOrDeleted(uid))
            return;

        if (args.Role == WeaponPartRole.Stock)
        {
            if (args.Handled)
                return;

            var target = FindNoStockNode(uid);
            if (target != null && _construction.ChangeNode(uid, null, target))
            {
                args.Handled = true;
                return;
            }

            // #Sirius Add - there is no stockless variant to fall back to, so
            // the receiver is just as dead as one whose barrel burst.
            Spill(uid);
            QueueDel(uid);
            args.Handled = true;
            return;
        }

        if (args.Role == WeaponPartRole.Barrel && args.BurstDamage > 0f)
        {
            _explosion.QueueExplosion(uid, "SiriusWeaponBarrelBurst", 2f, 1f, 1f,
                tileBreakScale: 0f, maxTileBreak: 0, canCreateVacuum: false, addLog: false);

            var holder = Transform(uid).ParentUid;
            if (holder.IsValid())
            {
                var damage = new DamageSpecifier();
                damage.DamageDict["Piercing"] = args.BurstDamage;
                _damageable.TryChangeDamage(holder, damage, ignoreResistances: true,
                    interruptsDoAfters: false, canSever: false, doPartDamage: false);
            }
        }

        Spill(uid);

        // #Sirius Add - #Sirius Fix: a weapon missing a vital part must not
        // survive as a phantom gun that keeps predicting shots. Its contents
        // have already been reparented to the floor above, so deleting the
        // receiver now cannot take the ammunition, magazine or attachments
        // with it.
        QueueDel(uid);
        args.Handled = true;
    }

    /// <summary>
    ///     Uses the existing saw step rather than guessing a prototype id: its
    ///     completed EmptyContainer(craft_stock) action marks the edge that
    ///     swaps this exact weapon for its stockless variant, including custom
    ///     saw conversions to a different weapon prototype.
    /// </summary>
    private string? FindNoStockNode(EntityUid uid)
    {
        var node = _construction.GetCurrentNode(uid);
        if (node == null)
            return null;

        foreach (var edge in node.Edges)
        {
            foreach (var step in edge.Steps)
            {
                foreach (var action in step.Completed)
                {
                    if (action is EmptyContainer { Container: "craft_stock" })
                        return edge.Target;
                }
            }
        }

        return null;
    }

    private void Spill(EntityUid uid)
    {
        // Drop the weapon itself first; otherwise reparenting its contents puts
        // them under the player who was holding it instead of on the floor.
        var holder = Transform(uid).ParentUid;
        if (holder.IsValid())
            _hands.TryDrop(holder, uid, checkActionBlocker: false);

        if (!TryComp<ContainerManagerComponent>(uid, out var manager))
            return;

        foreach (var container in manager.Containers.Values.ToArray())
            _container.EmptyContainer(container, force: true, reparent: true);
    }
}
