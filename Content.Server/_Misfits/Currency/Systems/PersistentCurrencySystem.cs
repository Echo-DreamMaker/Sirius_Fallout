// #Misfits Change - Persistent currency system
using System.IO;
using System.Text.Json;
using Content.Server.Chat.Managers;
using Content.Server.Database;
using Content.Server.GameTicking;
using Content.Server.Mind;
using Content.Server.Preferences.Managers; // Sirius
using Content.Shared._Misfits.Currency;
using Content.Shared._Misfits.Currency.Components;
using Content.Shared.Alert; // Sirius
using Content.Shared.Chat;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction.Events;
using Content.Shared.Stacks;
using Robust.Server.GameObjects;
using Robust.Shared.ContentPack;
using Robust.Shared.Player;
using Robust.Shared.Network; // Sirius

namespace Content.Server._Misfits.Currency.Systems;

/// <summary>
/// Handles consuming currency items and adding them to a player's persistent balance.
/// </summary>
public sealed class PersistentCurrencySystem : EntitySystem
{
    [Dependency] private readonly IServerDbManager _db = default!;
    [Dependency] private readonly IResourceManager _resourceManager = default!;
    [Dependency] private readonly SharedHandsSystem _hands = default!;
    [Dependency] private readonly SharedStackSystem _stack = default!;
    [Dependency] private readonly MindSystem _mind = default!;
    [Dependency] private readonly IChatManager _chatManager = default!; // #Misfits Change - for private deposit notifications
    [Dependency] private readonly AlertsSystem _alerts = default!; // Sirius
    [Dependency] private readonly IServerPreferencesManager _prefs = default!; // Sirius

    // #Misfits Change - Sawmill for wallet logging
    private ISawmill _log = default!;

    /// <summary>
    /// Maps CurrencyType to the entity prototype ID to spawn when withdrawing.
    /// </summary>
    private static readonly Dictionary<CurrencyType, string> CurrencyPrototypes = new()
    {
        { CurrencyType.Bottlecaps, "N14CurrencyCap" },
        // #Misfits Change - NCRDollars, LegionDenarii, and PrewarMoney are now tracked persistently again
        { CurrencyType.NCRDollars, "N14CurrencyNCRDollar" },
        { CurrencyType.LegionDenarii, "N14CurrencyLegionDenarius" },
        { CurrencyType.PrewarMoney, "N14CurrencyPrewar" },
    };
    // Sirius-Edit-Start
    // #Misfits Add - short keys passed into FTL plural selectors (misfits-currency-deposited / -withdrew).
    // The FTL file picks the correct Russian/English word form based on $amount.
    private static readonly Dictionary<CurrencyType, string> CurrencyPluralKeys = new()
    {
        { CurrencyType.Bottlecaps, "bottlecaps" },
        { CurrencyType.NCRDollars, "ncr-dollars" },
        { CurrencyType.LegionDenarii, "legion-denarii" },
        { CurrencyType.PrewarMoney, "prewar-money" },
    // Sirius-Edit-End
    };

