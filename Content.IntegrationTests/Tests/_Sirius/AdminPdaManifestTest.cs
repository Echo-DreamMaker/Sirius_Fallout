using Content.Server.CartridgeLoader;
using Content.Server.CartridgeLoader.Cartridges;
using Content.Shared.CCVar;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;

namespace Content.IntegrationTests.Tests._Sirius;

// #Sirius Add: the admin PDA must keep its crew manifest even when unsecure PDAs are disabled.
[TestFixture]
public sealed class AdminPdaManifestTest
{
    [Test]
    public async Task AdminPdaKeepsCrewManifestWhenUnsecureViewersDisabled()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entities = server.ResolveDependency<IEntityManager>();
        var loader = server.ResolveDependency<IEntitySystemManager>().GetEntitySystem<CartridgeLoaderSystem>();

        await server.WaitAssertion(() =>
        {
            server.CfgMan.SetCVar(CCVars.CrewManifestUnsecure, false);

            var adminPda = entities.SpawnEntity("AdminPDA", MapCoordinates.Nullspace);
            var regularPda = entities.SpawnEntity("PassengerPDA", MapCoordinates.Nullspace);

            Assert.Multiple(() =>
            {
                Assert.That(TryGetInstalledManifest(loader, adminPda), Is.True,
                    "The admin PDA must keep the crew manifest program");
                Assert.That(TryGetInstalledManifest(loader, regularPda), Is.False,
                    "A regular PDA must still respect crewmanifest.unsecure");
            });
        });

        await pair.CleanReturnAsync();
    }

    private static bool TryGetInstalledManifest(CartridgeLoaderSystem loader, EntityUid pda)
    {
        return loader.TryGetProgram<CrewManifestCartridgeComponent>(pda, out _, installedOnly: true);
    }
}
