using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared._N14.Medical;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class N14OxygenStandComponent : Component
{
    [DataField] public string SlotId = "tank_slot";

    [DataField, AutoNetworkedField]
    public NetEntity? ConnectedTo;
}

[Serializable, NetSerializable]
public enum N14OxygenStandVisuals : byte
{
    HasTank,
    Connected
}