    public override void Initialize()
    {
        base.Initialize();

        // #Misfits Change - initialise the sawmill before any other setup
        _log = Logger.GetSawmill("persistent_currency");

        SubscribeLocalEvent<ConsumableCurrencyComponent, UseInHandEvent>(OnUseCurrency);
        SubscribeLocalEvent<PersistentCurrencyComponent, PlayerAttachedEvent>(OnPlayerAttached);
        SubscribeLocalEvent<PersistentCurrencyComponent, ComponentShutdown>(OnCurrencyShutdown);
        SubscribeLocalEvent<PersistentCurrencyComponent, OpenCurrencyWalletEvent>(OnOpenWallet);
        SubscribeNetworkEvent<WithdrawCurrencyRequest>(OnWithdrawRequest);
        SubscribeNetworkEvent<OpenWalletHudMessage>(OnHudOpenWallet); // #Misfits Change - HUD button support
        SubscribeNetworkEvent<DepositHeldCurrencyRequest>(OnDepositHeldRequest); // #Misfits Change - wallet Deposit In Hand button

        // #Misfits Fix - Use PlayerSpawnCompleteEvent to load currency; ComponentStartup and
        // PlayerAttachedEvent fire before mind attachment so TryGetMind always fails.
        SubscribeLocalEvent<PlayerSpawnCompleteEvent>(OnPlayerSpawnComplete);

        // One-time migration from legacy JSON file to database
        MigrateJsonToDatabase();
    }
    // Sirius-Start
    private bool TryEnsureWalletReady(EntityUid uid, PersistentCurrencyComponent comp, ICommonSession session)
    {
        if (comp.Loaded)
            return true;

        if (!comp.Loading)
            LoadCurrencyAsync(uid, comp, session);

        return false;
    }
    private int ResolveCharacterSlot(NetUserId userId, string characterName)
    {
        if (!_prefs.TryGetCachedPreferences(userId, out var prefs))
            return -1;

        if (prefs.SelectedCharacterIndex >= 0 &&
            prefs.Characters.TryGetValue(prefs.SelectedCharacterIndex, out var selected) &&
            selected.Name == characterName)
        {
            return prefs.SelectedCharacterIndex;
        }

        var match = -1;
        foreach (var (slot, profile) in prefs.Characters)
        {
            if (profile.Name != characterName)
                continue;

            if (match != -1)
                return -1; // ambiguous — cannot safely resolve
            match = slot;
        }

        return match;
    }
    // Sirius-End
    // #Misfits Change - clicking the status bar wallet icon opens the window.
    // Previously bound to the Z key, which now silently deposits held currency instead.
    private void OnOpenWallet(Entity<PersistentCurrencyComponent> ent, ref OpenCurrencyWalletEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;

        if (!TryComp<ActorComponent>(ent, out var actor))
            return;

        var comp = ent.Comp;

        // Sirius-Edit-Start
        if (!TryEnsureWalletReady(ent, comp, actor.PlayerSession))
            return;
        // Sirius-Edit-End
        var stateMsg = new CurrencyWalletStateMessage
        {
            Bottlecaps = comp.Bottlecaps,
            NcrDollars = comp.NcrDollars,
            LegionDenarii = comp.LegionDenarii,
            PrewarMoney = comp.PrewarMoney,
            OpenWindow = true,
        };

        RaiseNetworkEvent(stateMsg, actor.PlayerSession.Channel);
    }

    public void OpenWalletFor(EntityUid uid)
    {
        if (!TryComp<PersistentCurrencyComponent>(uid, out var comp))
            return;

        if (!TryComp<ActorComponent>(uid, out var actor))
            return;

        // Sirius-Start
        if (!TryEnsureWalletReady(uid, comp, actor.PlayerSession))
            return;
        // Sirius-End
        RaiseNetworkEvent(new CurrencyWalletStateMessage
        {
            Bottlecaps = comp.Bottlecaps,
            NcrDollars = comp.NcrDollars,
            LegionDenarii = comp.LegionDenarii,
            PrewarMoney = comp.PrewarMoney,
            OpenWindow = true,
        }, actor.PlayerSession.Channel);
        // Sirius-Edit-End
    }
    // #Misfits Change - handles wallet open request from the dedicated HUD button
    private void OnHudOpenWallet(OpenWalletHudMessage msg, EntitySessionEventArgs args)
    {
        var player = args.SenderSession;
        if (player.AttachedEntity is not { } uid)
            return;

        var comp = EnsureComp<PersistentCurrencyComponent>(uid);

        if (!TryComp<ActorComponent>(uid, out var actor))
            return;
        // Sirius-Edit-Start
        if (!comp.Loaded && !comp.Loading)
            LoadCurrencyAsync(uid, comp, actor.PlayerSession);

        RaiseNetworkEvent(new CurrencyWalletStateMessage
        // Sirius-Edit-End
        {
            Bottlecaps = comp.Bottlecaps,
            NcrDollars = comp.NcrDollars,
            LegionDenarii = comp.LegionDenarii,
            PrewarMoney = comp.PrewarMoney,
            OpenWindow = true,
        }, actor.PlayerSession.Channel); // Sirius-Edit
    }

