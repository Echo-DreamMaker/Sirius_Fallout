namespace Content.Shared._Sirius.Dirtiness;

// #Sirius Add: the dirt and lather visuals are separate child sprite entities. They must render
// above the mob's own sprite without touching the humanoid layer stack, which is rebuilt on
// every appearance update.

/// <summary>
/// #Sirius Add: marker of the child entity that draws the dirt overlay of a dirty mob.
/// </summary>
[RegisterComponent]
public sealed partial class SiriusDirtOverlayComponent : Component
{
}

/// <summary>
/// #Sirius Add: marker of the child entity that draws soap lather on a washed mob.
/// </summary>
[RegisterComponent]
public sealed partial class SiriusSoapOverlayComponent : Component
{
}
