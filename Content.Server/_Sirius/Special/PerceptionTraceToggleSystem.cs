using Content.Shared._Sirius.Special.Components;
using Content.Shared.Toggleable;

namespace Content.Server._Sirius.Special;

/// <summary>
/// Handles the Perception Trace toggle action: marks the ToggleActionEvent as handled
/// and requests a toggle so SharedActionsSystem flips Toggled on the action entity,
/// dirties it and refreshes the client icon.
/// </summary>
public sealed partial class PerceptionTraceToggleSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PerceptionTraceToggleComponent, ToggleActionEvent>(OnToggle);
    }

    private void OnToggle(EntityUid uid, PerceptionTraceToggleComponent comp, ToggleActionEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;
        args.Toggle = true;
    }
}
