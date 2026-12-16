using Content.Shared.DoAfter;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Content.Shared.Stacks;
using Content.Shared.Temperature;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Network;
using Robust.Shared.Timing;

namespace Content.Shared._Misfits.Campfire;

public abstract class SharedCampfireSystem : EntitySystem
{
    [Dependency] private readonly SharedAudioSystem _audio = default!;
    [Dependency] private readonly SharedDoAfterSystem _doAfter = default!;
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly INetManager _net = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly SharedStackSystem _stack = default!;

    // #Misfits Tweak - Only track active campfires in Update so we iterate O(active) not O(all).
    private readonly HashSet<EntityUid> _activeCampfires = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<CampfireComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<CampfireComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<CampfireComponent, ActivateInWorldEvent>(OnActivateInWorld);
        SubscribeLocalEvent<CampfireComponent, CampfireExtinguishDoAfterEvent>(OnExtinguishDoAfter);
        SubscribeLocalEvent<CampfireComponent, ComponentShutdown>(OnCampfireShutdown);
    }

    private void OnCampfireShutdown(Entity<CampfireComponent> ent, ref ComponentShutdown args)
    {
        _activeCampfires.Remove(ent.Owner);
    }

    private void OnStartup(Entity<CampfireComponent> ent, ref ComponentStartup args)
    {
        //Sirius Change: don't force-fill to MaxFuel; prototype sets starting fuel (5 boards).
        if (ent.Comp.Lit || ent.Comp.Kindling)
            _activeCampfires.Add(ent.Owner);

        UpdateAppearance(ent);
    }

    public override void Update(float frameTime)
    {
        if (_net.IsClient)
            return;

        base.Update(frameTime);

        var toProcess = new List<Entity<CampfireComponent>>();
        foreach (var uid in _activeCampfires)
        {
            if (!TryComp<CampfireComponent>(uid, out var comp))
                continue;
            if (comp.Kindling || (comp.Lit && comp.LitAt != null && comp.FuelRequired))
                toProcess.Add((uid, comp));
        }

        foreach (var ent in toProcess)
        {
            if (ent.Comp.Kindling)
            {
                if (ent.Comp.KindlingStartedAt == null)
                    continue;

                var elapsed = _timing.CurTime - ent.Comp.KindlingStartedAt.Value;
                if (elapsed < ent.Comp.KindlingDuration)
                    continue;

                FinishKindling(ent);
                continue;
            }

            if (!ent.Comp.Lit || ent.Comp.LitAt == null || !ent.Comp.FuelRequired)
                continue;

            var burnElapsed = _timing.CurTime - ent.Comp.LitAt.Value;
            if (burnElapsed < ent.Comp.BurnDuration)
                continue;

            // Consume one fuel unit (1 board = 1 minute).
            ent.Comp.Fuel = Math.Max(0, ent.Comp.Fuel - 1);
            Dirty(ent.Owner, ent.Comp);

            if (ent.Comp.Fuel > 0)
            {
                ent.Comp.LitAt = _timing.CurTime;
                UpdateAppearance(ent);
            }
            else
            {
                // #Sirius Change: out of fuel -> embers for 15s, then extinguish.
                BeginKindling(ent, toOut: true);
                if (_net.IsServer)
                    _popup.PopupEntity("The fire starts dying out.", ent.Owner);
            }
        }
    }

    private void BeginKindling(Entity<CampfireComponent> ent, bool toOut)
    {
        ent.Comp.Kindling = true;
        ent.Comp.KindlingToOut = toOut;
        ent.Comp.KindlingStartedAt = _timing.CurTime;
        if (toOut)
        {
            // keep Lit true visually off? we treat kindling as embers state; Lit becomes false when embers finish
            // but we keep LitAt null to stop fuel burn.
            ent.Comp.LitAt = null;
            ent.Comp.Lit = false; // embers state is shown via Kindling flag
        }
        else
        {
            ent.Comp.Lit = false;
            ent.Comp.LitAt = null;
        }
        _activeCampfires.Add(ent.Owner);
        Dirty(ent);
        UpdateAppearance(ent);
    }

    private void FinishKindling(Entity<CampfireComponent> ent)
    {
        var wasToOut = ent.Comp.KindlingToOut;
        ent.Comp.Kindling = false;
        ent.Comp.KindlingStartedAt = null;
        ent.Comp.KindlingToOut = false;

        if (wasToOut)
        {
            // Burned out / extinguished after embers.
            ent.Comp.Lit = false;
            ent.Comp.LitAt = null;
            _activeCampfires.Remove(ent.Owner);
            Dirty(ent);
            UpdateAppearance(ent);
            if (_net.IsServer)
                _popup.PopupEntity("The fire goes out.", ent.Owner);
            return;
        }

        // Kindling finished for ignition.
        if (ent.Comp.FuelRequired && ent.Comp.Fuel <= 0)
        {
            ent.Comp.Lit = false;
            ent.Comp.LitAt = null;
            _activeCampfires.Remove(ent.Owner);
            Dirty(ent);
            UpdateAppearance(ent);
            return;
        }

        ent.Comp.Lit = true;
        ent.Comp.LitAt = _timing.CurTime;
        _activeCampfires.Add(ent.Owner);
        Dirty(ent);
        if (_net.IsServer && ent.Comp.LitSound != null)
            _audio.PlayPvs(ent.Comp.LitSound, ent);
        UpdateAppearance(ent);
    }

    private void OnActivateInWorld(Entity<CampfireComponent> ent, ref ActivateInWorldEvent args)
    {
        if (args.Handled)
            return;

        // #Sirius Change: stoves can open/close even when lit.
        if (ent.Comp.CanOpenClose)
        {
            args.Handled = true;
            ent.Comp.Open = !ent.Comp.Open;
            Dirty(ent);
            UpdateAppearance(ent);
            if (_net.IsServer)
                _popup.PopupEntity(ent.Comp.Open ? "You open it." : "You close it.", ent, args.User);
            return;
        }

        if (!ent.Comp.Lit)
            return;

        args.Handled = true;

        var doAfterArgs = new DoAfterArgs(EntityManager, args.User, ent.Comp.ExtinguishDelay,
            new CampfireExtinguishDoAfterEvent(), ent, ent)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
        };

        if (_doAfter.TryStartDoAfter(doAfterArgs))
        {
            if (_net.IsServer)
                _popup.PopupEntity("You start extinguishing the fire...", ent, args.User);
        }
    }

    private void OnExtinguishDoAfter(Entity<CampfireComponent> ent, ref CampfireExtinguishDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled)
            return;

        args.Handled = true;
        // #Sirius Change: extinguish goes through embers phase.
        if (ent.Comp.Lit)
            BeginKindling(ent, toOut: true);

        if (_net.IsServer)
            _popup.PopupEntity("You extinguish the fire.", ent, args.User);
    }

    private void OnInteractUsing(Entity<CampfireComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled)
            return;

        // #Sirius Add: closed stoves cannot be fueled/ignited.
        if (ent.Comp.CanOpenClose && !ent.Comp.Open)
        {
            if (_net.IsServer)
                _popup.PopupEntity("It's closed.", ent, args.User);
            return;
        }

        // Refueling: allow adding CampfireFuel items even if fire is lit or kindling
        if (TryComp<CampfireFuelComponent>(args.Used, out var fuelComp))
        {
            if (!ent.Comp.FuelRequired)
                return;

            if (ent.Comp.Fuel >= ent.Comp.MaxFuel)
            {
                if (_net.IsServer)
                    _popup.PopupEntity("It looks fully fueled.", ent, args.User);
                return;
            }

            args.Handled = true;

            var fuelToAdd = Math.Min(fuelComp.FuelAmount, ent.Comp.MaxFuel - ent.Comp.Fuel);
            ent.Comp.Fuel += fuelToAdd;

            // #Sirius Change: if dying embers and fuel was added, it will relight after embers.
            if (ent.Comp.Kindling && ent.Comp.KindlingToOut && ent.Comp.Fuel > 0)
                ent.Comp.KindlingToOut = false; // become ignition kindling

            Dirty(ent);

            // Consume from stack if stackable, otherwise delete
            if (TryComp<StackComponent>(args.Used, out var stack))
                _stack.Use(args.Used, 1, stack);
            else if (_net.IsServer)
                QueueDel(args.Used);

            if (_net.IsServer)
                _popup.PopupEntity("You add fuel to the fire.", ent, args.User);

            // If we were in embers (was dying) and got fuel, keep kindling to re-light.
            if (ent.Comp.Kindling && !ent.Comp.KindlingToOut)
            {
                UpdateAppearance(ent);
                return;
            }

            // If not lit and not kindling, just update appearance (more fuel now).
            if (!ent.Comp.Lit && !ent.Comp.Kindling)
            {
                UpdateAppearance(ent);
            }
            return;
        }

        // Lighting: only if not already lit or kindling
        if (ent.Comp.Lit || ent.Comp.Kindling)
            return;

        // Check if the used item is a heat source (lighter, match, etc.)
        var isHotEvent = new IsHotEvent();
        RaiseLocalEvent(args.Used, isHotEvent);

        if (!isHotEvent.IsHot)
            return;

        if (ent.Comp.FuelRequired && ent.Comp.Fuel <= 0)
        {
            if (_net.IsServer)
                _popup.PopupEntity("The fire needs fuel. Add something to fuel it.", ent, args.User);
            return;
        }

        args.Handled = true;
        // #Sirius Change: lighting starts 15s kindling phase.
        BeginKindling(ent, toOut: false);
        if (_net.IsServer)
            _popup.PopupEntity("You light the fire. It will catch in a moment...", ent, args.User);
    }

    public void SetLit(Entity<CampfireComponent> ent, bool lit, EntityUid? user = null)
    {
        if (ent.Comp.Lit == lit)
            return;

        ent.Comp.Lit = lit;

        if (lit)
        {
            ent.Comp.Kindling = false;
            ent.Comp.KindlingToOut = false;
            ent.Comp.KindlingStartedAt = null;
            ent.Comp.LitAt = _timing.CurTime;
            _activeCampfires.Add(ent.Owner);
        }
        else
        {
            ent.Comp.Kindling = false;
            ent.Comp.KindlingToOut = false;
            ent.Comp.KindlingStartedAt = null;
            ent.Comp.LitAt = null;
            _activeCampfires.Remove(ent.Owner);
        }

        Dirty(ent);

        if (_net.IsClient)
            return;

        if (lit)
        {
            if (ent.Comp.LitSound != null)
                _audio.PlayPvs(ent.Comp.LitSound, ent);

            if (user != null)
                _popup.PopupEntity("You light the fire.", ent, user.Value);
        }

        UpdateAppearance(ent);
    }

    // #Sirius Add: compute visual state from fuel/kindling/lit.
    public static CampfireState GetState(CampfireComponent comp)
    {
        if (comp.Kindling)
            return CampfireState.Embers;
        if (comp.Lit)
        {
            if (comp.Fuel <= 5)
                return CampfireState.Low;
            if (comp.Fuel <= 10)
                return CampfireState.Medium;
            return CampfireState.High;
        }
        if (comp.CanOpenClose && comp.Open)
            return CampfireState.Open;
        return comp.Fuel > 0 ? CampfireState.Unlit : CampfireState.Cinder;
    }

    protected virtual void UpdateAppearance(Entity<CampfireComponent> ent) { }
}
