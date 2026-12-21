# Workplace capacity regressions

Run from the repository root with the .NET 10 SDK:

```powershell
dotnet run --project tests/workplace/WorkplaceRegression.csproj --configuration Release
```

The console harness links the actual production workplace calculator, capacity
restore jobs/systems, building formulas, and capacity/override components. The
game/ECS surface is replaced by a small managed entity store. It is independent
of the warehouse harness and is excluded from the shipped mod assembly.

The regression reproduces the reported sequence: calculate a geometry-based
capacity, initialize its persistent marker/cache, simulate a vanilla overwrite,
and execute only the lightweight restore pass. Multiple repetitions must recover
the target without recalculating geometry or scaling shared company prefabs.

The cases also exercise:

- Existing saved markers and the load reset.
- Synchronous cache initialization before scheduled jobs, with no deferred-command
  playback required for restoration in the same frame.
- A cache whose target is stale while the live provider already matches geometry.
- Two differently sized buildings sharing one company prefab.
- Both company- and building-prefab ABC overrides, including their removal.
- Explicit zero-staff ABC overrides remain zero until the override is removed.
- Commercial restaurant capacity restoration, live staffing settings, and preservation
  of existing employees and shared production data.
- Storage, extractors, deleted entities, and temporary previews.
- Changes to settings, footprints, and rented properties.
- Unsupported properties and uninitialized cache values.
- Invalidated/late zone data and runtime disabling of both passes.
- Empty/excluded meshes, zero/nonfinite dimensions, invalid footprint factors,
  and overflow/underflow after footprint scaling retire stale targets without
  rewriting native capacity. Later valid geometry resumes calculation.
- Tiny positive geometry and small positive footprint factors retain minimum capacity;
  flat positive commercial/industrial footprints retain the existing one-floor calculation.
- Minimum capacity and stable capacities without provider or target-cache writes.
- Optional Change Company discovery with no external assembly present, a later
  assembly load, inactive/disposed metadata, null/wrong-assembly metadata, and a
  different active assembly following a disposed copy.
- Per-company manual capacity ownership, including changed and explicit zero
  values, existing or absent RWH caches, and restore-only target retirement
  before the next calculator pass.
- Unoverridden companies sharing prefabs, all three company sectors, and a
  negative control proving prefab components do not claim individual companies.
- Change Company Reset, bare override removal after observation, property and
  setting changes, load callbacks, and overlapping ABC ownership.
- Preservation of every native WorkProvider cooldown/notification field,
  employee buffers, shared production data, and unowned capacity-cache fields.

There are currently 44 cases. The optional-mod fixture emits a small assembly
with the documented `ChangeCompany.WorkplacesOverride` value-type component at
runtime, then exposes its assembly through the managed ModManager double. The
actual production compatibility helper discovers it and both production systems
consume that result. Tests model Change Company's public Apply/Reset operations
as component/provider mutations; they do not run its Harmony patch or copy RWH's
ownership algorithm.

Before the fix, the original calculator-only version of this harness reproduced
11 failures across 14 cases, including the applied-marker/vanilla-overwrite
sequence, shared-prefab mutation, ABC-override removal, and later settings/property
changes. The final suite adds coverage for the separate restore pass.

## Limits

The managed doubles execute jobs only when explicitly drained. They group chunks
by component archetype and enforce duplicate-add errors, but do not implement
native Unity job safety, change-version tracking, Burst parallel execution,
dependency publication, game phase registration, or frame interval offsets.
Tests explicitly call the calculator and restore systems in their intended order;
they do not prove that the real game schedules them in that order. A simulated
vanilla overwrite assigns a known smaller live capacity; it does not execute the
entire native economy simulation.

The compatibility tests verify discovery and ownership under the managed API
model. They do not prove Unity component registration, dynamic-handle safety,
or interoperability with the actual Change Company DLL. A bare override that is
added and removed entirely between RWH observations cannot be detected by this
design. Normal Change Company Reset also removes the RWH cache; observed manual
ownership retires it in either RWH pass before later removal.

Official mod compilation and an in-game test remain necessary to verify native
assemblies, Burst compilation, actual ordering, and saved-city behavior.