    // #Misfits Change - Deposit In Hand button: deposit whatever ConsumableCurrency item the player is holding
    private void OnDepositHeldRequest(DepositHeldCurrencyRequest msg, EntitySessionEventArgs args)
    {
        var player = args.SenderSession;
        if (player.AttachedEntity is not { } uid)
            return;

        if (!TryComp<PersistentCurrencyComponent>(uid, out var comp))
            return;

        // Sirius-Start
        if (!TryEnsureWalletReady(uid, comp, player))
            return;
        // Sirius-End
        // Find a ConsumableCurrencyComponent item in any held hand
        EntityUid? heldItem = null;
        foreach (var held in _hands.EnumerateHeld(uid))
        {
            if (HasComp<ConsumableCurrencyComponent>(held))
            {
                heldItem = held;
                break;
            }
        }

        if (heldItem == null)
        {
            var noCurrencyMsg = Loc.GetString("misfits-currency-no-currency");
            _chatManager.ChatMessageToOne(ChatChannel.Server, noCurrencyMsg, noCurrencyMsg, EntityUid.Invalid, false, player.Channel);
            return;
        }

        if (!TryComp<ConsumableCurrencyComponent>(heldItem.Value, out var currency))
            return;

        // Determine deposit amount (stack-aware)
        var amount = currency.ValuePerUnit;
        if (TryComp<StackComponent>(heldItem.Value, out var stack))
            amount *= stack.Count;

        // #Nuclear14 Change - all tracked currency types are now supported for deposit
        // #Misfits Fix - pass the short plural key (bottlecaps / ncr-dollars / ...) into FTL
        if (!CurrencyPluralKeys.TryGetValue(currency.CurrencyType, out var pluralKey)) // Sirius-Edit
        {
            var unsupportedMsg = Loc.GetString("misfits-currency-unsupported-type");
            _chatManager.ChatMessageToOne(ChatChannel.Server, unsupportedMsg, unsupportedMsg, EntityUid.Invalid, false, player.Channel);
            return;
        }

        SetBalance(comp, currency.CurrencyType, GetBalance(comp, currency.CurrencyType) + amount);

        var total = GetBalance(comp, currency.CurrencyType);
        // Sirius-Edit-Start
        var depositMsg = Loc.GetString("misfits-currency-deposited",
            ("amount", amount), ("type", pluralKey), ("total", total));
        // Sirius-Edit-End
        _chatManager.ChatMessageToOne(ChatChannel.Server, depositMsg, depositMsg, EntityUid.Invalid, false, player.Channel);

        Dirty(uid, comp);

        if (comp.UserId != null && comp.CharacterName != null)
            SaveCurrency(comp); // Sirius-Edit

        // Delete the held currency item
        QueueDel(heldItem.Value);

        // Send refreshed state back so the window updates immediately
        if (!TryComp<ActorComponent>(uid, out var actor))
            return;

        RaiseNetworkEvent(new CurrencyWalletStateMessage
        {
            Bottlecaps = comp.Bottlecaps,
            NcrDollars = comp.NcrDollars,
            LegionDenarii = comp.LegionDenarii,
            PrewarMoney = comp.PrewarMoney,
        }, actor.PlayerSession.Channel);
    }

    private void OnWithdrawRequest(WithdrawCurrencyRequest msg, EntitySessionEventArgs args)
    {
        var player = args.SenderSession;
        if (player.AttachedEntity is not { } uid)
            return;

        if (!TryComp<PersistentCurrencyComponent>(uid, out var comp))
            return;

        // Sirius-Start
        if (!TryEnsureWalletReady(uid, comp, player))
            return;
        // Sirius-End
        if (msg.Amount <= 0)
            return;

        // Check balance
        var balance = GetBalance(comp, msg.CurrencyType);
        if (balance < msg.Amount)
        {
            var insufficientMsg = Loc.GetString("misfits-currency-insufficient");
            _chatManager.ChatMessageToOne(ChatChannel.Server, insufficientMsg, insufficientMsg, EntityUid.Invalid, false, player.Channel);
            return;
        }

        // Deduct
        SetBalance(comp, msg.CurrencyType, balance - msg.Amount);
        Dirty(uid, comp);

        // Save
        if (comp.UserId != null && comp.CharacterName != null)
            SaveCurrency(comp); // Sirius-Edit

        // Spawn the currency items
        if (!CurrencyPrototypes.TryGetValue(msg.CurrencyType, out var protoId))
            return;

        var spawned = Spawn(protoId, Transform(uid).Coordinates);

        // Set stack count if applicable
        if (TryComp<StackComponent>(spawned, out var stackComp) && msg.Amount > 1)
            _stack.SetCount(spawned, msg.Amount);

        // Try to put in hand
        _hands.TryPickupAnyHand(uid, spawned);

        // #Misfits Fix - pass the short plural key into FTL
        var pluralKey = CurrencyPluralKeys.GetValueOrDefault(msg.CurrencyType, "bottlecaps");
        var withdrawMsg = Loc.GetString("misfits-currency-withdrew",
            ("amount", msg.Amount), ("type", pluralKey));
        _chatManager.ChatMessageToOne(ChatChannel.Server, withdrawMsg, withdrawMsg, EntityUid.Invalid, false, player.Channel);

        // Send updated state to client
        var stateMsg = new CurrencyWalletStateMessage
        {
            Bottlecaps = comp.Bottlecaps,
            NcrDollars = comp.NcrDollars,
            LegionDenarii = comp.LegionDenarii,
            PrewarMoney = comp.PrewarMoney,
        };

        RaiseNetworkEvent(stateMsg, player.Channel);
    }

