// #Sirius Change: removed old combat-mode ping sound (toggleoncombat.ogg) to avoid parallel sound with new combat toggle SFX.
// Event is kept because CombatModeSystem and SiliconInternalRadioSystem subscribe/use it.
namespace Content.Server._Misfits.CombatMode;

/// <summary>
/// Raised on an entity (server-only) when its combat mode transitions from OFF to ON.
/// </summary>
public sealed class CombatModeActivatedEvent : EntityEventArgs { }
