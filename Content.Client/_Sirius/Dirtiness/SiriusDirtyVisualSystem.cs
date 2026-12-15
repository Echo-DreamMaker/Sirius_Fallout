using System.Collections.Generic;
using Content.Shared._Sirius.Dirtiness;
using Robust.Client.GameObjects;
using Robust.Shared.GameStates;

namespace Content.Client._Sirius.Dirtiness;

// #Sirius Add: the dirt overlay is a child sprite entity spawned by the server. The client picks
// the frame from the parent's networked cleanliness state and keeps the overlay scaled like the
// mob, so it also lines up on super mutants and other resized species.
public sealed class SiriusDirtyVisualSystem : EntitySystem
{
    // #Sirius Add: only the four filthiest states have art. RelativelyClean and above hide dirt.
    private static readonly Dictionary<SiriusDirtyState, string> DirtStates = new()
    {
        { SiriusDirtyState.Animal, "dirt4" },
        { SiriusDirtyState.VeryDirty, "dirt3" },
        { SiriusDirtyState.Dirty, "dirt2" },
        { SiriusDirtyState.SlightlySmelly, "dirt1" },
    };

    [Dependency] private readonly SpriteSystem _sprite = default!;

    // #Sirius Add: HumanoidAppearanceComponent already has a single AfterAutoHandleState subscriber
    // (HumanoidAppearanceSystem), so resizes are picked up lazily here instead of a duplicate hook.
    private const float ScaleSyncInterval = 0.2f;
    private float _scaleSyncTimer;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SiriusDirtOverlayComponent, ComponentStartup>(OnDirtOverlayStartup);
        SubscribeLocalEvent<SiriusDirtOverlayComponent, EntParentChangedMessage>(OnDirtOverlayParentChanged);
        SubscribeLocalEvent<SiriusSoapOverlayComponent, ComponentStartup>(OnSoapOverlayStartup);
        SubscribeLocalEvent<SiriusSoapOverlayComponent, EntParentChangedMessage>(OnSoapOverlayParentChanged);
        SubscribeLocalEvent<SiriusDirtyComponent, AfterAutoHandleStateEvent>(OnDirtyStateChanged);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        _scaleSyncTimer += frameTime;
        if (_scaleSyncTimer < ScaleSyncInterval)
            return;

        _scaleSyncTimer = 0f;

        var dirtQuery = EntityQueryEnumerator<SiriusDirtOverlayComponent, SpriteComponent>();
        while (dirtQuery.MoveNext(out var uid, out _, out var sprite))
        {
            SyncScale(uid, sprite);
        }

        var soapQuery = EntityQueryEnumerator<SiriusSoapOverlayComponent, SpriteComponent>();
        while (soapQuery.MoveNext(out var uid, out _, out var sprite))
        {
            SyncScale(uid, sprite);
        }
    }

    private void OnDirtOverlayStartup(Entity<SiriusDirtOverlayComponent> ent, ref ComponentStartup args)
    {
        RefreshDirtOverlay(ent);
    }

    private void OnDirtOverlayParentChanged(Entity<SiriusDirtOverlayComponent> ent, ref EntParentChangedMessage args)
    {
        RefreshDirtOverlay(ent);
    }

    private void OnSoapOverlayStartup(Entity<SiriusSoapOverlayComponent> ent, ref ComponentStartup args)
    {
        SyncScale(ent.Owner, Transform(ent).ParentUid);
    }

    private void OnSoapOverlayParentChanged(Entity<SiriusSoapOverlayComponent> ent, ref EntParentChangedMessage args)
    {
        SyncScale(ent.Owner, Transform(ent).ParentUid);
    }

    private void OnDirtyStateChanged(Entity<SiriusDirtyComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        RefreshChildren(ent.Owner);
    }

    private void RefreshChildren(EntityUid uid)
    {
        var children = Transform(uid).ChildEnumerator;
        while (children.MoveNext(out var child))
        {
            if (TryComp<SiriusDirtOverlayComponent>(child, out var dirt))
                RefreshDirtOverlay((child, dirt));

            if (HasComp<SiriusSoapOverlayComponent>(child))
                SyncScale(child, uid);
        }
    }

    private void RefreshDirtOverlay(Entity<SiriusDirtOverlayComponent> ent)
    {
        if (!TryComp<SpriteComponent>(ent.Owner, out var sprite))
            return;

        var parent = Transform(ent.Owner).ParentUid;
        SyncScale(ent.Owner, parent);

        if (!TryComp<SiriusDirtyComponent>(parent, out var dirty) ||
            !DirtStates.TryGetValue(dirty.State, out var state))
        {
            _sprite.SetVisible((ent.Owner, sprite), false);
            return;
        }

        _sprite.SetVisible((ent.Owner, sprite), true);
        _sprite.LayerSetRsiState((ent.Owner, sprite), 0, state);
    }

    private void SyncScale(EntityUid overlay, EntityUid parent)
    {
        if (!TryComp<SpriteComponent>(overlay, out var sprite))
            return;

        SyncScale(overlay, sprite, parent);
    }

    private void SyncScale(EntityUid overlay, SpriteComponent sprite)
    {
        SyncScale(overlay, sprite, Transform(overlay).ParentUid);
    }

    private void SyncScale(EntityUid overlay, SpriteComponent sprite, EntityUid parent)
    {
        if (!TryComp<SpriteComponent>(parent, out var parentSprite))
            return;

        // #Sirius Add: match parent sprite appearance so overlays scale/lie down with the mob.
        // Overlay sprite is noRot (like humanoids), so we don't inherit world-turn rotation visually.
        // We DO copy SpriteComponent.Rotation to follow RotationVisuals lying-down animation.
        if (sprite.Scale != parentSprite.Scale)
            _sprite.SetScale((overlay, sprite), parentSprite.Scale);

        if (sprite.Offset != parentSprite.Offset)
            _sprite.SetOffset((overlay, sprite), parentSprite.Offset);

        if (sprite.Rotation != parentSprite.Rotation)
            _sprite.SetRotation((overlay, sprite), parentSprite.Rotation);
    }
}
