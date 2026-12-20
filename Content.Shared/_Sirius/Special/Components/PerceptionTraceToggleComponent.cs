using Robust.Shared.GameStates;

namespace Content.Shared._Sirius.Special.Components;

/// <summary>
/// Marks an entity as able to toggle Perception Trace (ВХ Восприятия) via an action.
/// The action is granted only while the entity's effective Perception meets
/// <see cref="RequiredPerception"/>; the toggle state itself lives on the action
/// entity's <c>Toggled</c> flag.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class PerceptionTraceToggleComponent : Component
{
    /// <summary>
    /// Minimum effective Perception required to receive the toggle action.
    /// </summary>
    [DataField, AutoNetworkedField]
    public int RequiredPerception = 8;

    /// <summary>
    /// The granted toggle action entity, if any.
    /// </summary>
    [DataField, AutoNetworkedField]
    public EntityUid? ToggleActionEntity;
}
