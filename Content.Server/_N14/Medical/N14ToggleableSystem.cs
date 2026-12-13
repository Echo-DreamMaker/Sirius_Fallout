using Content.Shared._N14.Medical;
using Content.Shared.Popups;
using Content.Shared.Toggleable;
using Content.Shared.Verbs;
using Robust.Server.GameObjects;
using Robust.Shared.GameObjects;

namespace Content.Server._N14.Medical;

/// <summary>
/// Sirius Add: generic alt-interaction on/off for stationary devices (operating lamp, robodoc).
/// </summary>
public sealed class N14ToggleableSystem : EntitySystem
{
    [Dependency] private readonly AppearanceSystem _appearance = default!;
    [Dependency] private readonly SharedPointLightSystem _lights = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<N14ToggleableDeviceComponent, GetVerbsEvent<AlternativeVerb>>(OnAltVerb);
    }

    private void OnAltVerb(Entity<N14ToggleableDeviceComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanInteract || !args.CanAccess)
            return;

        var user = args.User;
        var enabled = !ent.Comp.Enabled;
        args.Verbs.Add(new AlternativeVerb
        {
            Text = enabled ? Loc.GetString("n14-device-enable") : Loc.GetString("n14-device-disable"),
            Act = () =>
            {
                ent.Comp.Enabled = enabled;
                Dirty(ent);
                _appearance.SetData(ent, N14ToggleableVisuals.Enabled, enabled);
                _appearance.SetData(ent, ToggleableLightVisuals.Enabled, enabled);
                if (TryComp(ent, out SharedPointLightComponent? light))
                    _lights.SetEnabled(ent, enabled, light);
                _popup.PopupEntity(enabled ? Loc.GetString("n14-device-enabled") : Loc.GetString("n14-device-disabled"), ent, user);
            }
        });
    }
}
