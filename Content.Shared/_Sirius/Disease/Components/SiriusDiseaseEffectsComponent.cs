// #Sirius Add: event subscription anchor for active disease modifiers.
using Robust.Shared.GameObjects;

namespace Content.Shared._Sirius.Disease.Components;

/// <summary>
/// #Sirius Add: every mob gets this alongside the disease carrier. It exists so disease
/// modifier subscriptions never collide with the wound/organ subscriptions on the carrier.
/// </summary>
[RegisterComponent]
public sealed partial class SiriusDiseaseEffectsComponent : Component
{
}
