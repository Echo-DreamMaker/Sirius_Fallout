using Content.Shared.FixedPoint;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared._N14.Medical;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class N14IVDripComponent : Component
{
    [DataField] public string SlotId = "drip_slot";

    [DataField, AutoNetworkedField]
    public NetEntity? ConnectedTo;

    [DataField, AutoNetworkedField]
    public string BaseState = "drip0";

    [DataField, AutoNetworkedField]
    public string FillState = "";

    [DataField, AutoNetworkedField]
    public FixedPoint2 TransferPerUpdate = FixedPoint2.New(1);

    [DataField] public TimeSpan TransferDelay = TimeSpan.FromSeconds(2);
    [DataField] public TimeSpan NextTransfer = TimeSpan.Zero;
}

[Serializable, NetSerializable]
public enum N14IVDripVisuals : byte
{
    Base,
    Fill
}
