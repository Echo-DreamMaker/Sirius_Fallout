using Robust.Shared.Serialization;

namespace Content.Shared.Chat.TypingIndicator;

[Serializable, NetSerializable]
public enum TypingIndicatorVisuals : byte
{
    IsTyping,
    // Sirius-Start
    IsIdle
    // Sirius-End
}

[Serializable]
public enum TypingIndicatorLayers : byte
{
    Base
}
