// #Sirius Add — rain waters hydroponics soil on exposed tiles.
// Mirrors SiriusRainCollectorSystem but targets PlantHolderComponent.WaterLevel
// (a float 0–100, not a solution) instead of a refillable solution.
using Content.Server.Botany.Components;
using Content.Server.Botany.Systems;
using Content.Shared.Light.Components;
using Content.Shared.Weather;
using Robust.Shared.Map.Components;

namespace Content.Server._Sirius.Weather;

public sealed class SiriusRainSoilWateringSystem : EntitySystem
{
    [Dependency] private readonly SharedMapSystem _map = default!;
    [Dependency] private readonly SharedWeatherSystem _weather = default!;
    [Dependency] private readonly PlantHolderSystem _plantHolder = default!;

    private static readonly ProtoId<WeatherPrototype>[] WateringWeathers =
    {
        "Rain",
        "Storm",
        "Hail",
        "SnowfallLight",
        "SnowfallMedium",
        "SnowfallHeavy",
        "SnowfallHeavyExtreme",
    };

    private const float Interval = 7f;
    private const float AmountPerInterval = 1f;
    private float _accumulator;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        _accumulator += frameTime;
        if (_accumulator < Interval)
            return;
        _accumulator -= Interval;

        var query = EntityQueryEnumerator<PlantHolderComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var holder, out var xform))
        {
            if (!IsRainingOn(xform))
                continue;

            _plantHolder.AdjustWater(uid, AmountPerInterval, holder);
            _plantHolder.CheckLevelSanity(uid, holder);
        }
    }

    private bool IsRainingOn(TransformComponent xform)
    {
        if (xform.MapUid == null || xform.GridUid == null ||
            !TryComp<WeatherComponent>(xform.MapUid.Value, out var weather))
        {
            return false;
        }

        var raining = false;
        foreach (var proto in WateringWeathers)
        {
            if (!weather.Weather.TryGetValue(proto, out var data))
                continue;

            if (data.State is WeatherState.Starting or WeatherState.Running)
            {
                raining = true;
                break;
            }
        }

        if (!raining)
            return false;

        if (!TryComp<MapGridComponent>(xform.GridUid.Value, out var grid))
            return false;

        TryComp<RoofComponent>(xform.GridUid.Value, out var roof);
        var tile = _map.GetTileRef(xform.GridUid.Value, grid, xform.Coordinates);

        if (tile.Tile.IsEmpty)
            return false;

        return _weather.CanWeatherAffect(xform.GridUid.Value, grid, tile, roof);
    }
}
