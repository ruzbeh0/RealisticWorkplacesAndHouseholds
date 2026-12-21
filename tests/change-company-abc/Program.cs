using System.Reflection;
using System.Reflection.Emit;
using Game.Common;
using Game.Companies;
using Game.Modding;
using Game.Prefabs;
using Game.SceneFlow;
using RealisticWorkplacesAndHouseholds.Components;
using RealisticWorkplacesAndHouseholds.Systems;
using Unity.Entities;

var checks = 0;
void Equal<T>(T expected, T actual, string message)
{ checks++; if (!Equals(expected, actual)) throw new Exception($"{message}: expected {expected}, actual {actual}"); }
var assembly = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("ChangeCompany"), AssemblyBuilderAccess.Run);
var module = assembly.DefineDynamicModule("Fixture");
var builder = module.DefineType("ChangeCompany.WorkplacesOverride", TypeAttributes.Public | TypeAttributes.Sealed,
    typeof(ValueType), [typeof(IComponentData)]);
builder.DefineField("Value", typeof(int), FieldAttributes.Public);
var marker = builder.CreateType();
var loaded = new ModManager.ModInfo { state = ModManager.ModInfo.State.Loaded,
    asset = new() { name = "ChangeCompany", assembly = assembly } };
GameManager.instance = new() { modManager = [loaded] };
var system = new ABCCompatibilitySystem();
system.CreateForTest();
var manager = system.EntityManager;
var prefab = manager.Create();
var otherPrefab = manager.Create();
Entity Company(Entity target, int workers, bool owned = false, bool renter = false)
{
    var entity = manager.Create();
    manager.SetComponentData(entity, new WorkProvider { m_MaxWorkers = workers, m_EfficiencyCooldown = 37 });
    manager.SetComponentData(entity, new RealisticWorkplaceData { version = 8, max_workers = 111, space_multiplier = .75f });
    if (renter)
    {
        var property = manager.Create(); manager.SetComponentData(property, new PrefabRef { m_Prefab = target });
        manager.SetComponentData(entity, new Game.Buildings.PropertyRenter { m_Property = property });
        manager.SetComponentData(entity, new PrefabRef { m_Prefab = otherPrefab });
    }
    else manager.SetComponentData(entity, new PrefabRef { m_Prefab = target });
    if (owned) manager.Data[entity].Add(marker, Activator.CreateInstance(marker));
    return entity;
}
var manual = Company(prefab, 77, owned: true);
var samePrefab = Company(prefab, 20);
var propertyManual = Company(prefab, 0, owned: true, renter: true);
var propertyUnmarked = Company(prefab, 21, renter: true);
var unrelated = Company(otherPrefab, 22);
var deleted = Company(prefab, 23); manager.AddComponent<Deleted>(deleted);
var temporary = Company(prefab, 24); manager.AddComponent<Game.Tools.Temp>(temporary);
var apply = typeof(ABCCompatibilitySystem).GetMethod("ApplyWorkProviderOverride", BindingFlags.NonPublic | BindingFlags.Instance);
void Apply(int workers) => apply.Invoke(system, [prefab, workers]);
int Workers(Entity entity) => manager.GetComponentData<WorkProvider>(entity).m_MaxWorkers;
Apply(50);
Equal(77, Workers(manual), "Active manual company remains owned");
Equal(111, manager.GetComponentData<RealisticWorkplaceData>(manual).max_workers, "Owned cache is not rewritten by ABC");
Equal(false, manager.HasComponent<Updated>(manual), "Owned entity is not marked Updated");
Equal(0, Workers(propertyManual), "Property-matched manual zero capacity is protected");
Equal(50, Workers(samePrefab), "Unmarked company sharing prefab still gets ABC");
Equal(50, Workers(propertyUnmarked), "Unmarked property renter still gets ABC");
Equal(50, manager.GetComponentData<RealisticWorkplaceData>(samePrefab).max_workers, "ABC cache update retained");
Equal(8, manager.GetComponentData<RealisticWorkplaceData>(samePrefab).version, "Cache version retained");
Equal(.75f, manager.GetComponentData<RealisticWorkplaceData>(samePrefab).space_multiplier, "Cache multiplier retained");
Equal((short)37, manager.GetComponentData<WorkProvider>(samePrefab).m_EfficiencyCooldown, "Provider cooldown retained");
Equal(true, manager.HasComponent<Updated>(samePrefab), "ABC Updated behavior retained");
Equal(22, Workers(unrelated), "Unrelated prefab untouched");
Equal(23, Workers(deleted), "Deleted excluded");
Equal(24, Workers(temporary), "Temp excluded");
manager.Data[manual].Remove(marker); Apply(51);
Equal(51, Workers(manual), "Marker removal permits ABC writer again");
Equal(0, Workers(propertyManual), "Remaining marker stays protected");
loaded.state = ModManager.ModInfo.State.Disposed; Apply(52);
Equal(52, Workers(propertyManual), "Inactive CC with retained serialized marker permits ABC");
Equal(52, manager.GetComponentData<RealisticWorkplaceData>(propertyManual).max_workers, "Inactive path restores ABC cache");
loaded.state = ModManager.ModInfo.State.Loaded;
manager.SetComponentData(propertyManual, new WorkProvider { m_MaxWorkers = 80, m_EfficiencyCooldown = 37 });
Apply(53); Equal(80, Workers(propertyManual), "Reloaded CC resumes ownership");
Equal(53, Workers(samePrefab), "Unmarked path remains active after lifecycle transitions");
Console.WriteLine($"PASS: {checks} ABC/Change Company production-linked assertions.");
