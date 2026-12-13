using Content.Shared.FixedPoint;
using Robust.Shared.GameStates;

namespace Content.Shared._N14.Medical;

[RegisterComponent]
public sealed partial class N14RobodocComponent : Component
{
    [DataField] public string Reagent = "Tricordrazine";
    [DataField] public FixedPoint2 InjectAmount = FixedPoint2.New(30);
    [DataField] public TimeSpan InjectDelay = TimeSpan.FromSeconds(12);
    [DataField] public TimeSpan NextInject = TimeSpan.Zero;
    [DataField] public float Range = 1.5f;
}
