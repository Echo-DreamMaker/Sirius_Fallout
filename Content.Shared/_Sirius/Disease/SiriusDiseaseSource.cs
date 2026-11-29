// #Sirius Add: environmental infection sources evaluated every few seconds.
using Robust.Shared.Serialization.Manager.Attributes;

namespace Content.Shared._Sirius.Disease;

/// <summary>
/// #Sirius Add: base for a way to catch a disease. Chance is rolled once per source check.
/// </summary>
[ImplicitDataDefinitionForInheritors]
public abstract partial class SiriusDiseaseSource
{
    // #Sirius Change: default source chance halved (0.05 -> 0.025).
    [DataField]
    public float Chance { get; private set; } = 0.025f;
}

/// <summary>#Sirius Add: being wet for long enough can cause a common cold.</summary>
[DataDefinition]
public sealed partial class SiriusWetSource : SiriusDiseaseSource
{
    [DataField]
    public float MinSeconds { get; private set; } = 60f;
}

/// <summary>
/// #Sirius Add: contact with a water entity can transmit a virus. Being wet or already
/// having another disease raises the chance.
/// </summary>
[DataDefinition]
public sealed partial class SiriusWaterSource : SiriusDiseaseSource
{
    [DataField]
    public float BaseChance { get; private set; }

    /// <summary>#Sirius Add: chance while touching dirty or irradiated water.</summary>
    [DataField]
    public float DirtyChance { get; private set; }

    // #Sirius Change: default wet chance halved (0.01 -> 0.005).
    [DataField]
    public float WetChance { get; private set; } = 0.005f;

    // #Sirius Add: legacy optional modifier, kept for inherited diseases.
    // #Sirius Change: legacy water carrier chance halved (0.025 -> 0.0125).
    [DataField]
    public float CarrierChance { get; private set; } = 0.0125f;

    [DataField]
    public string CarrierDisease { get; private set; } = string.Empty;

    /// <summary>#Sirius Add: showers are clean running water and must not spread viruses.</summary>
    [DataField]
    public bool IgnoreShowers { get; private set; } = true;
}

/// <summary>
/// #Sirius Add: transfusion from a tagged blood pack is the only way to catch the
/// engineered evolution virus. The reagent field records what the pack contains.
/// </summary>
[DataDefinition]
public sealed partial class SiriusTransfusionSource : SiriusDiseaseSource
{
    [DataField]
    public List<string> Tags { get; private set; } = new();

    [DataField]
    public string Reagent { get; private set; } = "MutatingBlood";
}

/// <summary>#Sirius Add: a badly damaged body part can become infected after some time.</summary>
[DataDefinition]
public sealed partial class SiriusWoundSource : SiriusDiseaseSource
{
    [DataField]
    public float MinDamage { get; private set; } = 5f;

    [DataField]
    public float MinSeconds { get; private set; } = 60f;
}

/// <summary>#Sirius Add: sustained high reagent levels (alcohol, drugs) damage an organ.</summary>
[DataDefinition]
public sealed partial class SiriusReagentAbuseSource : SiriusDiseaseSource
{
    [DataField]
    public List<string> Reagents { get; private set; } = new();

    [DataField]
    public float MinAmount { get; private set; } = 10f;

    [DataField]
    public float MinSeconds { get; private set; } = 120f;
}
