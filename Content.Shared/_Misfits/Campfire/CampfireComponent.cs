// #Misfits Add - Campfire system ported from RMC-14. Provides lit/unlit campfires
// that consume fuel (wood, scrap) and emit light + ambient sound when burning.
using Content.Shared.DoAfter;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared._Misfits.Campfire;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class CampfireComponent : Component
{
    [DataField, AutoNetworkedField]
    public bool Lit;

    [DataField]
    public SoundSpecifier? LitSound = new SoundPathSpecifier("/Audio/Effects/sparks4.ogg");

    /// <summary>
    /// If true, the campfire requires fuel to be lit and stay lit.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool FuelRequired = true;

    [DataField, AutoNetworkedField]
    public int Fuel;

    [DataField]
    public int MaxFuel = 15; //Sirius Change: 5 -> 15 (boards)

    [DataField]
    public int FuelPerWood = 1;

    /// <summary>
    /// How long one unit of fuel burns.
    /// </summary>
    [DataField]
    public TimeSpan BurnDuration = TimeSpan.FromSeconds(60);

    [DataField, AutoNetworkedField]
    public TimeSpan? LitAt;

    [DataField]
    public TimeSpan ExtinguishDelay = TimeSpan.FromSeconds(2);

    // #Sirius Add: kindling/embers phase (15s) when lighting up or burning out.
    [DataField, AutoNetworkedField]
    public bool Kindling;

    [DataField, AutoNetworkedField]
    public TimeSpan? KindlingStartedAt;

    [DataField]
    public TimeSpan KindlingDuration = TimeSpan.FromSeconds(15);

    // #Sirius Add: when true, kindling is a burnout (fire goes out after embers) instead of ignition.
    [DataField, AutoNetworkedField]
    public bool KindlingToOut;

    // #Sirius Add: open/close door (stoves). When closed, cannot fuel/ignite/extinguish.
    [DataField, AutoNetworkedField]
    public bool CanOpenClose;

    [DataField, AutoNetworkedField]
    public bool Open = true;
}

[Serializable, NetSerializable]
public enum CampfireVisuals : byte
{
    Lit,
    State, //Sirius Add
}

// #Sirius Add: visual state for 6-state campfire.
[Serializable, NetSerializable]
public enum CampfireState : byte
{
    Cinder,   // no boards, burned out
    Unlit,    // has boards, not burning
    Embers,   // 15s kindling/dying animation
    Low,      // 1-5 min
    Medium,   // 6-10 min
    High,     // 11-15 min
    Open      // #Sirius Add: open door (stoves)
}

[Serializable, NetSerializable]
public sealed partial class CampfireExtinguishDoAfterEvent : SimpleDoAfterEvent
{
}
