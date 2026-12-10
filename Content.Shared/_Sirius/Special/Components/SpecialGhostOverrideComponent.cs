namespace Content.Shared._Misfits.Special.Components;

/// <summary>
/// Sirius: marks entities that should use SPECIAL stats even though they are ghosts
/// (e.g. admin observers with maxed SPECIAL).
/// </summary>
[RegisterComponent]
public sealed partial class SpecialGhostOverrideComponent : Component;
