using Content.Shared.DoAfter;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared._Sirius.Wet;

/// <summary>
/// #Sirius Add: allows using an item (towel) on a wet character to remove the Wet status effect.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class SiriusTowelDryComponent : Component
{
    /// <summary>
    /// How long drying takes.
    /// </summary>
    [DataField, AutoNetworkedField]
    public TimeSpan Delay = TimeSpan.FromSeconds(4);
}

[Serializable, NetSerializable]
public sealed partial class SiriusTowelDryDoAfterEvent : SimpleDoAfterEvent;
