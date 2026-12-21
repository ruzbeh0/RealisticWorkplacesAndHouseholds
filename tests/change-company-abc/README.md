# ABC / Change Company instance ownership regression

Run `dotnet run --project tests/change-company-abc/ChangeCompanyAbcRegression.csproj` from the repository root.

Links the actual production ABCCompatibilitySystem, optional Change Company helper, and RWH component definitions. A dynamically loaded fixture assembly supplies the optional marker type without a Change Company dependency. Reflection invokes the actual private instance writer.

Checks direct company and property-renter matching, a manual zero value, shared-prefab unmarked companies, cache/provider field preservation, unrelated/deleted/temp entities, marker removal, disposed CC with retained markers, and reactivation. Managed ECS doubles only: this does not test native scheduling, Burst safety, actual CC Harmony callbacks, serialized byte remapping, or city unemployment.

Removal/inactive assertions deliberately invoke the writer again. They do not claim the unchanged ABC-signature refresh gate triggers a new invocation after CC Reset; that preexisting lifecycle limitation is outside this fix.
