using Content.Shared._Sirius.Mapping;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;

namespace Content.Client.Mapping;

/// <summary>
/// Client half of the Sirius mapping selection/copy/paste tool. Holds the latest
/// server-provided selection and copy buffer state and forwards requests.
/// </summary>
public sealed class SiriusMappingCopyClientSystem : EntitySystem
{
    [Dependency] private readonly IEntityNetworkManager _network = default!;

    public readonly List<EntityUid> SelectedEntities = new();

    public bool HasCopyBuffer { get; private set; }
    public string PreviewPrototype { get; private set; } = string.Empty;
    public readonly List<Box2> PastePreviewBoxes = new(); // #Sirius Add: magenta paste formation preview

    public event Action? SelectionChanged;
    public event Action<SiriusMappingCopyResultEvent>? CopyCompleted;
    public event Action<SiriusMappingError>? CopyFailed;
    public event Action<SiriusMappingPasteResultEvent>? PasteCompleted;
    public event Action<SiriusMappingError>? PasteFailed;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeNetworkEvent<SiriusMappingSelectResultEvent>(OnSelectResult);
        SubscribeNetworkEvent<SiriusMappingCopyResultEvent>(OnCopyResult);
        SubscribeNetworkEvent<SiriusMappingPasteResultEvent>(OnPasteResult);
    }

    public void RequestSelection(NetCoordinates start, NetCoordinates end)
    {
        _network.SendSystemNetworkMessage(new SiriusMappingSelectRequestEvent(start, end));
    }

    public void RequestCopy()
    {
        _network.SendSystemNetworkMessage(new SiriusMappingCopyRequestEvent());
    }

    public void RequestPaste(NetCoordinates target, Direction direction, bool multiPaste = false)
    {
        _network.SendSystemNetworkMessage(new SiriusMappingPasteRequestEvent(target, direction, multiPaste));
    }

    public void ClearSelection()
    {
        if (SelectedEntities.Count == 0)
            return;

        SelectedEntities.Clear();
        SelectionChanged?.Invoke();
    }

    public void ClearCopyBuffer()
    {
        HasCopyBuffer = false;
        PreviewPrototype = string.Empty;
        PastePreviewBoxes.Clear();
    }

    private void OnSelectResult(SiriusMappingSelectResultEvent ev)
    {
        SelectedEntities.Clear();

        foreach (var netEntity in ev.Entities)
        {
            if (TryGetEntity(netEntity, out var uid) && uid is { } entity)
                SelectedEntities.Add(entity);
        }

        SelectionChanged?.Invoke();
    }

    private void OnCopyResult(SiriusMappingCopyResultEvent ev)
    {
        if (ev.Error != SiriusMappingError.None)
        {
            CopyFailed?.Invoke(ev.Error);
            return;
        }

        HasCopyBuffer = true;
        PreviewPrototype = ev.PreviewPrototype;
        PastePreviewBoxes.Clear();
        PastePreviewBoxes.AddRange(ev.PastePreviewBoxes);
        CopyCompleted?.Invoke(ev);
    }

    private void OnPasteResult(SiriusMappingPasteResultEvent ev)
    {
        if (ev.Error != SiriusMappingError.None)
        {
            PasteFailed?.Invoke(ev.Error);
            return;
        }

        HasCopyBuffer = ev.BufferAvailable;
        PasteCompleted?.Invoke(ev);
    }
}
