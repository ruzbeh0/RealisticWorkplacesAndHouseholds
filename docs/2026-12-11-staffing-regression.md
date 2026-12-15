# Staffing regression repair

> **December 12 review:** the tester still reports rising unemployment with this
> build. The checks below did not validate actual worker retention or establish
> the cause of the reported problem. Do not treat this document as release
> approval. See [the strict follow-up review](2026-12-12-staffing-review.md).

The v2.6 command-buffer correction made previously queued company ownership
markers and shared-prefab writes take effect. Marked companies then stopped
receiving capacity corrections, while vanilla continued changing their live
`WorkProvider.m_MaxWorkers`. A building's calculation also scaled shared company
workplace and production data.

Zoned companies now keep a per-company capacity target. Calculation runs before
vanilla's worker-provider pass; a lightweight restoration runs after the native
simulation adjustments. Processed companies remain eligible for calculation,
saved markers are refreshed, and stable targets do not generate redundant writes.
Shared company prefab capacities and production workloads are left unchanged.
Warehouses, extractors and ABC overrides keep their separate ownership paths.

City-service prefab calculations retain at least one job on assets that originally
had staff, while retaining deliberately zero-staffed assets and upgrades. Existing
service roots synchronize from the adjusted prefab using the game's own upgrade
and school-enrollment aggregation. This avoids a second geometry calculation and
double application of the global reduction. Service buildings no longer need a
prefab mesh buffer on the instance to receive that update. A staffed root whose
provider was removed can recover without replacing its employee buffer.

## Behavior and compatibility

The workplace component's serialized fields are unchanged. No save format
migration is introduced. Settings changes, property moves, unsupported properties,
and removal of ABC overrides refresh or invalidate targets on subsequent scans.
Explicit ABC zero-staff overrides are respected.

Fixed geometry-based capacity also supersedes vanilla's profit- and demand-driven
staffing reductions. This restores RWH's effective earlier behavior; normal job
matching, education requirements and commute routing still control hiring.
Restoring capacity does not assign employees or guarantee that every vacancy fills.

## Validation

The managed production-linked suites cover workplace restoration and shared data,
commercial and industrial companies, ABC ownership, warehouse repair, city-service
staffing, household geometry, footprint geometry, and economy field ownership.
An independent review checked vanilla system ordering, interval offsets, save
compatibility, and the deliberate fixed-capacity tradeoff.

All 116 checks passed: 24 workplace, 16 warehouse, 23 service, 21 household,
11 footprint, and 21 economy checks. The official Release build passed Unity
post-processing and Burst compilation for Windows, macOS and Linux with zero
errors and four existing warnings. Build and test logs are retained in the parent
workspace's `.tmp/rwh-staffing-fix-20261211/` directory.

Managed suites do not execute the game's full hiring, firing or economy simulation.
The official build validates Unity IL post-processing and Burst compilation.
The game was not launched for this change, as requested.

## Manual game check

1. Load an affected city with the local build and confirm the mod load path.
2. Compare office, industrial and commercial worker capacity over several
   simulation updates; capacity should retain the geometry-based target.
3. Check a cargo terminal and rail yard, including a facility with installed
   upgrades. Compare actual workers and the vacancy denominator separately.
4. Check a small staffed service with a nonzero global reduction, a deliberately
   zero-staff asset, and an ABC zero override.
5. Save/reload and confirm capacities, employees, and unrelated settings persist.
6. Watch company profitability, output and simulation performance in a large city.
