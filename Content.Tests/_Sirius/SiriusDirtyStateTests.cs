using Content.Server._Sirius.Dirtiness;
using Content.Shared._Sirius.Dirtiness;
using NUnit.Framework;

namespace Content.Tests._Sirius;

// #Sirius Add: guards the seven cleanliness thresholds used by the HUD and SPECIAL modifier.
public sealed class SiriusDirtyStateTests
{
    [TestCase(0f, SiriusDirtyState.Animal)]
    [TestCase(5f, SiriusDirtyState.Animal)]
    [TestCase(5.01f, SiriusDirtyState.VeryDirty)]
    [TestCase(10f, SiriusDirtyState.VeryDirty)]
    [TestCase(10.01f, SiriusDirtyState.Dirty)]
    [TestCase(15f, SiriusDirtyState.Dirty)]
    [TestCase(15.01f, SiriusDirtyState.SlightlySmelly)]
    [TestCase(20f, SiriusDirtyState.SlightlySmelly)]
    [TestCase(20.01f, SiriusDirtyState.RelativelyClean)]
    [TestCase(25f, SiriusDirtyState.RelativelyClean)]
    [TestCase(25.01f, SiriusDirtyState.Clean)]
    [TestCase(30f, SiriusDirtyState.Clean)]
    [TestCase(30.01f, SiriusDirtyState.Fragrant)]
    [TestCase(40f, SiriusDirtyState.Fragrant)]
    public void CleanlinessMapsToExpectedState(float cleanliness, SiriusDirtyState expected)
    {
        Assert.That(SiriusDirtySystem.GetState(cleanliness), Is.EqualTo(expected));
    }

    [TestCase("Ghoul", 1f, 2f, 2f)]
    [TestCase("GhoulGlowing", 1f, 2f, 2f)]
    [TestCase("Human", 1f, 2f, 1f)]
    [TestCase("SuperMutant", 1f, 2f, 1f)]
    [TestCase(null, 1f, 2f, 1f)]
    [TestCase("Ghoul", 2f, 2f, 4f)]
    public void SpeciesDecayMultiplierAppliesOnlyToGhouls(string species, float multiplier, float ghoulMultiplier,
        float expected)
    {
        Assert.That(SiriusDirtySystem.ApplySpeciesDecayMultiplier(species, multiplier, ghoulMultiplier),
            Is.EqualTo(expected).Within(0.0001f));
    }

    // #Sirius Add: terrain is matched by tile prototype id; water entities are not tiles.
    [TestCase("FloorDirt", 1.5f, 2f, 1.5f)]
    [TestCase("FloorDirtNew", 1.5f, 2f, 1.5f)]
    [TestCase("FloorDirtIndoors", 1.5f, 2f, 1.5f)]
    [TestCase("FloorPlanetDirt", 1.5f, 2f, 1.5f)]
    [TestCase("FloorSwampland", 1.5f, 2f, 2f)]
    [TestCase("FloorSwamplandBottomLeftCorner", 1.5f, 2f, 2f)]
    [TestCase("WaterRiver", 1.5f, 2f, 2f)]
    [TestCase("WaterShallow", 1.5f, 2f, 2f)]
    [TestCase("FloorSteelDirty", 1.5f, 2f, 1f)]
    [TestCase("N14FloorWaterSewerDeep", 1.5f, 2f, 1f)]
    [TestCase("FloorMetalWhite", 1.5f, 2f, 1f)]
    public void TerrainChangesDecayRate(string tileId, float dirtMultiplier, float swampMultiplier, float expected)
    {
        Assert.That(SiriusDirtySystem.TileDecayMultiplier(tileId, dirtMultiplier, swampMultiplier),
            Is.EqualTo(expected).Within(0.0001f));
    }

    // #Sirius Add: 30 starting points are now spent over 60 minutes on plain floor.
    [Test]
    public void StartingCleanlinessLastsSixtyMinutes()
    {
        var comp = new SiriusDirtyComponent();
        Assert.That(comp.StartingCleanliness / comp.DecayPerMinute, Is.EqualTo(60f).Within(0.0001f));
    }

    // #Sirius Change: третий грязный статус больше не штрафует харизму.
    [TestCase(SiriusDirtyState.Animal, -2)]
    [TestCase(SiriusDirtyState.VeryDirty, -1)]
    [TestCase(SiriusDirtyState.Dirty, 0)]
    [TestCase(SiriusDirtyState.SlightlySmelly, 0)]
    [TestCase(SiriusDirtyState.RelativelyClean, 0)]
    [TestCase(SiriusDirtyState.Clean, 1)]
    [TestCase(SiriusDirtyState.Fragrant, 2)]
    public void CharismaPenaltyMatchesDirtyState(SiriusDirtyState state, int expected)
    {
        Assert.That(SiriusDirtySystem.CharismaModifier(state), Is.EqualTo(expected));
    }
}
