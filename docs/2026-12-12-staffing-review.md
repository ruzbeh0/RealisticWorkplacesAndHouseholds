# Strict follow-up review of unemployment regression

> The later [older-baseline review](2026-12-12-older-baseline-review.md) compares
> RWH 2.3.1/2.3.7 and game 1.5.9/1.6.0/1.6.2. It identifies a concrete November 16
> capacity-sizing change that the narrow 1.6.5/1.7 comparison below did not isolate.

The tester received the build created in this chat and reports unemployment
increasing from below 8% to above 19% over approximately 20 minutes. The reported
working baseline predates game 1.7. The prior repair is **not validated for
publication**. Three independent agents re-examined employment, services, and
historical/economic changes. No game was launched and no new mod was deployed.

## 1. Confirmed conditional regression in the added service synchronization

The previous service-instance query required a prefab `SubMesh` buffer on the
instance, so ordinary service roots were generally skipped. The new query and
`UpdateCityServicesWorkproviderJob` now apply the calculated prefab target to those
existing roots.

Production-linked offline probes show a live depot with capacity 100 becoming
capacity 1 when its prefab has an empty mesh buffer, or when all meshes fail the
Base/Buildings filter. The 100 employee entries remain immediately afterward.
Native `WorkProviderSystem` subsequently compares their education categories with
the new capacity and removes excess workers. Therefore the previous test that
an employee buffer was retained did not establish that employment was retained.

This is a real failure path introduced by broadening the live synchronization.
It is not proof of the tester's cause. The unrelated local December 6 prefab
export lists positive dimensions and capacities for RailYard01 (94), RailYard02
(134), Pack7-RailYard01 (48), and CargoTrainTerminal01/02 (32 each). Its 23 depot
prefabs contain no zero-dimension depot. Do not claim those captured yards
exhibited the synthetic missing-geometry failure.

Evidence: parent workspace `.tmp/rwh-services-review-20261212/results.txt`.
These are production service jobs with managed ECS doubles; native firing was
audited in source, not executed by those probes.

The installed `Game.dll` workplace-allocation calculation was also executed
directly, without creating a world or starting the game. For a level-3 Complex
employer, reducing capacity from 120 to 80 changes education slots from
`[0,15,45,45,15]` to `[0,10,30,30,10]`. A valid existing 50-person workforce
`[0,15,20,15,0]` then has five surplus workers in one category. Native firing leaves
45 employees and 35 vacancies. This proves that unemployment alongside vacancies
can follow a capacity reduction; it does not prove that reduction occurred in the
reporter's city. Evidence: parent workspace
`.tmp/rwh-native-employment-audit-20261212/installed-game-formula-results.txt`.

## 2. Previous causality claims were stronger than the evidence

The command-buffer change does activate processed markers that can stop later
capacity corrections. The offline historical comparison demonstrates this
mechanism. It does not prove that mechanism caused the reported unemployment.

The repair also forces geometry-based staffing before the native provider pass
and after native simulation adjustments. This overrides legitimate native
downsizing for profit and demand. Calling it equivalent to the earlier behavior
was too strong: the earlier calculator had a different independent interval and
offset, and the managed comparison did not execute the real scheduler or economy.

The shared `m_WorkPerUnit` fields written by old RWH code have no native runtime
consumers in the inspected game source. Native production uses
`ResourceData.m_NeededWorkPerUnit`. Removing those shared writes avoids unnecessary
mutation, but changing native production or bankruptcy through those particular
fields was not an established cause or fix for unemployment.

## 3. No core hiring contract change found across available game snapshots

The local decompile commits are `14a5671e` (1.6.5f1) and `8c5fbd6c` (1.7.0f1).
Exact tracked-file comparisons found no source differences in `WorkProviderSystem`,
`FindJobSystem`, `CitizenFindJobSystem`, `CitizenPathfindSetup`,
`CountWorkplacesSystem`, `EconomyUtils`, `CityUtils`,
`CityServiceWorkplaceInitializeSystem`, `IndustrialAISystem`, `CommercialAISystem`,
`PropertyProcessingSystem`, `HouseholdSpawnSystem`, or `ResidentialDemandSystem`.

The inspected differences include leisure cleanup and a `LackResources`
efficiency calculation. They do not establish a hiring-contract incompatibility.
Changed prefab/mode values, assets, other mods, and the actual 1.7.0f0 binary have
not been ruled out by this comparison with the available 1.7.0f1 snapshot.

## 4. Archived gameplay evidence contradicts an employment-safety conclusion

An existing December 6 run, with a related earlier capacity-restoration build,
recorded the following change over its first roughly 512 simulation ticks:

| Measure | Loaded paused | First checkpoint |
| --- | ---: | ---: |
| Resident Worker components | 81,343 | 64,629 |
| WorkProvider entities | 1,406 | 1,243 |
| Sum of provider capacities | 100,059 | 82,950 |
| Living resident citizens | 194,358 | 193,896 |

This is not the reporter's save, an isolated RWH run, or today's exact service
implementation. Provider counts include companies and services; the loss does
not establish company closures or bankruptcy. Nonetheless, the population fell
while worker counts fell sharply, so increased immigration cannot explain that
capture. The old evidence did not justify confidence that restoring capacity
preserved employment.

Evidence: parent workspace
`.tmp/rwh-residential-fix-20261206/logs/TestScenarios.log` and its diagnostic source.

## Required causal comparison

Use the same untouched affected save, current game, complete playset, RWH settings,
speed, and simulation-tick checkpoints for the pre-1.7 RWH source with only
necessary build compatibility changes, the failing build, and an RWH-disabled
control. Keep household/footprint changes separate from a staffing-only comparison.

Record employed and employable resident counts by education, actual employee
counts and capacity per employer, provider removal/deletion, native layoff reason,
company moving-away state, and service staffing. Aggregate unemployment and total
vacancies alone cannot distinguish layoffs, missing employers, education or route
mismatches, and workforce growth.

Obtain the affected save before the test, its complete mod list, RWH settings, and
the test logs. A second blanket capacity patch or another set of capacity-only
unit tests would not establish the cause. Publication should wait for a controlled
comparison that reproduces and removes the actual employment loss.
