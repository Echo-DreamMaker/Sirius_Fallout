// #Sirius Add: disease protection carried by clothing.
using Robust.Shared.GameObjects;
using Robust.Shared.Serialization.Manager.Attributes;

namespace Content.Shared._Sirius.Disease.Components;

/// <summary>
/// #Sirius Add: reduction of the chance to catch a disease while this item is in its intended
/// worn slot. The value is a fraction: 0.25 means the chance is multiplied by 0.75.
///
/// Stored on the clothing prototype itself so the value lives next to the sprite instead of a
/// hardcoded prototype-ID list. Clothing without an authored value can still have slot or
/// prototype-based protection, such as any inner layer or a gas mask.
/// </summary>
[RegisterComponent]
public sealed partial class SiriusDiseaseProtectionComponent : Component
{
    /// <summary>Fraction of the infection chance that is removed, from 0 to 1.</summary>
    [DataField]
    public float Protection = 0.1f;
}
