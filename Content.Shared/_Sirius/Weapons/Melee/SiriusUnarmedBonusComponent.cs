using Content.Shared.Damage;
using Robust.Shared.GameStates;

namespace Content.Shared._Sirius.Weapons.Melee;

/// <summary>
/// Sirius: accumulated unarmed trait bonuses applied to fist weapons (castets/knuckles).
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class SiriusUnarmedBonusComponent : Component
{
    [DataField, AutoNetworkedField]
    public DamageSpecifier FlatDamageIncrease = new();

    [DataField, AutoNetworkedField]
    public float AttackRateMultiplier = 1f;

    [DataField, AutoNetworkedField]
    public float RangeMultiplier = 1f;
}
