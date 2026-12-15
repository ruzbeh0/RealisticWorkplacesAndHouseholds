# City-service staffing regressions

Run from the repository root:

```powershell
dotnet run --project tests/services/ServiceRegression.csproj --configuration Release
```

The harness links the production city-service prefab job, provider synchronization
job/system, and building formulas. It exercises 58 checks covering:

- Retaining the last positive job after reduction, intentional zero-worker assets,
  explicit zero park staffing, and ABC ownership.
- Pure cargo staffing at default settings and applying global reduction only once.
- Missing/non-building mesh geometry, invalid dimensions/UFF and effective footprint
  overflow/underflow across service branches; flat positive footprints remain valid.
- Preserving school, hospital and prison capacities after deferred playback when
  geometry is unusable; power production staffing still works without geometry.
- Existing service roots without instance mesh buffers, saved providers that were
  removed, native efficiency grace periods, and preserving employees/cooldowns.
- Excluding upgrade, owned, deleted, temporary, and unrelated unstaffed entities.
- Installed upgrade capacity, deleted upgrades, enrollment-limited school staffing,
  repeated synchronization, and disabling city-service calculations.

The managed ECS doubles execute production jobs and deferred commands. They do not
implement native Unity safety/dependencies, Burst execution, loading callback order,
or hiring. `CityUtils` is an explicit engine contract double based on the local
1.7.0 game source; the official build checks the real helper's signature. An actual
city test remains necessary for save loading, upgrades, schools and employment.
