// #Misfits Change - Persistent currency system
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Misfits.Currency.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class PersistentCurrencyComponent : Component
{
    [DataField, AutoNetworkedField]
    public int Bottlecaps;

    [DataField, AutoNetworkedField]
    public int NcrDollars;

    [DataField, AutoNetworkedField]
    public int Silver;

    [DataField, AutoNetworkedField]
    public int Gold;

    [DataField, AutoNetworkedField]
    public int LegionDenarii;

    [DataField, AutoNetworkedField]
    public int PrewarMoney;

    [DataField]
    public string? UserId;

    /// <summary>
    /// The character name associated with this currency.
    /// </summary>
    [DataField]
    public int CharacterSlot = -1;

    /// <summary>
    /// Legacy key kept for DB fallback/migration only. New saves use CharacterSlot.
    /// </summary>
    [DataField]
    public string? CharacterName;

    [DataField]
    public bool Loaded;

    [DataField]
    public EntProtoId Action = "ActionOpenCurrencyWallet";

    [DataField]
    public EntityUid? ActionEntity;

    [DataField]
    public bool Loading;
}
