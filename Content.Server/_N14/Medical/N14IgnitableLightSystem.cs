using Content.Server.Atmos.Components;
using Content.Server.Atmos.EntitySystems;
using Content.Shared._N14.Medical;
using Content.Shared.Popups;
using Content.Shared.Toggleable;
using Content.Shared.Verbs;
using Robust.Server.GameObjects;
using Robust.Shared.GameObjects;

namespace Content.Server._N14.Medical;

/// <summary>
/// Sirius Add: candles can be lit/extinguished with an alt-interaction and emit light while burning.
/// </summary>
public sealed class N14IgnitableLightSystem : EntitySystem
{
    [Dependency] private readonly FlammableSystem _flammable = default!;
    [Dependency] private readonly SharedPointLightSystem _lights = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly AppearanceSystem _appearance = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<N14IgnitableLightComponent, GetVerbsEvent<AlternativeVerb>>(OnAltVerb);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        // Keep the verb text and light in sync if the flame burns out or is extinguished by water.
        var query = EntityQueryEnumerator<N14IgnitableLightComponent, FlammableComponent>();
        while (query.MoveNext(out var uid, out var comp, out var flammable))
        {
            if (comp.Lit == flammable.OnFire)
                continue;

            comp.Lit = flammable.OnFire;
            Dirty(uid, comp);
            _appearance.SetData(uid, ToggleableLightVisuals.Enabled, comp.Lit);
            if (TryComp(uid, out SharedPointLightComponent? light))
                _lights.SetEnabled(uid, comp.Lit, light);
        }
    }

    private void OnAltVerb(Entity<N14IgnitableLightComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanInteract || !args.CanAccess)
            return;

        var user = args.User;
        var lit = !ent.Comp.Lit;
        args.Verbs.Add(new AlternativeVerb
        {
            Text = lit ? Loc.GetString("n14-candle-light") : Loc.GetString("n14-candle-extinguish"),
            Act = () =>
            {
                if (lit)
                    _flammable.Ignite(ent, ent);
                else
                    _flammable.Extinguish(ent);

                ent.Comp.Lit = lit;
                Dirty(ent);
                _appearance.SetData(ent, ToggleableLightVisuals.Enabled, lit);
                if (TryComp(ent, out SharedPointLightComponent? light))
                    _lights.SetEnabled(ent, lit, light);
                _popup.PopupEntity(lit ? Loc.GetString("n14-candle-lit") : Loc.GetString("n14-candle-extinguished"), ent, user);
            }
        });
    }
}
