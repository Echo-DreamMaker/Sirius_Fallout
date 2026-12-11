using Content.Shared._Sirius.Sound;
using Content.Shared.CCVar;
using Robust.Shared.Configuration;
using Robust.Shared.Network;

namespace Content.Client._Sirius.Sound;

public sealed class HideAggroIconClientSystem : EntitySystem
{
    [Dependency] private readonly IConfigurationManager _cfg = default!;
    [Dependency] private readonly INetManager _net = default!;

    public override void Initialize()
    {
        base.Initialize();
        _net.Connected += OnConnected;
    }

    public override void Shutdown()
    {
        _net.Connected -= OnConnected;
        base.Shutdown();
    }

    private void OnConnected(object? sender, NetChannelArgs args)
    {
        Send(_cfg.GetCVar(CCVars.HideAggroIcon));
    }

    public void Send(bool hide)
    {
        RaiseNetworkEvent(new HideAggroIconEvent { Hide = hide });
    }
}
