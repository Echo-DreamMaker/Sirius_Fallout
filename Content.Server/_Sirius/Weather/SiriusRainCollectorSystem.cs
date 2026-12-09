// #Sirius Add — open barrels fill from rain. Uses the shared weather exposure
// check so roofs, weather-immune tiles and BlockWeather entities still keep
// the contents dry.
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.FixedPoint;
using Content.Shared.Light.Components;
using Content.Shared.Weather;
using Robust.Shared.Map.Components;

namespace Content.Server._Sirius.Weather;

public sealed class SiriusRainCollectorSystem : EntitySystem
{
    [Dependency] private readonly SharedMapSystem _map = default!;
    [Dependency] private readonly SharedSolutionContainerSystem _solution = default!;
    [Dependency] private readonly SharedWeatherSystem _weather = default!;

    private static readonly ProtoId<WeatherPrototype>[] FillingWeathers =
    {
        "Rain",
        "Storm",
        "Hail",
        "SnowfallLight",
        "SnowfallMedium",
        "SnowfallHeavy",
        "SnowfallHeavyExtreme",
    };

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<SiriusRainCollectorComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var collector, out var xform))
        {
            if (!IsRainingOn(xform))
            {
                collector.Accumulator = 0f;
                continue;
            }

            collector.Accumulator += frameTime;
            if (collector.Accumulator < collector.Interval)
                continue;

            collector.Accumulator -= collector.Interval;

            if (!_solution.TryGetRefillableSolution((uid, null, null), out var soln, out _))
                continue;

            _solution.TryAddReagent(soln.Value, collector.Reagent,
                FixedPoint2.New(collector.AmountPerInterval), out _);
        }
    }

    private bool IsRainingOn(TransformComponent xform)
    {
        if (xform.MapUid == null || xform.GridUid == null ||
            !TryComp<WeatherComponent>(xform.MapUid.Value, out var weather))
        {
            return false;
        }

        var filling = false;
        foreach (var proto in FillingWeathers)
        {
            if (!weather.Weather.TryGetValue(proto, out var data))
                continue;

            if (data.State is WeatherState.Starting or WeatherState.Running)
            {
                filling = true;
                break;
            }
        }

        if (!filling)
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
