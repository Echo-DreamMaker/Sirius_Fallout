// #Sirius Add - opens the persistent currency wallet when the status bar wallet icon is clicked.
using Content.Server._Misfits.Currency.Systems;
using Content.Shared.Alert;
using JetBrains.Annotations;
using Robust.Shared.IoC;

namespace Content.Server._Sirius.Currency;

/// <summary>
/// #Sirius Add - handler for the CurrencyWallet status bar alert.
/// Delegates to PersistentCurrencySystem so the wallet window opens for the clicking player.
/// </summary>
[UsedImplicitly]
[DataDefinition]
public sealed partial class OpenCurrencyWalletClick : IAlertClick
{
    public void AlertClicked(EntityUid player)
    {
        var entSys = IoCManager.Resolve<IEntitySystemManager>();
        entSys.GetEntitySystem<PersistentCurrencySystem>().OpenWalletFor(player);
    }
}
