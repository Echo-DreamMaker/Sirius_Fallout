// #Sirius Add: cure conditions for the expanded disease roster.
using Content.Shared.Damage;
using Robust.Shared.GameObjects;
using Robust.Shared.Serialization.Manager.Attributes;

namespace Content.Shared._Sirius.Disease;

/// <summary>#Sirius Add: radiation sickness ends once there is no radiation left in the body.</summary>
[DataDefinition]
public sealed partial class SiriusNoRadiationCure : SiriusDiseaseCure
{
    public override bool Cure(SiriusDiseaseEffectArgs args)
    {
        if (!args.Entities.TryGetComponent(args.Target, out DamageableComponent? damageable))
            return true;

        return !damageable.Damage.DamageDict.TryGetValue("Radiation", out var radiation) || radiation <= 0;
    }
}

/// <summary>
/// #Sirius Add: washing with soap restores cleanliness and cures diseases carried on the skin.
/// The washed status is set by soap reagent effects, not by ordinary water or a shower.
/// </summary>
[DataDefinition]
public sealed partial class SiriusWashedCure : SiriusDiseaseCure
{
    [DataField]
    public float MinCleanliness { get; private set; } = 30f;
}

/// <summary>
/// #Sirius Add: applying any item tagged Ointment cures diseases treated by topical medicine.
/// The server records the application when the healing DoAfter finishes.
/// </summary>
[DataDefinition]
public sealed partial class SiriusOintmentCure : SiriusDiseaseCure
{
}

/// <summary>
/// #Sirius Add: standing under a running shower without soap washes away a virus.
/// </summary>
[DataDefinition]
public sealed partial class SiriusShowerCure : SiriusDiseaseCure
{
    /// <summary>Soap turns the shower into a medicated wash, which is a different treatment.</summary>
    [DataField]
    public bool RequireNoSoap { get; private set; } = true;
}
