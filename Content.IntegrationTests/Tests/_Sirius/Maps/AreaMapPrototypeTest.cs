// #Sirius Add: paper area maps must keep their static texture and interactive UI.
using Content.Shared._Misfits.WastelandMap;
using Content.Shared.UserInterface;
using Robust.Shared.ContentPack;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Utility;

namespace Content.IntegrationTests.Tests._Sirius.Maps;

[TestFixture]
public sealed class AreaMapPrototypeTest
{
    // Sirius-Edit-Start
    [TestCase("SiriusSunnyvaleMap", "_Sirius/Maps/sunnyvale_map.png", "Карта Саннивейл")]
    [TestCase("SiriusSunnyvaleMapFolded", "_Sirius/Maps/sunnyvale_map.png", "Карта Саннивейл")]
    [TestCase("SiriusNewIslandMap", "_Sirius/Maps/newisland_map.png", "Карта Новый Остров")]
    [TestCase("SiriusNewIslandMapFolded", "_Sirius/Maps/newisland_map.png", "Карта Новый Остров")]
    public async Task AreaMapHasTextureAndInteractiveUi(string id, string texture, string expectedTitle)
    // Sirius-Edit-End
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entMan = server.ResolveDependency<IEntityManager>();
        var resMan = server.ResolveDependency<IResourceManager>();

        await server.WaitAssertion(() =>
        {
            var uid = entMan.SpawnEntity(id, new MapCoordinates(0, 0, map.MapId));

            Assert.That(entMan.TryGetComponent<WastelandMapComponent>(uid, out var comp), Is.True,
                $"{id} should be a wasteland map");
            Assert.That(comp.MapTexturePath?.ToString(), Is.EqualTo(texture),
                $"{id} should render the texture for its own area");
            Assert.That(comp.WorldBounds, Is.Not.EqualTo(default(Box2)),
                $"{id} should carry real world bounds");
            Assert.That(comp.MapTitle, Is.EqualTo(expectedTitle), // Sirius-Edit
                $"{id} should have a readable title");

            Assert.That(resMan.TryContentFileRead(new ResPath(texture), out _), Is.True,
                $"{id} texture must exist in Resources/Textures");

            Assert.That(entMan.HasComponent<ActivatableUIComponent>(uid), Is.True,
                $"{id} should open its UI when used");
            Assert.That(entMan.HasComponent<UserInterfaceComponent>(uid), Is.True,
                $"{id} should have the wasteland map BUI");
        });

        await pair.CleanReturnAsync();
    }
}
