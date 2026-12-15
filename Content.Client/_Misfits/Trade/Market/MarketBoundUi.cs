// #Cythisiax Add - Market terminal client BUI
using Content.Shared._Misfits.Trade.Market;
using Robust.Client.UserInterface;

namespace Content.Client._Misfits.Trade.Market;

public sealed class MarketBoundUi(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private MarketWindow? _window;
    private MarketStateMessage? _pendingState; // Sirius

    protected override void Open()
    {
        base.Open();

        _window = new MarketWindow();
        _window.OnClose += Close;
        _window.OnListRequest += msg => SendMessage(msg);
        _window.OnViewRequest += id => SendMessage(new SelectOrderBookMessage(id));
        _window.OnPurchase += (id, quantity) => SendMessage(new PurchaseListingMessage(id, quantity));
        _window.OnClaim += orderId => SendMessage(new ClaimEscrowMessage(orderId));
        _window.OnCancel += orderId => SendMessage(new CancelOrderMessage(orderId));
        _window.OnProtoSearch += query => SendMessage(new ProtoSearchMessage(query));
        _window.OnBarterSearch += query => SendMessage(new ProtoSearchMessage(query));

        _window.OpenCentered();
        // Sirius-Start
        if (_pendingState != null)
            ApplyState(_pendingState);
        // Sirius-End
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is not MarketStateMessage marketState)
            return;
        // Sirius-Edit-Start
        _pendingState = marketState;
        ApplyState(marketState);
        // Sirius-Edit-End
    }
    // Sirius-Edit-Start
    private void ApplyState(MarketStateMessage marketState)
    {
        if (_window == null)
            return;

        _window.SetMarketName(marketState.MarketName);
        _window.UpdateItemSummaries(marketState.ItemSummaries);
        _window.UpdateOrderBook(marketState.SelectedOrderBook);
        _window.UpdateMyOrders(marketState.MyOrders, marketState.MyCompletedOrders);
        _window.UpdateFeed(marketState.Feed);
        _window.UpdateDepositedItems(marketState.DepositedItems,
            slotKey => SendMessage(new MarketWithdrawItemMessage(slotKey)));
        _window.UpdateBalances(marketState.Bottlecaps, marketState.NcrDollars);
        _window.OnSearchResults(marketState.SearchResults);
    }
    // Sirius-Edit-End

    protected override void ReceiveMessage(BoundUserInterfaceMessage message)
    {
        base.ReceiveMessage(message);

        switch (message)
        {
            case ProtoSearchResults results:
                _window?.OnSearchResults(results.Results);
                break;
            case MarketActionResult result:
                _window?.ShowActionResult(result.Message, result.Success);
                break;
        }
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (_window != null)
            _window.OnClose -= Close;
        _window?.Close();
        _window?.Dispose();
        // Sirius-Start
        _window = null;
        _pendingState = null;
        // Sirius-End
    }
}
