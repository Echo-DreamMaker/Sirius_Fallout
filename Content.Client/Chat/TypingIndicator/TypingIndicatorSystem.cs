using Content.Shared.CCVar;
using Content.Shared.Chat.TypingIndicator;
using Robust.Client.Player;
using Robust.Shared.Configuration;
using Robust.Shared.Timing;

namespace Content.Client.Chat.TypingIndicator;

// Client-side typing system tracks user input in chat box
public sealed class TypingIndicatorSystem : SharedTypingIndicatorSystem
{
    [Dependency] private readonly IGameTiming _time = default!;
    [Dependency] private readonly IPlayerManager _playerManager = default!;
    [Dependency] private readonly IConfigurationManager _cfg = default!;

    private readonly TimeSpan _typingTimeout = TimeSpan.FromSeconds(2);
    private TimeSpan _lastTextChange;
    private bool _isClientTyping;
    // Sirius-Start
    private bool _isClientIdle;
    private bool _isChatFocused;
    // Sirius-End

    public override void Initialize()
    {
        base.Initialize();

        Subs.CVar(_cfg, CCVars.ChatShowTypingIndicator, OnShowTypingChanged);
    }

    public void ClientChangedChatText()
    {
        // don't update it if player don't want to show typing indicator
        if (!_cfg.GetCVar(CCVars.ChatShowTypingIndicator))
            return;

        // client typed something - show typing indicator, hide idle
        ClientUpdateTyping(true);
        // Sirius-Start
        ClientSetIdle(false);
        // Sirius-End
        _lastTextChange = _time.CurTime;
    }

    public void ClientSubmittedChatText()
    {
        // don't update it if player don't want to show typing
        if (!_cfg.GetCVar(CCVars.ChatShowTypingIndicator))
            return;

        // client submitted text - hide typing and idle
        ClientUpdateTyping(false);
        // Sirius-Start
        ClientSetIdle(false);
        // Sirius-End
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        // check if client didn't change chat text box for a long time
        if (_isClientTyping)
        {
            var dif = _time.CurTime - _lastTextChange;
            if (dif > _typingTimeout)
            {
                // client stopped typing
                ClientUpdateTyping(false);
                // Sirius-Start
                // After stopping typing, show idle only if the chat is still focused.
                // Idle stays until focus is lost or the player starts typing again.
                if (_isChatFocused)
                    ClientSetIdle(true);
                // Sirius-End
            }
        }
    }

    private void ClientUpdateTyping(bool isClientTyping)
    {
        if (_isClientTyping == isClientTyping)
            return;
        _isClientTyping = isClientTyping;

        // check if player controls any pawn
        if (_playerManager.LocalEntity == null)
            return;

        // send a networked event to server
        RaiseNetworkEvent(new TypingChangedEvent(_isClientTyping, _isClientIdle)); // Sirius-Edit
    }

    // Sirius-Start
    public void ClientSetFocused(bool focused)
    {
        if (_isChatFocused == focused)
            return;

        _isChatFocused = focused;

        if (!focused)
        {
            ClientUpdateTyping(false);
            ClientSetIdle(false);
        }
    }

    public void ClientSetIdle(bool isIdle)
    {
        if (_isClientIdle == isIdle)
            return;

        _isClientIdle = isIdle;

        if (_playerManager.LocalEntity == null)
            return;

        RaiseNetworkEvent(new TypingChangedEvent(_isClientTyping, _isClientIdle));
    }
    // Sirius-End

    private void OnShowTypingChanged(bool showTyping)
    {
        // hide typing indicator immediately if player don't want to show it anymore
        if (!showTyping)
        {
            ClientUpdateTyping(false);
            // Sirius-Start
            ClientSetIdle(false);
            // Sirius-End
        }
    }
}
