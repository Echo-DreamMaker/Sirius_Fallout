// #Sirius Add: extra infection sources for the expanded disease roster.
using Robust.Shared.Serialization.Manager.Attributes;

namespace Content.Shared._Sirius.Disease;

/// <summary>#Sirius Add: radiation currently present in the character's body.</summary>
[DataDefinition]
public sealed partial class SiriusRadiationSource : SiriusDiseaseSource
{
}

/// <summary>#Sirius Add: a food/drink entity with one of the listed prototypes was eaten.</summary>
[DataDefinition]
public sealed partial class SiriusIngestionSource : SiriusDiseaseSource
{
    [DataField(required: true)]
    public List<string> Prototypes { get; private set; } = new();
}

/// <summary>#Sirius Add: one of the listed reagents is present in the bloodstream.</summary>
[DataDefinition]
public sealed partial class SiriusReagentSource : SiriusDiseaseSource
{
    [DataField(required: true)]
    public List<string> Reagents { get; private set; } = new();

    [DataField]
    public float MinAmount { get; private set; } = 1f;
}

/// <summary>#Sirius Add: contact with dirty or irradiated water.</summary>
[DataDefinition]
public sealed partial class SiriusPoisonWaterSource : SiriusDiseaseSource
{
}

/// <summary>#Sirius Add: standing/swimming on a swamp tile, with no gas protection.</summary>
[DataDefinition]
public sealed partial class SiriusSwampTileSource : SiriusDiseaseSource
{
}

/// <summary>#Sirius Add: sleeping on a mattress that lies on bare ground.</summary>
[DataDefinition]
public sealed partial class SiriusSleepingMattressSource : SiriusDiseaseSource
{
}

/// <summary>#Sirius Add: being hurt by a ground spike trap.</summary>
[DataDefinition]
public sealed partial class SiriusSpikeTrapSource : SiriusDiseaseSource
{
    [DataField]
    public List<string> Prototypes { get; private set; } = new()
    {
        "MisfitsRoadSpikes",
        "MousetrapArmed",
        "N14BarricadeTanktrap",
    };
}

/// <summary>#Sirius Add: a bite or hit from an infected creature prototype.</summary>
[DataDefinition]
public sealed partial class SiriusAnimalAttackSource : SiriusDiseaseSource
{
    [DataField(required: true)]
    public List<string> Creatures { get; private set; } = new();

    /// <summary>
    /// #Sirius Add: roll the chance on every bite instead of requiring the 3.75% animal carrier flag.
    /// Used by diseases that are endemic to a species, such as rabies in wild dogs.
    /// </summary>
    [DataField]
    public bool IgnoreCarrier { get; private set; }
}

/// <summary>#Sirius Add: a scream from an infected creature prototype.</summary>
[DataDefinition]
public sealed partial class SiriusAnimalScreamSource : SiriusDiseaseSource
{
    [DataField(required: true)]
    public List<string> Creatures { get; private set; } = new();

    [DataField]
    public float Radius { get; private set; } = 4f;
}
