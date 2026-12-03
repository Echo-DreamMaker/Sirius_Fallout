// #Sirius Add — marker for open containers that catch rainwater.
// The weather system only touches entities with this component, so sealed
// barrels and other solution containers are unaffected.
using Content.Shared.Chemistry.Reagent;
using Robust.Shared.Prototypes;

namespace Content.Server._Sirius.Weather;

[RegisterComponent]
public sealed partial class SiriusRainCollectorComponent : Component
{
    /// <summary>
    ///     Rain reagent to deposit. Defaults to water; map-specific variants can
    ///     override this for acid rain or dirty water.
    /// </summary>
    [DataField]
    public ProtoId<ReagentPrototype> Reagent = "Water";

    /// <summary>
    ///     Seconds between rainwater additions while rain is actually falling
    ///     on this entity's tile.
    /// </summary>
    [DataField]
    public float Interval = 10f;

    /// <summary>
    ///     Reagent units added per interval. The solution's own capacity is
    ///     authoritative, so a full barrel simply stops accepting water.
    /// </summary>
    [DataField]
    public float AmountPerInterval = 5f;

    /// <summary>
    ///     Runtime accumulator. Not serialized or networked.
    /// </summary>
    public float Accumulator;
}
