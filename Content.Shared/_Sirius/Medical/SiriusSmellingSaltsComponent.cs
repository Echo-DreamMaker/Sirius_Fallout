using Content.Shared.Chemistry.Reagent;
using Content.Shared.DoAfter;
using Content.Shared.FixedPoint;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._Sirius.Medical;

/// <summary>
/// #Sirius Add: allows smelling salts to be used on living mobs as well (injects reagent).
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class SiriusSmellingSaltsComponent : Component
{
    [DataField, AutoNetworkedField]
    public TimeSpan Delay = TimeSpan.FromSeconds(4);

    [DataField, AutoNetworkedField]
    public ProtoId<ReagentPrototype> Reagent = "SmellingSalts";

    /// <summary>
    /// Amount of reagent (units) injected into the target.
    /// </summary>
    [DataField, AutoNetworkedField]
    public FixedPoint2 Amount = FixedPoint2.New(10);
}

[Serializable, NetSerializable]
public sealed partial class SiriusSmellingSaltsDoAfterEvent : SimpleDoAfterEvent;
