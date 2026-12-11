using Content.Shared._Sirius.Sound;

namespace Content.Client._Sirius.Sound;

public sealed class HideAggroIconClientSystem : EntitySystem
{
    public void Send(bool hide)
    {
        RaiseNetworkEvent(new HideAggroIconEvent { Hide = hide });
    }
}
