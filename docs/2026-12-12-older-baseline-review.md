# Unemployment review against the older baseline

> **Adversarial follow-up:** sizing is not established as the cause of all
> reported issues. The replay below isolates one factor, not the full failing
> build. See [the falsification review](2026-12-12-sizing-falsification.md).

The previous 1.6.5f1/1.7.0f1 comparison was too narrow to identify the earlier
regression. Three agents re-reviewed older native employment/service contracts,
RWH history, and historical production calculators. No game was launched and no
new production patch or build was deployed.

## Strongest isolated RWH change: November 16 mesh sizing

The core workplace and service calculations are unchanged from RWH 2.3.1
(`9abc93d`) through the 1.6.2 compatibility commit (`71d5674`) to RWH 2.3.7
(`3d147e9`). Commit `fd6d3d8` on November 16 then replaces `ObjectUtils.GetSize`
with `BuildingUtils.GetBuildingSize` in zoned and city-service staffing jobs:

- Earlier X/Z sizing: `2 * max(-min, max)` on each axis.
- Later X/Z sizing: `max - min`.
- Height is `bounds.max.y` in both versions.

These differ for off-center meshes. The new dimensions can be more geometrically
accurate while still causing a large reduction in an established city's job
capacities. The calculator does not migrate or preserve the previous job target.
The later capacity-restoration system keeps the new, smaller target; it cannot
restore the pre-change capacity.

Production job sources immediately before and at `fd6d3d8` were compiled side by
side with identical inputs. This isolates the boundary rather than attributing
all changes between two releases to one cause.

| Controlled fixture, same settings | RWH 2.3.7 / before change | After change / current |
| --- | ---: | ---: |
| Centered 40 x 50 m office | 642 | 642 |
| Corner-pivot 40 x 50 m office | 2,581 | 642 |
| Off-center 40 x 50 m office | 1,127 | 642 |
| Centered 150 x 100 m depot | 94 | 94 |
| Front-offset 150 x 101 m depot | 133 | 95 |

The depot's reduced prefab target applies to newly placed or updated facilities
through native initialization. Our recent broad synchronization additionally
applies it to existing service providers. Native staffing maintenance can then
dismiss workers by education category, even while other categories have vacancies.

## Replay against captured office geometry

The old and current production workplace jobs were also run on 585 office-prefab
bounds captured locally on December 6, excluding invalid mesh captures and
recorded ABC overrides. All non-geometry inputs were held constant: footprint
factor 1, default office coefficients, and zone maximum height 20. Results:

- 466 prefabs calculate fewer jobs; 119 are unchanged.
- 89 reductions are at least 10%; 30 are at least 25%.
- Summing each prefab once: 558,171 jobs before versus 503,859 afterward.
- Current target-restoration code produces exactly the same smaller targets as
  committed RWH 2.6 under these controlled inputs.

These are geometry sensitivity results, **not the tester's job counts or predicted
city unemployment**. Prefabs are counted once, not weighted by city instance
counts. The capture is not the tester's city, and its full company, zone, resource,
education and routing state is not replayed. Actual old/new footprint metadata
can differ as well.

Evidence in the parent workspace:

- `.tmp/rwh-old-baseline-review-20261212/results.txt`: exact commit-boundary fixtures.
- `.tmp/rwh-historical-captured-20261212/summary.json` and `captured-offices.csv`.
- `.tmp/rwh-service-history-20261212/results.txt`: historical/current service jobs.

## Older native game contracts

Historical assembly attributes verify 1.5.9f1, 1.6.0f1 and 1.6.2f1. The inspected
native worker-provider, industrial staffing, service capacity, upgrades and mode
contracts do not introduce a new clamp or service calculation across this range.
The shared RWH `m_WorkPerUnit` fields already lack native production consumers in
the available 1.5.6 source, so their removal is not an explanation for a recent
unemployment fix.

There is a real earlier job-routing change at game 1.6.0: job search adopts trip
priority cost limits and allows road routing for households with cars. With the
declared prefab defaults, the ceiling changes from 17,000 to
`17,000 * 96 / 128 * 1.1 = 14,025`. This can exclude some routes, particularly for
households without cars. Runtime prefab values can override those class defaults.
RWH leaves native job search in place, so this is a separate native behavior
boundary, not a stale RWH API override. It is less relevant if the working game
was already 1.6.0 or 1.6.2.

## Conclusion and next comparison

The November 16 sizing replacement is now the strongest isolated RWH regression
candidate: it demonstrably removes calculated job capacity, predates the 2.6
barrier change, affects both zoned and service staffing, and remains in the build
the tester received. The new service synchronization can expose the reduction to
more existing buildings. The separate missing-geometry-to-one-job risk in that
synchronization remains valid too.

This does not establish that the sizing change alone caused the tester's entire
8% to 19% increase. The next controlled comparison should isolate legacy versus
new **workplace/service sizing**, keep household sizing and all other changes
fixed, and measure actual capacity and worker losses in the affected save. Do not
apply a blanket household/geometry rollback or publish another capacity-only fix.