    private int GetBalance(PersistentCurrencyComponent comp, CurrencyType type)
    {
        // #Misfits Tytos Change - Bottlecaps, NCR Dollars, Legion Denarii, and Pre-War Money are all tracked persistently
        return type switch
        {
            CurrencyType.Bottlecaps => comp.Bottlecaps,
            CurrencyType.NCRDollars => comp.NcrDollars,
            CurrencyType.LegionDenarii => comp.LegionDenarii,
            CurrencyType.PrewarMoney => comp.PrewarMoney,
            _ => 0,
        };
    }

    private void SetBalance(PersistentCurrencyComponent comp, CurrencyType type, int value)
    {
        // #Misfits Change - Bottlecaps, NCR Dollars, Legion Denarii, and Pre-War Money are all tracked persistently -Tytos
        switch (type)
        {
            case CurrencyType.Bottlecaps:
                comp.Bottlecaps = value;
                break;
            case CurrencyType.NCRDollars:
                comp.NcrDollars = value;
                break;
            case CurrencyType.LegionDenarii:
                comp.LegionDenarii = value;
                break;
            case CurrencyType.PrewarMoney:
                comp.PrewarMoney = value;
                break;
        }
    }

    private void OnUseCurrency(Entity<ConsumableCurrencyComponent> ent, ref UseInHandEvent args)
    {
        if (args.Handled)
            return;

        var user = args.User;

        // Ensure the user has the persistent currency component
        var currencyComp = EnsureComp<PersistentCurrencyComponent>(user);
        // Sirius-Start
        if (!TryComp<ActorComponent>(user, out var sessionActor))
            return;
        if (!TryEnsureWalletReady(user, currencyComp, sessionActor.PlayerSession))
            return;
        // Sirius-End

        // Get the amount to add (from stack or single item)
        int amount = ent.Comp.ValuePerUnit;
        if (TryComp<StackComponent>(ent, out var stack))
        {
            amount *= stack.Count;
        }

        // #Misfits Change - all tracked currency types can now be consumed into the wallet
        // #Misfits Fix - pass the short plural key into FTL
        if (!CurrencyPluralKeys.TryGetValue(ent.Comp.CurrencyType, out var pluralKey)) // Sirius-Edit
            return;

        SetBalance(currencyComp, ent.Comp.CurrencyType, GetBalance(currencyComp, ent.Comp.CurrencyType) + amount);

        var total = GetBalance(currencyComp, ent.Comp.CurrencyType);
        // Sirius-Edit-Start
        var depositMsg = Loc.GetString("misfits-currency-deposited",
            ("amount", amount), ("type", pluralKey), ("total", total));
        _chatManager.ChatMessageToOne(ChatChannel.Server, depositMsg, depositMsg, EntityUid.Invalid, false, sessionActor.PlayerSession.Channel);
        // Sirius-Edit-End

        Dirty(user, currencyComp);

        // Save to file
        if (currencyComp.UserId != null && currencyComp.CharacterName != null)
        {
            SaveCurrency(currencyComp); // Sirius-Edit
        }

        // Delete the currency item
        QueueDel(ent);

        // #Misfits Change - refresh the wallet window if the player has it open
        if (TryComp<ActorComponent>(user, out var actor))
        {
            RaiseNetworkEvent(new CurrencyWalletStateMessage
            {
                Bottlecaps = currencyComp.Bottlecaps,
                NcrDollars = currencyComp.NcrDollars,
                LegionDenarii = currencyComp.LegionDenarii,
                PrewarMoney = currencyComp.PrewarMoney,
            }, actor.PlayerSession.Channel);
        }

        args.Handled = true;
    }

