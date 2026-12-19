using Content.Shared._NC.Sponsor; // Forge-Change
using Content.Shared._Misfits.Supporter; // #Cythisiax Add - Patreon supporter loadouts
using Content.Shared.Customization.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.Manager;

namespace Content.Shared.Clothing.Loadouts.Prototypes;


[Prototype]
public sealed partial class LoadoutPrototype : IPrototype
{
    /// Formatted like "Loadout[Department/ShortHeadName][CommonClothingSlot][SimplifiedClothingId]", example: "LoadoutScienceOuterLabcoatSeniorResearcher"
    [IdDataField]
    public string ID { get; set; } = default!;

    [DataField]
    public ProtoId<LoadoutCategoryPrototype> Category = "Uncategorized";

    [DataField(required: true)]
    public List<ProtoId<EntityPrototype>> Items = new();

    /// Components to give each item on spawn
    [DataField]
    public ComponentRegistry Components = new();

    [DataField]
    public int Cost = 1;

    // #Sirius Add: display/order value for loadout editor and sorting.
    [DataField]
    public int Order;

    // #Sirius Add: max selections for this loadout (editor field; default 1).
    [DataField]
    public int MaxLimit = 1;

    // #Sirius Add: admin-editable visible name shown in lobby loadout UI.
    [DataField]
    public string DisplayName = string.Empty;

    /// Should this item override other items in the same slot
    [DataField]
    public bool Exclusive;

    [DataField]
    public bool CustomName = true;

    [DataField]
    public bool CustomDescription = true;

    [DataField]
    public bool CustomColorTint = false;

    [DataField]
    public bool CanBeHeirloom = false;

    [DataField]
    public List<CharacterRequirement> Requirements = new();

    [DataField]
    public string GuideEntry { get; set; } = "";

    [DataField(serverOnly: true)]
    public LoadoutFunction[] Functions { get; private set; } = Array.Empty<LoadoutFunction>();

    [DataField("sponsorLevel")]
    public SponsorLevel Level = SponsorLevel.None; // Forge-Change

    // #Cythisiax Added - Patreon supporter tier required to use this loadout. None = any player.
    // Mirrors sponsorLevel, but gated by the Misfits Patreon supporter system instead of Forge sponsors.
    [DataField("supporterTier")]
    public SupporterTier SupporterTier = SupporterTier.None;
}

/// This serves as a hook for loadout functions to modify one or more entities upon spawning in.
[ImplicitDataDefinitionForInheritors]
public abstract partial class LoadoutFunction
{
    public abstract void OnPlayerSpawn(
        EntityUid character,
        EntityUid loadoutEntity,
        IComponentFactory factory,
        IEntityManager entityManager,
        ISerializationManager serializationManager);
}
