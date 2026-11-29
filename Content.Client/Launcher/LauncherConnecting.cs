using System;
using Robust.Client;
using Robust.Client.UserInterface;
using Robust.Shared.Configuration;
using Robust.Shared.IoC;
using Robust.Shared.Log;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Client.Launcher
{
    public sealed class LauncherConnecting : Robust.Client.State.State
    {
        [Dependency] private readonly IUserInterfaceManager _userInterfaceManager = default!;
        [Dependency] private readonly IClientNetManager _clientNetManager = default!;
        [Dependency] private readonly IGameController _gameController = default!;
        [Dependency] private readonly IBaseClient _baseClient = default!;
        [Dependency] private readonly IRobustRandom _random = default!;
        [Dependency] private readonly IPrototypeManager _prototypeManager = default!;
        [Dependency] private readonly IConfigurationManager _cfg = default!;

        // #Sirius Fix: a server can answer "redial" several times in a row (stale /info after a
        // publish, insecure redirect, auth handshake). Cap the automatic attempts so a broken
        // address can't turn into an endless relaunch loop.
        private const int MaxAutomaticRedials = 2;

        [Dependency] private readonly ILogManager _logManager = default!;

        private ISawmill _sawmill = default!;
        private LauncherConnectingGui? _control;

        private Page _currentPage;
        private string? _connectFailReason;
        private int _automaticRedials;

        public string? Address => _gameController.LaunchState.Ss14Address ?? _gameController.LaunchState.ConnectAddress;

        public string? ConnectFailReason
        {
            get => _connectFailReason;
            private set
            {
                _connectFailReason = value;
                ConnectFailReasonChanged?.Invoke(value);
            }
        }

        public string? LastDisconnectReason => _baseClient.LastDisconnectReason;

        public Page CurrentPage
        {
            get => _currentPage;
            private set
            {
                _currentPage = value;
                PageChanged?.Invoke(value);
            }
        }

        public ClientConnectionState ConnectionState => _clientNetManager.ClientConnectState;

        public event Action<Page>? PageChanged;
        public event Action<string?>? ConnectFailReasonChanged;
        public event Action<ClientConnectionState>? ConnectionStateChanged;

        protected override void Startup()
        {
            _sawmill = _logManager.GetSawmill("launcher-ui");

            _control = new LauncherConnectingGui(this, _random, _prototypeManager, _cfg);

            _userInterfaceManager.StateRoot.AddChild(_control);

            _clientNetManager.ConnectFailed += OnConnectFailed;
            _clientNetManager.ClientConnectStateChanged += OnConnectStateChanged;

            CurrentPage = Page.Connecting;
        }

        protected override void Shutdown()
        {
            _control?.Dispose();

            _clientNetManager.ConnectFailed -= OnConnectFailed;
            _clientNetManager.ClientConnectStateChanged -= OnConnectStateChanged;
        }

        private void OnConnectFailed(object? _, NetConnectFailArgs args)
        {
            // #Sirius Fix: log every failure with its redial flag - previously the launcher showed
            // only the server's short reason, which made "не заходит" impossible to diagnose.
            _sawmill.Info($"Connect failed: reason={args.Reason}, redial={args.RedialFlag}, " +
                          $"address={Address}, endpoint={_gameController.LaunchState.ConnectEndpoint}");

            if (args.RedialFlag && _automaticRedials < MaxAutomaticRedials && Redial())
            {
                // #Sirius Fix: a successful redial is a *new* connection attempt. Showing the
                // failure screen here made players think the join was lost while the client was
                // actually reconnecting (and the button they clicked then did nothing).
                _automaticRedials++;
                _sawmill.Info($"Automatic redial {_automaticRedials}/{MaxAutomaticRedials}");
                return;
            }

            ConnectFailReason = args.Reason;
            CurrentPage = Page.ConnectFailed;
        }

        private void OnConnectStateChanged(ClientConnectionState state)
        {
            // #Sirius Fix: reset the budget once we actually get in, otherwise one bad connection
            // permanently disables automatic redials for the rest of the session.
            if (state == ClientConnectionState.Connected)
                _automaticRedials = 0;

            ConnectionStateChanged?.Invoke(state);
        }

        public void RetryConnect()
        {
            if (_gameController.LaunchState.ConnectEndpoint is { } endpoint)
            {
                _baseClient.ConnectToServer(endpoint);
                CurrentPage = Page.Connecting;
                return;
            }

            // #Sirius Fix: after a failed redial / insecure redirect the cached endpoint is null,
            // so the old RetryConnect silently did nothing. Re-resolve via /info before giving up.
            if (Redial())
            {
                CurrentPage = Page.Connecting;
                return;
            }

            ConnectFailReason = Loc.GetString("connecting-no-endpoint");
            CurrentPage = Page.ConnectFailed;
        }

        public bool Redial()
        {
            try
            {
                if (_gameController.LaunchState.Ss14Address != null)
                {
                    _gameController.Redial(_gameController.LaunchState.Ss14Address);
                    return true;
                }

                _sawmill.Info("Redial not possible, no Ss14Address");
            }
            catch (Exception ex)
            {
                // #Sirius Fix: via ISawmill - bare Logger.ErrorS is obsolete and produces CS0618.
                _sawmill.Error($"Redial exception: {ex}");
            }

            return false;
        }

        public void Exit()
        {
            _gameController.Shutdown("Exit button pressed");
        }

        public void SetDisconnected()
        {
            CurrentPage = Page.Disconnected;
        }

        public enum Page : byte
        {
            Connecting,
            ConnectFailed,
            Disconnected,
        }
    }
}
