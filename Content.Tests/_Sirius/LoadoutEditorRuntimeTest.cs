using System.Collections.Generic;
using System.Linq;
using Content.Shared._Sirius.Administration.LoadoutEditor;
using Content.Shared.Clothing.Loadouts.Prototypes;
using Content.Shared.Customization.Systems;
using NUnit.Framework;
using Robust.Shared.IoC;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.Manager;

namespace Content.Tests._Sirius;

// #Sirius Add: guards the admin loadout editor's runtime prototype creation.
[TestFixture]
[TestOf(typeof(LoadoutEditorYaml))]
public sealed class LoadoutEditorRuntimeTest : ContentUnitTest
{
    private IPrototypeManager _prototypes = default!;

    [OneTimeSetUp]
    public void OneTimeSetup()
    {
        IoCManager.Resolve<ISerializationManager>().Initialize();
        _prototypes = IoCManager.Resolve<IPrototypeManager>();
        _prototypes.Initialize();
    }

    [Test]
    public void NewLoadoutBecomesIndexableAfterLoadRuntime()
    {
        // #Sirius Fix: LoadString alone only queues raw YAML; ReloadPrototypes must create the instance.
        const string category = "SiriusLoadoutEditorTestCategory";
        const string id = "SiriusLoadoutEditorTestLoadout";

        var info = new LoadoutEditorEuiState.LoadoutEditorItemInfo
        {
            Id = id,
            Category = category,
            DisplayName = "Тестовый лодаут",
            Cost = 3,
            JobIds = new List<string> { "Assistant" },
        };

        LoadoutEditorYaml.LoadRuntime(_prototypes, LoadoutEditorYaml.Category(category));
        LoadoutEditorYaml.LoadRuntime(_prototypes, LoadoutEditorYaml.Loadout(info));

        Assert.That(_prototypes.HasIndex<LoadoutCategoryPrototype>(category), Is.True);

        var proto = _prototypes.Index<LoadoutPrototype>(id);
        Assert.That(proto.DisplayName, Is.EqualTo(info.DisplayName));
        Assert.That(proto.Cost, Is.EqualTo(3));
        Assert.That((string) proto.Category, Is.EqualTo(category));
        Assert.That(proto.Requirements
            .OfType<CharacterJobRequirement>()
            .Any(r => r.Jobs.Any(j => (string) j == "Assistant")), Is.True);
    }

    [Test]
    public void DeltaYamlRoundTripsEditorFields()
    {
        var info = new LoadoutEditorEuiState.LoadoutEditorItemInfo
        {
            Id = "SiriusEditorDeltaTest",
            Category = "Items",
            DisplayName = "Delta test",
            Cost = 7,
            Order = -3,
            MaxLimit = 4,
            Exclusive = true,
            Items = new List<string> { "SiriusTestItem" },
            JobIds = new List<string> { "Assistant" },
            DepartmentIds = new List<string> { "Service" },
            SpeciesIds = new List<string> { "Human" },
            WhitelistedRequired = true,
            RestrictToJob = true,
            RestrictToDepartment = true,
        };

        var yaml = LoadoutEditorYaml.SerializeDelta(
            new[] { info },
            new[] { "OldLoadout" },
            new[] { "Items", "Custom" });

        Assert.That(LoadoutEditorYaml.TryParseDelta(
            yaml,
            out var loadouts,
            out var deleted,
            out var categories), Is.True);
        Assert.That(loadouts, Has.Count.EqualTo(1));
        Assert.That(deleted, Is.EquivalentTo(new[] { "OldLoadout" }));
        Assert.That(categories, Is.EquivalentTo(new[] { "Items", "Custom" }));

        var parsed = loadouts[0];
        Assert.That(parsed.Id, Is.EqualTo(info.Id));
        Assert.That(parsed.DisplayName, Is.EqualTo(info.DisplayName));
        Assert.That(parsed.Cost, Is.EqualTo(info.Cost));
        Assert.That(parsed.Order, Is.EqualTo(info.Order));
        Assert.That(parsed.MaxLimit, Is.EqualTo(info.MaxLimit));
        Assert.That(parsed.Exclusive, Is.EqualTo(info.Exclusive));
        Assert.That(parsed.Items, Is.EquivalentTo(info.Items));
        Assert.That(parsed.JobIds, Is.EquivalentTo(info.JobIds));
        Assert.That(parsed.DepartmentIds, Is.EquivalentTo(info.DepartmentIds));
        Assert.That(parsed.SpeciesIds, Is.EquivalentTo(info.SpeciesIds));
        Assert.That(parsed.WhitelistedRequired, Is.True);
        Assert.That(parsed.RestrictToJob, Is.True);
        Assert.That(parsed.RestrictToDepartment, Is.True);
    }
}
