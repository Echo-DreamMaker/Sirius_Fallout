#nullable enable
using Robust.Shared.Network;
using Robust.Shared.Serialization;

namespace Content.Shared.Administration
{
    public abstract class SharedBwoinkSystem : EntitySystem
    {
        // System users
        public static NetUserId SystemUserId { get; } = new NetUserId(Guid.Empty);

        public override void Initialize()
        {
            base.Initialize();

            SubscribeNetworkEvent<BwoinkTextMessage>(OnBwoinkTextMessage);
            // #Sirius Add — AHelp history replay survives round restart and reconnect
            SubscribeNetworkEvent<BwoinkHistoryMessage>(OnBwoinkHistoryMessage);
        }

        protected virtual void OnBwoinkTextMessage(BwoinkTextMessage message, EntitySessionEventArgs eventArgs)
        {
            // Specific side code in target.
        }

        // #Sirius Add — batched history replay
        protected virtual void OnBwoinkHistoryMessage(BwoinkHistoryMessage message, EntitySessionEventArgs eventArgs)
        {
        }

        protected void LogBwoink(BwoinkTextMessage message)
        {
        }

        [Serializable, NetSerializable]
        public sealed class BwoinkTextMessage : EntityEventArgs
        {
            public DateTime SentAt { get; }

            public NetUserId UserId { get; }

            // This is ignored from the client.
            // It's checked by the client when receiving a message from the server for bwoink noises.
            // This could be a boolean "Incoming", but that would require making a second instance.
            public NetUserId TrueSender { get; }
            public string Text { get; }

            public bool PlaySound { get; }

            // #Sirius Add — replayed history must not bump unread counters or pop windows open
            public bool CountUnread { get; }
            public bool IsReplay { get; }

            public BwoinkTextMessage(NetUserId userId, NetUserId trueSender, string text, DateTime? sentAt = default,
                bool playSound = true, bool countUnread = true, bool isReplay = false)
            {
                SentAt = sentAt ?? DateTime.Now;
                UserId = userId;
                TrueSender = trueSender;
                Text = text;
                PlaySound = playSound;
                CountUnread = countUnread;
                IsReplay = isReplay;
            }
        }

        // #Sirius Add — one history entry carries its audience so admin-only status/system
        // messages cannot leak to a player on reconnect.
        [Serializable, NetSerializable]
        public sealed class BwoinkHistoryEntry
        {
            public BwoinkTextMessage Message { get; }
            public bool AdminOnly { get; }

            public BwoinkHistoryEntry(BwoinkTextMessage message, bool adminOnly)
            {
                Message = message;
                AdminOnly = adminOnly;
            }
        }
    }

    // #Sirius Add — batched replay instead of one network message per stored line.
    [Serializable, NetSerializable]
    public sealed class BwoinkHistoryMessage : EntityEventArgs
    {
        public List<SharedBwoinkSystem.BwoinkHistoryEntry> Entries { get; }

        public BwoinkHistoryMessage(List<SharedBwoinkSystem.BwoinkHistoryEntry> entries)
        {
            Entries = entries;
        }
    }

    /// <summary>
    ///     Sent by the server to notify all clients when the webhook url is sent.
    ///     The webhook url itself is not and should not be sent.
    /// </summary>
    [Serializable, NetSerializable]
    public sealed class BwoinkDiscordRelayUpdated : EntityEventArgs
    {
        public bool DiscordRelayEnabled { get; }

        public BwoinkDiscordRelayUpdated(bool enabled)
        {
            DiscordRelayEnabled = enabled;
        }
    }

    /// <summary>
    ///     Sent by the client to notify the server when it begins or stops typing.
    /// </summary>
    [Serializable, NetSerializable]
    public sealed class BwoinkClientTypingUpdated : EntityEventArgs
    {
        public NetUserId Channel { get; }
        public bool Typing { get; }

        public BwoinkClientTypingUpdated(NetUserId channel, bool typing)
        {
            Channel = channel;
            Typing = typing;
        }
    }

    /// <summary>
    ///     Sent by server to notify admins when a player begins or stops typing.
    /// </summary>
    [Serializable, NetSerializable]
    public sealed class BwoinkPlayerTypingUpdated : EntityEventArgs
    {
        public NetUserId Channel { get; }
        public string PlayerName { get; }
        public bool Typing { get; }

        public BwoinkPlayerTypingUpdated(NetUserId channel, string playerName, bool typing)
        {
            Channel = channel;
            PlayerName = playerName;
            Typing = typing;
        }
    }
}
