# Household geometry regressions

Run from the repository root with .NET 10 and the installed modding toolchain's
`CSII_MANAGEDPATH` environment variable:

```powershell
dotnet run --project tests/household/HouseholdRegression.csproj --configuration Release
```

This harness links the actual production `UpdateHouseholdJob`, `BuildingUtils`,
`ResidentialGeometry`, and household/footprint components. It uses the installed
managed `Unity.Mathematics.dll` for real vector and quaternion arithmetic. Small
managed doubles replace the ECS surface; jobs execute directly against fixtures.

Coverage includes medium-density capacity-one recovery, missing-geometry recovery,
low-rent/mixed versus detached single-family classification, a single application
of the rowhome footprint factor, configurable conservative reduction limits,
rotation-aware lot-fit exceptions, identity/diagonal fallback, one-centimeter fit
tolerance, ABC ownership, and stable repeated capacity/rent calculations.
Edge cases include nonfinite footprint metadata, out-of-range factors and limits,
and equivalent positive/negative identity quaternions.
Capacity-one waterfront, old-town and unknown-ambience homes remain protected;
explicit apartment ambience and wide rowhomes converted to apartments recover.
The waterfront fixture uses captured native bounds, lot, level and footprint data.

The signature/Unite fixtures use bounds and lots captured from installed assets.
Their 90-degree rotation is supplied explicitly to isolate the geometry policy;
these fixtures do not independently establish the installed assets' transforms.
An additional Unité fixture uses its captured SubMesh quaternion and position,
full raw bounds, lot dimensions, and level to validate the actual transform path.

These are production-linked behavioral tests, not native ECS/Burst or complete
city-loading tests. They do not model query change versions, callback ordering,
population migration, shared asset-loading timing, or eviction flow. The pure
geometry tests also leave shared `BuildingUtils` behavior unchanged.
