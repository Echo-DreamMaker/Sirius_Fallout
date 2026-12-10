namespace Content.Server._Sirius.Mapping;

/// <summary>
/// Marks a ladder endpoint so placing it can automatically pair with the opposite endpoint.
/// </summary>
[RegisterComponent, Access(typeof(SiriusLadderAutoLinkSystem))]
public sealed partial class SiriusLadderAutoLinkComponent : Component
{
    [DataField]
    public LadderSide Side = LadderSide.None;

    /// <summary>
    /// Only used for ladders loaded as part of a map. A runtime-placed ladder waits indefinitely.
    /// </summary>
    [DataField]
    public float MapLoadPairingTimeoutSeconds = 300f;
}

public enum LadderSide : byte
{
    None,
    Top,
    Bottom,
    Middle,
}
