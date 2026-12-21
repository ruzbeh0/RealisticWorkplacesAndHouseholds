# Warehouse behavioral regression harness

Run from the repository root with the .NET 10 SDK:

```powershell
dotnet run --project tests/warehouse/WarehouseRegression.csproj --configuration Release
```

This dependency-free console harness compiles the **actual production sources**
for `WarehouseUpdateSystem`, `UpdateWarehouseJob`, `BuildingUtils`, the optional
`ChangeCompanyCompatibility` resolver, and the three warehouse components.
It does not copy their algorithms or assert source text.
The harness stays outside the mod project and is not included in the mod DLL.

`Stubs.cs` supplies a deliberately small managed entity store, query-description
evaluator, component lookups, chunk view, deferred command recorder, and game API
types. Scheduled jobs execute only when the test drains the queue; commands
execute only at explicit playback. Adding an existing component/buffer throws,
which catches duplicate additions and unintended employee-buffer replacement.
There are no test framework or NuGet package dependencies.

The cases exercise:

- Repair OR-query membership: each missing component and initialized companies.
- Outside connection and deleted/temp exclusion; storage without `CompanyData`
  (cargo stations) is never touched.
- Zoned warehouses carrying a `ServiceDispatch` buffer get workplaces
  (regression for ee38672; vanilla adds that buffer to every storage company).
- Immediate component repair before deferred capacity jobs and ECB playback.
- Existing employees retained by the repair pass.
- Zero commands for unchanged capacity, changed capacity and provider cooldown.
- Preservation of prior workplace version/multiplier normalization semantics.
- ABC overrides on storage and property prefabs, immediate default initialization
  under an active override, and capacity updates after override removal.
- Subsequent settings, footprint, property-prefab, and mesh changes.
- Minimum capacity (1) when property/prefab mesh data is absent, for small
  buildings, and after `results_reduction`.
- The one-floor formula against the expected sizes in
  `research/warehouse_workplaces.md`.
- Consecutive prefab reuse for A,A,B,A,Null,Null,A, including distinct properties
  sharing one prefab, with geometry reads counted through the lookup double.
- A 1,000-company steady state that avoids synchronous dependency completion
  and repair-query materialization while retaining capacity updates.
- Capacity-scan cadence: on the interval, immediately after a repair, and on
  the first update after a save loads.
- Change Company is optional: a dynamically emitted assembly with the exact
  component identity appears only after the no-mod cases have run. Only a
  matching `Loaded` ModInfo activates ownership; retained disposed/unknown/error
  assemblies, unrelated loaded assemblies, and incomplete metadata do not.
- Explicit per-company Change Company ownership preserves capacity (including
  zero), cooldown, serialized cache fields, and existing Employee buffers while
  an unmarked warehouse sharing the same prefabs still calculates normally.
- Owned missing providers, caches and Employee buffers are not bootstrapped,
  including after deferred playback. An owned missing cache repeatedly remains
  absent without forcing full capacity scans on every tick.
- Removing an override resumes current settings and component repair; a fresh
  reconstructed world with restored ownership respects it on the first update.

## Limits

The world double exposes the correctly named `Game.EndFrameBarrier` only and
rejects unsupported systems; Unity's EndSimulation barrier is no longer aliased
to it. Actual barrier registration and producer ownership are also checked
against compiled mod/native assemblies by the suite's review contract harness.

These are portable **behavioral** tests, not native Unity ECS or Burst runtime
tests. The test doubles do not implement native archetype transitions, change
versions, job safety checks, dependency completion semantics, enabled masks,
parallel workers, or Unity ECB scheduling/playback rules. Chunk grouping here
uses complete component-type membership so optional ownership checks are uniform
within each fake chunk; real ECS chunk boundaries can reduce cache reuse further.
Completion counts only record calls to a fake `Complete`; geometry-read counts
describe the linked code paths under this managed model. Query timing and
performance are not measured, and these are not FPS measurements. Game components contain
only the fields used by these production sources, so actual game assemblies and
Burst compilation still need the official mod build.

The real game remains necessary to validate vanilla system ordering, saved cities, mod compatibility, and
benchmark performance. The harness provides repeatable coverage of the changed
warehouse logic without pretending to replace those checks.

The emitted Change Company component is a test fixture, not the actual mod or
its save serializer. These tests verify presence/type ownership and the linked
resolver against managed ModManager doubles; they do not execute Change Company's
Harmony patches, UI, or native Unity type registration. Save-like reconstruction
is not a real save round trip. The deferred-command model cannot establish
native UI callback versus EndFrameBarrier ordering for an override newly applied
after a warehouse command has already been queued. Owned missing-cache candidates
may still cause repair-query materialization/synchronization; the cadence check
only proves they do not trigger full capacity recalculation every tick.
