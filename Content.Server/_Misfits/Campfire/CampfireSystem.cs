// #Misfits Add - Server-side campfire appearance: toggles point light,
// ambient sound, AlwaysHotComponent, and appearance layer state.
using Content.Server.Atmos.Components;
using Content.Shared._Misfits.Campfire;
using Content.Shared.Audio;
using Content.Shared.Light.Components;
using Content.Shared.Temperature.Components;
using Robust.Server.GameObjects;
using Robust.Shared.Audio.Components;

namespace Content.Server._Misfits.Campfire;

public sealed class CampfireSystem : SharedCampfireSystem
{
    [Dependency] private readonly SharedAmbientSoundSystem _ambient = default!;
    [Dependency] private readonly SharedPointLightSystem _lights = default!;
    [Dependency] private readonly SharedAppearanceSystem _appearance = default!;

    protected override void UpdateAppearance(Entity<CampfireComponent> ent)
    {
        base.UpdateAppearance(ent);

        // #Sirius Change: fire active when fully lit or in embers/kindling phase.
        var active = ent.Comp.Lit || ent.Comp.Kindling;

        // Toggle point light
        if (TryComp<PointLightComponent>(ent, out var light))
            _lights.SetEnabled(ent, active, light);

        // Toggle ambient fire crackle sound
        if (TryComp<AmbientSoundComponent>(ent, out var ambientSound))
            _ambient.SetAmbience(ent, active, ambientSound);

        // Make the campfire an ignition source when actively burning/kindling (AlwaysHot = hot for IsHotEvent)
        if (active)
            EnsureComp<AlwaysHotComponent>(ent);
        else
            RemCompDeferred<AlwaysHotComponent>(ent);

        // Drive the appearance system (controls burning layer visibility)
        if (TryComp<AppearanceComponent>(ent, out var appearance))
        {
            _appearance.SetData(ent, CampfireVisuals.Lit, ent.Comp.Lit, appearance);
            _appearance.SetData(ent, CampfireVisuals.State, GetState(ent.Comp), appearance); //Sirius Add
        }
    }
}
