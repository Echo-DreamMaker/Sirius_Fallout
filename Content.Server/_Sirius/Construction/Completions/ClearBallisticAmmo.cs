// #Sirius Add: construction completion for assembling ballistic weapons empty.
using Content.Shared.Construction;
using Content.Shared.Weapons.Ranged.Components;
using JetBrains.Annotations;
using Robust.Server.Containers;
using Robust.Shared.GameObjects;

namespace Content.Server._Sirius.Construction.Completions;

[UsedImplicitly]
[DataDefinition]
public sealed partial class ClearBallisticAmmo : IGraphAction
{
    public void PerformAction(EntityUid uid, EntityUid? userUid, IEntityManager entityManager)
    {
        if (!entityManager.TryGetComponent(uid, out BallisticAmmoProviderComponent? provider))
            return;

        var containerSys = entityManager.EntitySysManager.GetEntitySystem<ContainerSystem>();
        containerSys.CleanContainer(provider.Container);

        provider.UnspawnedCount = 0;
        provider.SpawnedCountPredict = 0;
        entityManager.Dirty(uid, provider);
    }
}