    // #Misfits Fix - Load currency on spawn, when mind is guaranteed to be ready.
    private void OnPlayerSpawnComplete(PlayerSpawnCompleteEvent args)
    {
        // #Misfits Fix - EnsureComp (mirrors PersistentPlayerDataSystem) so ANY player species
        // mob gets a wallet, even if its prototype forgot to declare PersistentCurrency.
        // Previously TryComp silently skipped e.g. the C-27 chassis (inherits BaseMobSpecies,
        // not BaseMobSpeciesOrganic), so its balance was never loaded or saved between rounds.
        var comp = EnsureComp<PersistentCurrencyComponent>(args.Mob);
        _alerts.ShowAlert(args.Mob, "CurrencyWallet"); // Sirius
        // Sirius-Start
        if (args.Player.AttachedEntity == args.Mob)
        {
            if (_mind.TryGetMind(args.Mob, out _, out var mind) &&
                !string.IsNullOrEmpty(mind.CharacterName))
            {
                comp.CharacterSlot = ResolveCharacterSlot(args.Player.UserId, mind.CharacterName!);
            }

            LoadCurrencyAsync(args.Mob, comp, args.Player);
        }
        // Sirius-End
    }

    private void OnCurrencyShutdown(Entity<PersistentCurrencyComponent> ent, ref ComponentShutdown args)
    {
        // #Misfits Fix - Flush the balance to the DB on entity deletion so the wallet is never
        // lost at round end, even if the last change didn't trigger an explicit SaveCurrency.
        // Mirrors PersistentPlayerDataSystem.OnShutdown.
        if (ent.Comp.Loaded && ent.Comp.UserId != null && ent.Comp.CharacterName != null)
            SaveCurrency(ent.Comp); // Sirius-Edit
    }

    private void OnPlayerAttached(Entity<PersistentCurrencyComponent> ent, ref PlayerAttachedEvent args)
    {
        // Sirius-Start
        _alerts.ShowAlert(ent, "CurrencyWallet");

        if (ent.Comp.CharacterSlot < 0 &&
            _mind.TryGetMind(ent, out _, out var mind) &&
            !string.IsNullOrEmpty(mind.CharacterName))
        {
            ent.Comp.CharacterSlot = ResolveCharacterSlot(args.Player.UserId, mind.CharacterName!);
        }
        // Sirius-End
        // Handles reconnects and late-attachment; LoadCurrencyAsync is idempotent (checks Loaded)
        LoadCurrencyAsync(ent, ent.Comp, args.Player);
    }

