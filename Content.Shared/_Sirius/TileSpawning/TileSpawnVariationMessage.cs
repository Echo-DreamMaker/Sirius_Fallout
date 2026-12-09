// #Sirius Add: network message for the "Variations" toggle in the tile spawn window.
using Robust.Shared.Serialization;

namespace Content.Shared._Sirius.TileSpawning;

/// <summary>
/// Client → Server: whether the tile spawn panel should apply a random sprite variant
/// to every tile placed by this session instead of always using variant 0.
/// </summary>
[Serializable, NetSerializable]
public sealed class TileSpawnVariationMessage : EntityEventArgs
{
    public bool Enabled { get; }

    public TileSpawnVariationMessage(bool enabled)
    {
        Enabled = enabled;
    }
}
