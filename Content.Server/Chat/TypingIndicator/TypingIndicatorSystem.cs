using Content.Shared.ActionBlocker;
using Content.Shared.Chat.TypingIndicator;
// Sirius-Start
using Content.Shared.Inventory;
using Content.Shared.Inventory.Events;
using Robust.Shared.Player;
// Sirius-End

namespace Content.Server.Chat.TypingIndicator;

// Server-side typing system
// It receives networked typing events from clients
// And sync typing indicator using appearance component
public sealed class TypingIndicatorSystem : SharedTypingIndicatorSystem
{
    [Dependency] private readonly ActionBlockerSystem _actionBlocker = default!;
    [Dependency] private readonly SharedAppearanceSystem _appearance = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<PlayerAttachedEvent>(OnPlayerAttached);
        SubscribeLocalEvent<TypingIndicatorComponent, PlayerDetachedEvent>(OnPlayerDetached);
        SubscribeNetworkEvent<TypingChangedEvent>(OnClientTypingChanged);
        // Sirius-Start
        SubscribeLocalEvent<InventoryComponent, DidEquipEvent>(OnDidEquip);
        SubscribeLocalEvent<InventoryComponent, DidUnequipEvent>(OnDidUnequip);
        // Sirius-End
    }

    private void OnPlayerAttached(PlayerAttachedEvent ev)
    {
        // when player poses entity we want to make sure that there is typing indicator
        EnsureComp<TypingIndicatorComponent>(ev.Entity);
        // we also need appearance component to sync visual state
        EnsureComp<AppearanceComponent>(ev.Entity);
    }

    private void OnPlayerDetached(EntityUid uid, TypingIndicatorComponent component, PlayerDetachedEvent args)
    {
        // player left entity body - hide typing indicator
        SetTypingIndicatorEnabled(uid, false);
        // Sirius-Start
        SetIdleIndicatorEnabled(uid, false);
        // Sirius-End
    }

    // Sirius-Start
    private void OnDidEquip(EntityUid uid, InventoryComponent inventory, DidEquipEvent args)
    {
        if (args.Slot != "id")
            return;

        RefreshFactionIndicator(uid);
    }

    private void OnDidUnequip(EntityUid uid, InventoryComponent inventory, DidUnequipEvent args)
    {
        if (args.Slot != "id")
            return;

        RefreshFactionIndicator(uid);
    }

    private void RefreshFactionIndicator(EntityUid uid)
    {
        if (!HasComp<TypingIndicatorComponent>(uid))
            return;

        var indicator = EnsureComp<TypingIndicatorComponent>(uid);
        var factionIndicator = GetIndicatorFromIdCard(uid);
        if (indicator.OverridePrototype == factionIndicator)
            return;

        indicator.OverridePrototype = factionIndicator;
        Dirty(uid, indicator);

        if (!TryComp<AppearanceComponent>(uid, out var appearance))
            return;

        _appearance.SetData(uid, TypingIndicatorVisuals.IsTyping, false, appearance);
        _appearance.SetData(uid, TypingIndicatorVisuals.IsTyping, true, appearance);
        _appearance.SetData(uid, TypingIndicatorVisuals.IsTyping, false, appearance);
    }
    // Sirius-End

    private void OnClientTypingChanged(TypingChangedEvent ev, EntitySessionEventArgs args)
    {
        var uid = args.SenderSession.AttachedEntity;
        if (!Exists(uid))
        {
            Log.Warning($"Client {args.SenderSession} sent TypingChangedEvent without an attached entity.");
            return;
        }

        // Sirius-Start
        var indicator = EnsureComp<TypingIndicatorComponent>(uid.Value);
        var factionIndicator = GetIndicatorFromIdCard(uid.Value);
        indicator.OverridePrototype = factionIndicator;
        Dirty(uid.Value, indicator);
        // Sirius-End
        // check if this entity can speak or emote
        if (!_actionBlocker.CanEmote(uid.Value) && !_actionBlocker.CanSpeak(uid.Value))
        {
            // nah, make sure that typing indicator is disabled
            SetTypingIndicatorEnabled(uid.Value, false);
            SetIdleIndicatorEnabled(uid.Value, false); // Sirius
            return;
        }

        SetTypingIndicatorEnabled(uid.Value, ev.IsTyping);
        SetIdleIndicatorEnabled(uid.Value, ev.IsIdle && !ev.IsTyping); // Sirius
    }

    private void SetTypingIndicatorEnabled(EntityUid uid, bool isEnabled, AppearanceComponent? appearance = null)
    {
        if (!Resolve(uid, ref appearance, false))
            return;

        _appearance.SetData(uid, TypingIndicatorVisuals.IsTyping, isEnabled, appearance);
    }
    // Sirius-Start
    private void SetIdleIndicatorEnabled(EntityUid uid, bool isEnabled, AppearanceComponent? appearance = null)
    {
        if (!Resolve(uid, ref appearance, false))
            return;

        _appearance.SetData(uid, TypingIndicatorVisuals.IsIdle, isEnabled, appearance);
    }
    // Sirius-End
}
