# Native staffing investigation, December 12, 2026

Status: controlled comparisons, isolated JobSearch correction, and revised RWH
candidate validation completed. External reports remain unverified.

## What the evidence establishes

The observed symptoms have several possible mechanisms. A capacity reduction can
dismiss existing workers; company move-away can remove jobs; recruitment can be
delayed independently. The available evidence does not identify one cause for all
reported unemployment and empty freight/rail employers.

Three agents independently reviewed history, staffing contracts, services,
experiment scope, and results. Native tests use installed game **1.7.0f1**, an
untouched local Ruzpolis save, the same playset/settings, and a fresh process per
case. This is not the external tester's save or a recreation of their below-8%
starting unemployment. No city save is written; autosave is disabled in memory.

The diagnostic records actual employer capacity, Employee buffers and education
tiers, vacancy components, entity survival, Worker backlinks, native published
unemployment, and seeker/owner/path state. RWH's built-in CSV is also exported,
but its `Workers` column is a prefab estimate/value, **not actual employees**.
Outside connections and physical-property/upgrade rows are separated from real
employers. Native counter and structural-playback timing remain measurement limits.

## Controlled measurements

| Native unemployment | Current repair | Staffing calculations disabled | Legacy company bounds only |
| --- | ---: | ---: | ---: |
| Saved baseline | 13.87143% | 13.87143% | 13.87143% |
| 512 ticks | 17.80371% | 17.35687% | 16.00537% |
| 4,096 ticks | 16.17485% | 31.40716% | 14.24009% |
| 6,144 ticks | 18.51228% | not run | 16.59312% |
| 32,768 ticks | 13.93641% | not run | 13.30111% |

The current column uses the extended diagnostic run. Its separate short repeat
records 15.75582% at 4,096 ticks; asynchronous routing and instrumentation timing
produce variation, so small one-run differences are not conclusive. Values are
sampled checkpoints, not a continuous record of the maximum unemployment rate.

The staffing-disabled control retains RWH household/economy behavior, saved RWH
capacities and any pre-test initialization. It is not a whole-mod-off or vanilla
baseline. Its greater employment loss comes predominantly from surviving office
capacity collapsing under native fitting calculations when RWH restoration is
disabled. At 4,096 ticks both short arms retain 61 offices, but office employees
are 30,600 with the repair versus 17,975 in the control. Additional firm deaths or
population changes do not explain that difference.

The legacy sizing experiment changes exactly one company call back to
`ObjectUtils.GetSize`; current UFF, households, services, warehouses and staffing
restoration remain identical. All 61 source-file hashes and the single-line diff
were independently checked. This isolates the direct X/Z sizing effect; it is
not a complete historical-release replay. It supports sizing as a contributor,
with an endpoint difference of approximately 0.64 percentage points in this save.

The current run's 4,096-to-6,144 employment decline is dominated by one observed
office move-away, removing 2,579 Employee entries. Other surviving employers
collectively gain approximately 339. No bankruptcy cause was inferred from this.

At 32,768 ticks the current run's real service roots have **30,003 / 30,035**
staffing, including rail yard **94/94**, cargo train terminal **32/32**, harbor
**828/829**, and airport **3,095/3,121**. Every positive-capacity service root has
staff. The legacy company-only arm has similarly full services. These tests do
not reproduce lasting empty freight/rail employers, and previously staffed
terminals do not test initialization of a newly placed empty terminal.

The extended current and legacy-sizing scenarios and the short staffing-disabled
scenario pass.
The initial short current recording captures all requested ticks but fails later
on a UI `pages` TypeError during menu teardown; it is not counted as a pass.

## Separate JobSearch defect in this playset

The deployed Realistic JobSearch retry system is enabled, has matching seekers,
and reports `ShouldRunSystem=true`, but is scheduled at interval 1 / offset -1.
Native `Game.UpdateSystem.Update(phase, index, iteration)` requires
`(index & (interval - 1)) == (uint)offset`; that condition can never match here.
Its `LastSystemVersion` remains zero while the acceptance gate advances.

The deployed DLL, its registration, actual runtime parameters, and type identity
were checked. There is one relevant assembly/type identity, so duplicate loaded
types do not explain the issue. Nested offset inheritance overwrites the retry
system's normalized offset with the parent's unresolved sentinel. Explicit
simulation offset zero is the isolated proposed correction; gate thresholds and
retry policy remain unchanged.

The correction was built in an isolated JobSearch source copy and tested with
the original RWH binary restored. All 1,406 initial employers match at load and
tick 32 across 30 fields. The native scenario passes with zero errors. Runtime
retry updates advance, all 14 initially held seekers disappear after their
deadline, and no hold exceeds the configured cooldown at the later checkpoints.
Disappearance does not prove that every one of those owners became employed.

