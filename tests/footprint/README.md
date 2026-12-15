# Footprint geometry regressions

Run from the repository root with the .NET 10 SDK:

```powershell
dotnet run --project tests/footprint/FootprintRegression.csproj --configuration Release
```

This dependency-free harness compiles the actual production `FootprintGeometry`
helper. Cases cover native end-exclusive sub-area node ranges, adjacent-polygon
sentinels, final-buffer bounds, malformed ranges, large offsets, signed ray
crossings, shallow/horizontal edges, polygon winding, cyclic starts, concavity,
and duplicate closing vertices. Expected diamond membership is defined by its
analytic shape rather than another copy of the ray-crossing implementation.

These tests validate the pure geometry helper. They do not execute the complete
ECS footprint system, its caches, native polygon data, or city-loading callbacks;
those require separate integration checks.
