using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Serialization;

namespace Content.Shared._Sirius.Mapping;

/// <summary>
/// Error codes for the Sirius mapping selection/copy/paste tool. Client localizes these.
/// </summary>
public enum SiriusMappingError : byte
{
    None = 0,
    NoSelection,
    TooManyEntities,
    SerializationFailed,
    EmptyBuffer,
    InvalidCoordinates,
    LoadFailed,
}

[Serializable, NetSerializable]
public sealed class SiriusMappingSelectRequestEvent : EntityEventArgs
{
    public NetCoordinates Start { get; }
    public NetCoordinates End { get; }

    public SiriusMappingSelectRequestEvent(NetCoordinates start, NetCoordinates end)
    {
        Start = start;
        End = end;
    }
}

[Serializable, NetSerializable]
public sealed class SiriusMappingSelectResultEvent : EntityEventArgs
{
    public SiriusMappingError Error { get; }
    public List<NetEntity> Entities { get; }

    public SiriusMappingSelectResultEvent(SiriusMappingError error, List<NetEntity> entities)
    {
        Error = error;
        Entities = entities;
    }
}

[Serializable, NetSerializable]
public sealed class SiriusMappingCopyRequestEvent : EntityEventArgs
{
}

[Serializable, NetSerializable]
public sealed class SiriusMappingCopyResultEvent : EntityEventArgs
{
    public SiriusMappingError Error { get; }
    public int RootCount { get; }
    public int EntityCount { get; }
    public string PreviewPrototype { get; }
    public List<Box2> PastePreviewBoxes { get; }

    public SiriusMappingCopyResultEvent(
        SiriusMappingError error,
        int rootCount,
        int entityCount,
        string previewPrototype,
        List<Box2>? pastePreviewBoxes = null)
    {
        Error = error;
        RootCount = rootCount;
        EntityCount = entityCount;
        PreviewPrototype = previewPrototype;
        PastePreviewBoxes = pastePreviewBoxes ?? new List<Box2>();
    }
}

[Serializable, NetSerializable]
public sealed class SiriusMappingPasteRequestEvent : EntityEventArgs
{
    public NetCoordinates Target { get; }
    public Direction Direction { get; }
    public bool MultiPaste { get; }

    public SiriusMappingPasteRequestEvent(NetCoordinates target, Direction direction, bool multiPaste = false)
    {
        Target = target;
        Direction = direction;
        MultiPaste = multiPaste;
    }
}

[Serializable, NetSerializable]
public sealed class SiriusMappingPasteResultEvent : EntityEventArgs
{
    public SiriusMappingError Error { get; }
    public int EntityCount { get; }
    public bool BufferAvailable { get; }

    public SiriusMappingPasteResultEvent(SiriusMappingError error, int entityCount, bool bufferAvailable)
    {
        Error = error;
        EntityCount = entityCount;
        BufferAvailable = bufferAvailable;
    }
}
