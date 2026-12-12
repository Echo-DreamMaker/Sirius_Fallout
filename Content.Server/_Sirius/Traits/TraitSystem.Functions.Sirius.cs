// #Sirius Add: species-aware trait component replacement for merged metabolism perks.
using Content.Shared.Humanoid;
using Content.Shared.Traits;
using JetBrains.Annotations;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.Manager;

namespace Content.Server.Traits;

[UsedImplicitly]
public sealed partial class TraitReplaceComponentBySpecies : TraitFunction
{
    /// <summary>
    /// Components applied when the entity's humanoid species matches one of the entries.
    /// </summary>
    [DataField, AlwaysPushInheritance]
    public Dictionary<string, ComponentRegistry> SpeciesComponents { get; private set; } = new();

    /// <summary>
    /// Fallback components when no species-specific entry matches.
    /// </summary>
    [DataField, AlwaysPushInheritance]
    public ComponentRegistry DefaultComponents { get; private set; } = new();

    public override void OnPlayerSpawn(EntityUid uid,
        IComponentFactory factory,
        IEntityManager entityManager,
        ISerializationManager serializationManager)
    {
        var species = entityManager.TryGetComponent<HumanoidAppearanceComponent>(uid, out var humanoid)
            ? humanoid.Species.Id
            : string.Empty;

        var components = SpeciesComponents.TryGetValue(species, out var bySpecies)
            ? bySpecies
            : DefaultComponents;

        foreach (var (_, data) in components)
        {
            var comp = (Component) serializationManager.CreateCopy(data.Component, notNullableOverride: true);
            comp.Owner = uid;
            entityManager.AddComponent(uid, comp, true);
        }
    }
}
