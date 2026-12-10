using Content.Shared.Weapons.Melee;

namespace Content.Shared._Sirius.Weapons.Melee;

/// <summary>
/// #Sirius Add: runtime marker added to every entity with a <see cref="MeleeWeaponComponent"/>.
/// Perk systems subscribe to melee events on this marker instead of on
/// <see cref="MeleeWeaponComponent"/> itself: the engine allows only one directed
/// component subscription per component/event pair, and several systems already use the melee weapon.
/// </summary>
[RegisterComponent, UnsavedComponent]
public sealed partial class SiriusMeleePerkComponent : Component;
