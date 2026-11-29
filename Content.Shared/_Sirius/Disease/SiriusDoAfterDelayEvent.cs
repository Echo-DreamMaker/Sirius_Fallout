// #Sirius Add: broadcast hook for disease-driven DoAfter delay changes.
using Robust.Shared.GameObjects;

namespace Content.Shared._Sirius.Disease;

/// <summary>#Sirius Add: subscribers multiply the delay of a newly started DoAfter.</summary>
[ByRefEvent]
public record struct SiriusDoAfterDelayEvent(EntityUid User, float Multiplier = 1f);
