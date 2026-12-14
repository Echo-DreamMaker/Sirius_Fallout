using Content.Shared._N14.Medical;
using Robust.Shared.Random;

namespace Content.Server._N14.Medical;

/// <summary>
/// Sirius Add: picks a random cardinal direction on spawn.
/// </summary>
public sealed class N14RandomDirectionSystem : EntitySystem
{
    [Dependency] private readonly IRobustRandom _random = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;

    private static readonly Angle[] Directions =
    {
        Angle.Zero,
        Angle.FromDegrees(90),
        Angle.FromDegrees(180),
        Angle.FromDegrees(270),
    };

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<N14RandomDirectionComponent, MapInitEvent>(OnMapInit);
    }

    private void OnMapInit(Entity<N14RandomDirectionComponent> ent, ref MapInitEvent args)
    {
        _transform.SetLocalRotation(ent, _random.Pick(Directions));
    }
}
