// #Sirius Add: show disease protection in the armor examine details.
using Content.Server.Explosion.EntitySystems;
using Content.Shared.Armor;
using Content.Shared.Clothing.Components;
using Content.Shared.Inventory;
using Content.Shared.Stunnable;

namespace Content.Server._Sirius.Disease;

/// <summary>
/// Adds the disease-protection value of clothing to the armor examine window, after the
/// regular damage resistances and after the existing stamina/explosion custom lines.
/// </summary>
public sealed class SiriusDiseaseProtectionExamineSystem : EntitySystem
{
    [Dependency] private readonly SiriusDiseaseSystem _diseases = default!;

    private static readonly SlotFlags[] ProtectedSlots =
    {
        SlotFlags.MASK,
        SlotFlags.HEAD,
        SlotFlags.OUTERCLOTHING,
        SlotFlags.INNERCLOTHING,
        SlotFlags.GLOVES,
    };

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ClothingComponent, ArmorExamineEvent>(
            OnArmorExamine,
            after: new[] { typeof(StaminaDamageResistanceSystem), typeof(ExplosionSystem) });
    }

    private void OnArmorExamine(Entity<ClothingComponent> ent, ref ArmorExamineEvent args)
    {
        var protection = 0f;
        foreach (var slot in ProtectedSlots)
        {
            if ((ent.Comp.Slots & slot) == SlotFlags.NONE)
                continue;

            protection = MathF.Max(protection, _diseases.GetItemDiseaseProtection(ent.Owner, slot));
        }

        var value = MathF.Round(protection * 100f, 1);
        if (value <= 0f)
            return;

        args.Msg.PushNewline();
        args.Msg.AddMarkup(Loc.GetString("sirius-armor-examine-disease", ("value", value)));
    }
}
