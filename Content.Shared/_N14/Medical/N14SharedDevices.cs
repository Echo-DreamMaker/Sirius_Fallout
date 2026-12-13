using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared._N14.Medical;

#region Coffee machine
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class N14CoffeeMachineComponent : Component
{
    [DataField, AutoNetworkedField]
    public string SlotId = "cup_slot";
}

[Serializable, NetSerializable]
public enum N14CoffeeMachineVisuals : byte
{
    Cup
}
#endregion

#region Toggleable device (operating light / robodoc)
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class N14ToggleableDeviceComponent : Component
{
    [DataField, AutoNetworkedField]
    public bool Enabled;
}

[Serializable, NetSerializable]
public enum N14ToggleableVisuals : byte
{
    Enabled
}
#endregion

#region Ignitable decorative light (candles)
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class N14IgnitableLightComponent : Component
{
    [DataField, AutoNetworkedField]
    public bool Lit;

    [DataField]
    public float LightRadius = 2f;

    [DataField]
    public float LightEnergy = 4f;
}
#endregion
