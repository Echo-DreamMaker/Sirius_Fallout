using Robust.Shared.GameStates;

namespace Content.Shared._N14.SlowOnCollide;

/// <summary>
/// #Sirius Add: applies a temporary movement slowdown to entities hit by this projectile/throw.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class SlowOnCollideComponent : Component
{
    /// <summary>
    /// Multiplier applied to walk speed while slowed.
    /// </summary>
    [DataField]
    public float WalkSpeedModifier = 0.6f;

    /// <summary>
    /// Multiplier applied to sprint speed while slowed.
    /// </summary>
    [DataField]
    public float SprintSpeedModifier = 0.6f;

    /// <summary>
    /// How long the slowdown lasts.
    /// </summary>
    [DataField]
    public TimeSpan SlowTime = TimeSpan.FromSeconds(10);
}
