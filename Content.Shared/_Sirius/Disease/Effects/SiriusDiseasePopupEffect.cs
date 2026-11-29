// #Sirius Add: a localized symptom message shown to the sick character.
using Content.Shared.Popups;
using Robust.Shared.Localization;
using Robust.Shared.Serialization.Manager.Attributes;

namespace Content.Shared._Sirius.Disease.Effects;

[DataDefinition]
public sealed partial class SiriusDiseasePopupEffect : SiriusDiseaseEffect
{
    [DataField(required: true)]
    public LocId Message { get; private set; } = string.Empty;

    [DataField]
    public PopupType Type { get; private set; } = PopupType.Small;

    public override void Effect(SiriusDiseaseEffectArgs args)
    {
        args.Entities.System<SharedPopupSystem>().PopupEntity(
            Loc.GetString(Message),
            args.Target,
            args.Target,
            Type);
    }
}
