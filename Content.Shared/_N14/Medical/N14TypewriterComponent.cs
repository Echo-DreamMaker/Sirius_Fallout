using Robust.Shared.GameStates;

namespace Content.Shared._N14.Medical;

[RegisterComponent, NetworkedComponent]
public sealed partial class N14TypewriterComponent : Component
{
    [DataField]
    public string SlotId = "paper_slot";
}
