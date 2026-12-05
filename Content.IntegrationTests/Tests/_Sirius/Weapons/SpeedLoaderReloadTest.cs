using Content.IntegrationTests.Tests._Misfits.GunSystem;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Weapons.Ranged.Components;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._Sirius.Weapons;

/// <summary>
/// #Sirius Fix regression: reloading must not be limited to a single round per operation.
/// Speed loaders (SpeedLoaderComponent) must fill the weapon completely in one action,
/// and ammo boxes must auto-repeat until the weapon is full.
/// </summary>
[TestFixture]
public sealed class SpeedLoaderReloadTest : BallisticAmmoProviderSetUp
{
    private const string Weapon = "N14WeaponSniper45-70BrushGun";

    private async Task<(EntityUid weapon, EntityUid used, BallisticAmmoProviderComponent weaponComp, BallisticAmmoProviderComponent usedComp)>
        SetupReload(string usedProto)
    {
        EntityUid weapon = default;
        EntityUid used = default;
        var user = sEntMan.GetEntity(player);

        await server.WaitPost(() =>
        {
            var coords = testMap.GridCoords;
            weapon = sEntMan.SpawnEntity(Weapon, coords);
            used = sEntMan.SpawnEntity(usedProto, coords);
        });

        var weaponComp = sEntMan.GetComponent<BallisticAmmoProviderComponent>(weapon);
        var usedComp = sEntMan.GetComponent<BallisticAmmoProviderComponent>(used);

        await server.WaitPost(() =>
        {
            // start with an empty weapon
            weaponComp.UnspawnedCount = 0;
            weaponComp.SpawnedCountPredict = 0;
            sEntMan.System<SharedHandsSystem>().TryPickupAnyHand(user, used, checkActionBlocker: false, animate: false);
        });

        await server.WaitRunTicks(2);
        return (weapon, used, weaponComp, usedComp);
    }

    private async Task Interact(EntityUid used, EntityUid weapon)
    {
        var user = sEntMan.GetEntity(player);
        await server.WaitPost(() =>
        {
            sEntMan.System<SharedInteractionSystem>()
                .InteractUsing(user, used, weapon, testMap.GridCoords);
        });
        await server.WaitRunTicks(sTime.TickRate * 8);
    }

    [Test]
    public async Task SpeedLoaderFillsWeaponCompletely()
    {
        var (weapon, used, weaponComp, usedComp) = await SetupReload("SpeedLoader45-70Tube");

        await Interact(used, weapon);

        Assert.That(weaponComp.AmmoCount, Is.EqualTo(weaponComp.Capacity));
    }

    [Test]
    public async Task AmmoBoxRepeatsUntilFull()
    {
        var (weapon, used, weaponComp, _) = await SetupReload("MagazineBox45-70");

        await Interact(used, weapon);

        Assert.That(weaponComp.AmmoCount, Is.EqualTo(weaponComp.Capacity));
    }
}
