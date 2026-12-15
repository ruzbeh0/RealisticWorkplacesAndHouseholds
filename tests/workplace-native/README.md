# Optional native workplace scenario

`NativeWorkplaceScenario.cs` is deliberately outside `RWH/`, so the normal mod
project does not compile or ship it. It executes the actual production calculator
and restore systems in fresh **native Unity ECS worlds**, using real component
lookups, native chunk arrays, jobs, dependency tracking, and the compiled job code.
It never replaces `World.DefaultGameObjectInjectionWorld` and never loads or saves
a city. The fixture restores every global RWH setting it temporarily changes and
disposes its isolated world after each test.

The four public `[Test]` cases check:

1. Synchronous new-cache initialization, repeated overwrite/restore in one frame
   without command-buffer playback, and preservation of all provider cooldowns.
   The smaller capacity comes from the game's actual
   `CompanyUtils.GetIndustrialAndOfficeFittingWorkers` formula.
2. Differently sized buildings sharing a company prefab retain individual worker
   counts while shared workplace and production components remain unchanged.
3. Company- and building-prefab ABC ownership, including override removal.
4. Storage companies with a preexisting capacity cache remain excluded.

## Temporary test build

Copy the source into an isolated **Debug** copy of the RWH project and add a
non-copying reference to the installed `Colossal.TestFramework.dll`. At the **end**
of that temporary build's `Mod.OnLoad`, register the dynamically loaded scenario:

```csharp
RealisticWorkplacesAndHouseholds.Tests.NativeWorkplaceScenario.Register();
```

The helper adds an enabled `TestScenarioSystem.Scenario` with category
`(Category)1048576`, phase `TestPhase.Default`, and the scenario's concrete type.
Explicit registration is necessary because the framework's initial discovery
runs before dynamic mod loading. The descriptor name is
`RWH native workplace capacity regression`.

Run through the CS2 development test tool with category `1048576`. Verify that all
four named tests started and finished successfully, and that no RWH/native errors
were logged. The framework can mark an empty or failed-to-prepare scenario
successful, so a scenario-level success alone is insufficient.

## Limits

These tests manually call `SystemBase.Update()` and complete tracked native jobs.
They validate native job execution and component safety, but do not execute the
game's entire `IndustrialAISystem`, actual hiring/firing, saved-city migration,
or production `Game.UpdateSystem` phase/interval registration. Those ordering
contracts need a separate source audit or a full city integration test.

## Verified run

On December 5, 2026, all four native tests passed in game version
`1.7.0f1 (1452.d68f)` with the local RWH Burst library loaded, zero exceptions,
and zero errors. This run exercised isolated native ECS fixtures; it did not
reproduce an affected player's save or test the production simulation ordering.