    private async void LoadCurrencyAsync(EntityUid uid, PersistentCurrencyComponent comp, ICommonSession session)
    {
        if (comp.Loaded || comp.Loading) // Sirius-Edit
            return;
        // Sirius-Edit-Start
        comp.Loading = true;

        try
        {
            if (!_mind.TryGetMind(uid, out _, out var mind))
            {
                comp.Loading = false;
                return;
            }

            var characterName = mind.CharacterName;
            if (string.IsNullOrEmpty(characterName))
            {
                comp.Loading = false;
                return;
            }

            comp.UserId = session.UserId.ToString();
            comp.CharacterName = characterName;
            // Sirius-Start
            if (comp.CharacterSlot < 0)
                comp.CharacterSlot = ResolveCharacterSlot(session.UserId, characterName!);
            // Sirius-End
            var playerId = session.UserId.UserId;

            try
            {
                // Sirius-Edit-Start
                CharacterCurrency? row = null;

                // Preferred: load by stable slot.
                if (comp.CharacterSlot >= 0)
                    row = await _db.GetCharacterCurrencyBySlotAsync(playerId, comp.CharacterSlot);

                // Fallback: legacy name key, then migrate to slot.
                if (row == null)
                {
                    row = await _db.GetCharacterCurrencyAsync(playerId, characterName!);
                    if (row != null && comp.CharacterSlot >= 0)
                    {
                        // Re-save under slot so subsequent logins hit the fast path.
                        await _db.UpsertCharacterCurrencyBySlotAsync(playerId, comp.CharacterSlot, characterName!,
                            row.Bottlecaps, row.NcrDollars, row.Silver, row.Gold, row.LegionDenarii, row.PrewarMoney);
                    }
                }
                // Sirius-Edit-End
                comp.Bottlecaps = row?.Bottlecaps ?? 0;
                comp.NcrDollars = row?.NcrDollars ?? 0;
                comp.Silver = row?.Silver ?? 0;
                comp.Gold = row?.Gold ?? 0;
                comp.LegionDenarii = row?.LegionDenarii ?? 0;
                comp.PrewarMoney = row?.PrewarMoney ?? 0;
            }
            catch (Exception ex)
            {
                _log.Error($"Failed to load currency for {characterName}: {ex}");
                comp.Loading = false;
                return;
            }

            comp.Loaded = true;

            if (TryComp<ActorComponent>(uid, out var actor))
            {
                RaiseNetworkEvent(new CurrencyWalletStateMessage
                {
                    Bottlecaps = comp.Bottlecaps,
                    NcrDollars = comp.NcrDollars,
                    LegionDenarii = comp.LegionDenarii,
                    PrewarMoney = comp.PrewarMoney,
                }, actor.PlayerSession.Channel);
            }
        }
        finally
        {
            comp.Loading = false;
        }
    }
    private void SaveCurrency(PersistentCurrencyComponent comp)
    {
        if (comp.UserId == null)
            return;

        if (!Guid.TryParse(comp.UserId, out var playerId))
            return;

        if (comp.CharacterSlot >= 0)
        {
            _db.UpsertCharacterCurrencyBySlotAsync(
                playerId, comp.CharacterSlot, comp.CharacterName!,
                comp.Bottlecaps, comp.NcrDollars, comp.Silver, comp.Gold,
                comp.LegionDenarii, comp.PrewarMoney);
            return;
        }

        if (comp.CharacterName == null)
            return;

        _db.UpsertCharacterCurrencyAsync(playerId, comp.CharacterName,
            comp.Bottlecaps, comp.NcrDollars, comp.Silver, comp.Gold,
            comp.LegionDenarii, comp.PrewarMoney);
    }
    // Sirius-Edit-End

    // ── One-time JSON → database migration ─────────────────────────────────────

    private async void MigrateJsonToDatabase()
    {
        var userDataPath = _resourceManager.UserData.RootDir ?? ".";
        var jsonPath = Path.Combine(userDataPath, "currency_data.json");

        if (!File.Exists(jsonPath))
            return;

        try
        {
            var json = File.ReadAllText(jsonPath);
            var data = JsonSerializer.Deserialize<Dictionary<string, LegacyCurrencyData>>(json);

            if (data == null || data.Count == 0)
            {
                File.Move(jsonPath, jsonPath + ".migrated");
                return;
            }

            _log.Info($"Migrating {data.Count} currency records from JSON to database...");

            foreach (var (_, record) in data)
            {
                if (string.IsNullOrEmpty(record.UserId) || !Guid.TryParse(record.UserId, out var pid))
                    continue;

                await _db.UpsertCharacterCurrencyAsync(pid, record.CharacterName, record.Bottlecaps); // #Cythisiax - multi-currency migration (legacy records only have caps)
            }

            File.Move(jsonPath, jsonPath + ".migrated");
            _log.Info("Currency JSON migration complete.");
        }
        catch (Exception ex)
        {
            _log.Error($"Failed to migrate currency_data.json to database: {ex}");
        }
    }
}

/// <summary>
/// Legacy JSON data model for one-time migration from currency_data.json.
/// </summary>
internal sealed class LegacyCurrencyData
{
    public string UserId { get; set; } = string.Empty;
    public string CharacterName { get; set; } = string.Empty;
    public int Bottlecaps { get; set; }
}
