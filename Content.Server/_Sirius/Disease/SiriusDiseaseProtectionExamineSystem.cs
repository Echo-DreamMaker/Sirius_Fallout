// #Sirius Add: show disease protection in the armor examine details.
using Content.Server.Explosion.EntitySystems;
using Content.Shared._Sirius.Disease.Components;
using Content.Shared.Armor;
using Content.Shared.Stunnable;

namespace Content.Server._Sirius.Disease;

/// <summary>
/// Adds the disease-protection value of clothing to the armor examine window, after the
/// regular damage resistances and after the existing stamina/explosion custom lines.
/// </summary>
public sealed class SiriusDiseaseProtectionExamineSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SiriusDiseaseProtectionComponent, ArmorExamineEvent>(
            OnArmorExamine,
            after: new[] { typeof(StaminaDamageResistanceSystem), typeof(ExplosionSystem) });
    }

    private void OnArmorExamine(Entity<SiriusDiseaseProtectionComponent> ent, ref ArmorExamineEvent args)
    {
        var value = MathF.Round(ent.Comp.Protection * 100f, 1);
        if (value <= 0f)
            return;

        args.Msg.PushNewline();
        args.Msg.AddMarkup(Loc.GetString("sirius-armor-examine-disease", ("value", value)));
    }
}