| At 32,768 ticks | Original JobSearch | Retry offset corrected |
| --- | ---: | ---: |
| Native unemployment | 13.93641% | 8.212619% |
| Native city workers | 78,632 | 83,387 |
| Job capacity | 105,439 | 105,430 |
| Overdue held seekers | 22,879 | 0 |

This demonstrates restored retry execution and release, with materially better
employment in this save. One asynchronous pair does not establish the exact
effect size in another city. Services are already almost full in both arms, so
the gain is predominantly elsewhere. The main JobSearch repository is untouched;
the tested patch/build is preserved separately and its original installation is
restored for final RWH testing.

The uncorrected current run contains 22,879 seeker holds older than the captured
21,845-tick cooldown at 32,768 ticks. Some target currently compatible vacancies,
including cargo employers. Seeker entities can duplicate owners, be commuters,
or belong to employed citizens: counts are not unemployment totals. This is a
confirmed local recruitment defect; whether the external testers use JobSearch
is unknown. It does not establish an RWH-only explanation.

## RWH safety changes added after the comparisons

- Unusable company dimensions or footprint factors retire the cached target and
  leave WorkProvider unchanged. Missing geometry no longer becomes a persistent
  one-worker override. Positive flat footprints preserve the existing one-floor
  behavior, and valid tiny geometry still has a minimum of one job.
- Service geometry formulas require finite positive X/Z, nonnegative height, and
  valid footprint scaling. Invalid geometry retains the existing staffing basis
  and school/hospital/prison capacities. Intentional zero staffing and ABC remain
  authoritative. Global reduction still applies to fallback staffing; the power
  production staffing option still works without geometry.

An attempted game-only service callback guard was **rejected and removed** after
native testing. The first smoke scenario passed its recording harness, but the
per-employer review caught TrainStation03 changing from prefab capacity 104 / live
capacity 108 to 20 / 24, with actual staff falling from 106 to 24. Removing a
calculation pass changed its previous-worker-count heuristic. That variant's
`AD23790A...` binary is retained only as rejected evidence and must not be shipped.
The existing callback behavior is preserved in the revised candidate. The same
review separated 91 added positions on 11 invalid-geometry service roots from
unrelated transient school-capacity timing differences. A fresh native repeat of
the revised `C7317899...` candidate passed before packaging it.

### Final RWH candidate

The final Release binary is
`C73178993C82AE1C881BB97EE3BF517861793CF82EFAB2D12EF48E8748B004A1`.
Official Unity processing and Burst compilation complete with 17 methods per
platform, zero errors, and four existing warnings. All 158 managed checks pass.

Its fresh 4,096-tick native scenario passes with zero errors. Nineteen independent
CSV assertions also pass, including a check that correctly rejects the earlier
callback variant despite that variant's passing recording harness:

- All 1,406 initial employers match the reference input.
- No load-time capacity cuts; exactly 107 restored positions across 14 roots.
  Eleven standalone missing-geometry repairs account for 91; three restored
  sports-upgrade contributions add 16 enrollment-limited school jobs.
- TrainStation03 retains prefab 104 / live 108 and ends at 108/108 valid staff.
  Cargo remains 32/32 and the rail yard 94/94.
- All 922 positive company targets match live provider capacities at tick 32;
  no positive-target mismatch is found at tick 4,096 either.
- At tick 4,096, all 29,487 service Employee entries have valid Worker backlinks,
  and no positive-capacity real service root is empty.

Native unemployment is 15.81016% at 4,096 ticks with the original JobSearch build;
this short test does not demonstrate elimination of the city's unemployment
spike or every reported recruitment problem. The extended JobSearch comparison
uses the preceding RWH repair binary, not this newly guarded binary. No long
combined-final-build or affected-reporter-save result is claimed.

The final RWH candidate remains installed locally. Its archive and a separate
tested JobSearch retry archive are under the workspace evidence deliverables
folder. The original JobSearch installation is restored; its main repository is
unchanged. The temporary recorder is retired outside the Mods directory. All
three original city-save checksums remain unchanged, and original settings and
built-in CSV exports are restored. Neither archive has been published.

Managed coverage: **158 passed** (31 workplace, 58 services, 16 warehouse,
21 household, 11 footprint, 21 economy). The new geometry guards are absent from
the extended native comparison binaries above; final candidate validation must
be reported separately. They prevent confirmed source-level failure paths but
are not established as the external reports' cause.

The 5% footprint option still limits the UFF heuristic, not raw mesh-bounds
changes or the final capacity difference. It does not cap every job reduction.

## Evidence

Workspace evidence is under `.tmp/rwh-live-staffing-20261212`, including exact
CSV snapshots, per-run source/binary provenance, native logs, independently
reviewed source manifests, and cohort/protocol reviews. Original input SHA256:
`B3C4D8105D695F3FA7DE0F2FC4AFFF4AC750DDDE52A23588DCA58BAE40A653CF`.

Publication still needs testing with an affected reporter's save/playset. The
current evidence cannot certify all reports
resolved or prove that no other configuration can regress.
