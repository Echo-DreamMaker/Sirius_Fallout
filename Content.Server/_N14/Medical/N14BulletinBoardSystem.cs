using Content.Shared._N14.Medical;
using Content.Shared.Rounding;
using Content.Shared.Storage;
using Content.Shared.Storage.Components;
using Robust.Server.GameObjects;
using Robust.Shared.Containers;

namespace Content.Server._N14.Medical;

/// <summary>
/// Sirius Add: updates bulletin board fill level from storage contents.
/// </summary>
public sealed class N14BulletinBoardSystem : EntitySystem
{
    [Dependency] private readonly AppearanceSystem _appearance = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<N14BulletinBoardComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<N14BulletinBoardComponent, EntInsertedIntoContainerMessage>(OnChanged);
        SubscribeLocalEvent<N14BulletinBoardComponent, EntRemovedFromContainerMessage>(OnChanged);
    }

    private void OnStartup(Entity<N14BulletinBoardComponent> ent, ref ComponentStartup args)
    {
        Update(ent);
    }

    private void OnChanged(Entity<N14BulletinBoardComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        Update(ent);
    }

    private void OnChanged(Entity<N14BulletinBoardComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        Update(ent);
    }

    private void Update(EntityUid uid)
    {
        if (!TryComp<StorageComponent>(uid, out var storage))
            return;

        var used = storage.Container.ContainedEntities.Count;
        var level = used <= 0 ? 0 : Math.Min(2, used);
        _appearance.SetData(uid, StorageFillVisuals.FillLevel, level);
    }
}
