# Economy ownership regression

Run `dotnet run --project tests/EconomyRegression/EconomyRegression.csproj -c Release` from the RWH repository.

Links the actual production updater and executes repeated setting changes, multiple prefab baselines and preservation of unrelated fields. EngineContracts supplies a small managed ECS model and snapshot disposal counter. This does not execute Unity queries, scheduling, prefab resets or an actual world/save.
