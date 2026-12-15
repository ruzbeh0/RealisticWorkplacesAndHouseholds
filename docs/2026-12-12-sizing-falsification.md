# Falsification review: sizing does not establish the whole cause

Three agents independently challenged the sizing explanation. Verdict: the
November sizing change is a proven capacity sensitivity, but it has not been
established as the cause of the reporter's full unemployment and hiring failure.
The earlier ranking gave the isolated calculator results too much weight.

## Counterexamples and evidence limits

- Pure cargo terminals with cargo data, comfort zero, no watercraft refueling or
  other geometry-calculated category retain the old prefab capacity at zero
  global reduction. The old and current formulas both preserve 32 jobs in the
  controlled cargo fixture. The captured CargoTrainTerminal01/02 also list 32.
  Geometry does not directly explain zero staff at such an unchanged-capacity
  terminal. Indirect citywide effects are not ruled out.
- Native staffing converges after initial education-tier layoffs when the target,
  employer and complexity/level stay valid and stable. The corrected scheduling
  does not reveal a recurring native clamp that necessarily prevents valid hires.
  Sustained unfilled compatible jobs need vacancy, education and path-state data.
- The 585-office replay holds footprint factor 1 and zone maximum height 20. It
  executes calculators directly and does not reproduce the historical query or
  actual employee mix. It proves the X/Z sizing effect only. The full build also
  changes footprint computation and applies the 5% floor-area limit; these can
  offset or reverse the isolated reduction. For example, an old bounding area of
  twice the true area with factor .35 gives .70 true area, whereas a true bounding
  area with factor .95 gives .95 true area. This is an illustrative counterexample,
  not an observed reporter asset.
- The replay counts every prefab once. Its median reduction is about 3.3%; 188
  prefabs change by less than 1%, and 496 by less than 10%. Four signature assets
  contribute 44.2% of the summed raw-sizing loss. This is not a weighted estimate
  of jobs lost in a particular city and cannot predict an 8% to 19% change.
- The archived December 6 builds all already use the new sizing. The paired
  `baseline_181b36a_deletion_enabled` and `current_deletion_enabled` runs have
  similar employment (78,028 versus 78,145 workers at 512 ticks). The larger
  64,629-worker loss belongs to a separate later
  `corrected_residential_deletion_enabled` run. They must not be conflated or
  presented as a legacy-versus-new-sizing experiment. The playset includes
  Realistic JobSearch, RealLife, UrbanInequality and ABC, so none isolates RWH.
- Disabling RWH changes multiple capacity, household and simulation behaviors
  together. It supports an RWH association but does not isolate mesh sizing.

## Findings that remain valid

The source change can reduce job targets, and reducing education quotas can fire
workers while leaving other vacancies. The service synchronization added in this
chat also has a confirmed conditional missing-geometry-to-one-job failure path.
These are real behaviors and repair risks. Neither has been reproduced on the
reporter's actual affected employers.

The prior 116 managed checks validate their covered contracts, not sustained
employment, real hiring, route eligibility or the reporter's economic outcome.
No single cause for all reports is currently confirmed. Publication remains
unvalidated; another guessed capacity patch would not resolve that evidence gap.

## Decisive next evidence

For the same affected save and exact playset/settings, compare old and new builds
at equal simulation checkpoints. Capture actual employees and capacity per
employer, allocated/free jobs by education, compatible unemployed residents,
job-seeker path outcomes, and provider removal versus company deletion. Hold
household behavior fixed for the staffing comparison. This distinguishes an
initial capacity shock from sustained recruitment failure or workforce growth.

No game launch, official build, deployment or production-source change was made
in this review. Evidence includes parent workspace
`.tmp/rwh-native-employment-audit-20261212/FALSIFICATION.txt` and the historical
calculator/service probe directories referenced by the earlier review.
