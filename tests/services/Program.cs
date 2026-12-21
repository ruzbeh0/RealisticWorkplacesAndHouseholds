using Game.Agents;
using Game.Buildings;
using Game.Common;
using Game.Prefabs;
using Game.Tools;
using RealisticWorkplacesAndHouseholds;
using RealisticWorkplacesAndHouseholds.Components;
using RealisticWorkplacesAndHouseholds.Jobs;
using RealisticWorkplacesAndHouseholds.Systems;
using Unity.Entities;

int passed = 0;
void Check(bool condition, string name) { if (!condition) throw new Exception(name); passed++; Console.WriteLine("PASS " + name); }
Fixture New() { JobChunkExtensions.Pending.Clear(); Mod.m_Setting = new(); return new(); }

var f = New(); f.SetPrefabWorkers(1); f.Calculate(0.1f);
Check(f.PrefabWorkers == 1, "positive one-job cargo prefab survives reduction rounding");
f = New(); f.SetPrefabWorkers(32); f.Calculate(0);
Check(f.PrefabWorkers == 32, "pure cargo preserves vanilla capacity at default reduction");
f.Calculate(0.1f); f.Sync();
Check(f.PrefabWorkers == 28 && f.Workers == 28, "instance uses the adjusted prefab without applying reduction twice");
f.Sync(); Check(f.Workers == 28, "repeated synchronization does not compound reduction");
f = New(); f.SetPrefabWorkers(0); f.Em.AddComponentData(f.Prefab, new TransportDepotData()); f.Calculate(0.1f);
Check(f.PrefabWorkers == 0, "zero-worker depot prefab remains intentionally unstaffed");
f = New(); f.Em.AddComponentData(f.Prefab, new ParkData()); f.Calculate(0.1f, zeroParks: true);
Check(f.PrefabWorkers == 0, "explicit zero park workers remains zero");
f = New(); f.Em.AddComponentData(f.Prefab, new ABCWorkplaceOverride()); f.Calculate(0.5f); f.Sync();
Check(f.PrefabWorkers == 32 && f.Workers == 7, "ABC prefab ownership prevents calculation and provider synchronization");
f = New(); f.SetPrefabWorkers(1); f.Calculate(1);
Check(f.PrefabWorkers == 1, "positive staffing minimum remains one at maximum reduction");

Fixture Park(LeisureType? type)
{
    var park = New();
    park.Em.AddComponentData(park.Prefab, new ParkData());
    if (type.HasValue) park.Em.AddComponentData(park.Prefab, new LeisureProviderData { m_LeisureType = type.Value });
    return park;
}
foreach (var type in new[] { LeisureType.Zoo, LeisureType.CityPark2, LeisureType.AmusementPark, LeisureType.NatureReserve })
{
    f = Park(type); f.Calculate(0); f.Sync();
    Check(f.PrefabWorkers == 32 && f.Workers == 32, $"{type} keeps original prefab and placed staffing");
    f = Park(type); f.Calculate(.25f); f.Sync(); f.Sync();
    Check(f.PrefabWorkers == 24 && f.Workers == 24, $"{type} applies global reduction once");
    f = Park(type); f.Calculate(0, configure: job => { job.vanilla_dlc_park_staffing = false; return job; });
    Check(f.PrefabWorkers == BuildingUtils.parkWorkers(40, 50, 30, 5, 80) && f.PrefabWorkers != 32,
        $"{type} opt-out retains area calculation");
}
foreach (var type in new LeisureType?[] { null, LeisureType.CityPark, LeisureType.CityBeach, LeisureType.Attractions, LeisureType.Amenities })
{
    f = Park(type); f.Calculate(0);
    Check(f.PrefabWorkers == BuildingUtils.parkWorkers(40, 50, 30, 5, 80), $"ordinary park formula preserved for {type}");
}
f = Park(LeisureType.Zoo); f.Calculate(0, zeroParks: true);
Check(f.PrefabWorkers == 0, "zero staffing overrides vanilla DLC staffing");
f = Park(LeisureType.Zoo); f.SetPrefabWorkers(0); f.Calculate(0);
Check(f.PrefabWorkers == 0, "DLC zero-job asset stays unstaffed");
f = Park(LeisureType.Zoo); f.Em.AddComponentData(f.Prefab, new ABCWorkplaceOverride()); f.Calculate(.25f); f.Sync();
Check(f.PrefabWorkers == 32 && f.Workers == 7, "ABC retains ownership of DLC jobs");

// A missing footprint must not convert a staffed asset into the formula's one-job floor.
f = New(); f.Em.GetBuffer<SubMesh>(f.Prefab).Clear(); f.Em.AddComponentData(f.Prefab, new TransportDepotData());
f.Calculate(0); f.Sync();
Check(f.PrefabWorkers == 32 && f.Workers == 32, "empty depot geometry preserves positive prefab and live provider capacity");
f = New(); f.Em.SetComponentData(f.Mesh, new MeshData()); f.Em.AddComponentData(f.Prefab, new TransportDepotData());
f.Calculate(0.25f);
Check(f.PrefabWorkers == 24, "non-building meshes retain fallback staffing with global reduction");

foreach (var type in new[] { typeof(ParkData), typeof(MaintenanceDepotData), typeof(TransportDepotData),
    typeof(GarbageFacilityData), typeof(TelecomFacilityData), typeof(PowerPlantData), typeof(HospitalData),
    typeof(PrisonData), typeof(WelfareOfficeData), typeof(AdminBuildingData), typeof(ResearchFacilityData),
    typeof(PostFacilityData), typeof(PoliceStationData), typeof(FireStationData), typeof(SchoolData) })
{
    f = New(); f.Em.GetBuffer<SubMesh>(f.Prefab).Clear();
    f.Em.Data[f.Prefab].Add(type, Activator.CreateInstance(type)); f.Calculate(0.25f);
    Check(f.PrefabWorkers == 24, $"unusable geometry preserves reduced fallback for {type.Name}");
}
foreach (var refuel in new[] { Game.Vehicles.EnergyTypes.None, Game.Vehicles.EnergyTypes.Fuel })
{
    f = New(); f.Em.GetBuffer<SubMesh>(f.Prefab).Clear();
    f.Em.SetComponentData(f.Prefab, new TransportStationData { m_ComfortFactor = 1, m_WatercraftRefuelTypes = refuel });
    f.Calculate(0.25f);
    Check(f.PrefabWorkers == 24, $"unusable passenger/port geometry preserves reduced fallback ({refuel})");
}
f = New(); f.Em.GetBuffer<SubMesh>(f.Prefab).Clear();
f.Em.SetComponentData(f.Prefab, new TransportStationData { m_ComfortFactor = 1, m_AircraftRefuelTypes = Game.Vehicles.EnergyTypes.Fuel });
f.Calculate(0.25f); Check(f.PrefabWorkers == 24, "unusable airport geometry preserves reduced fallback");
f = New(); f.Em.GetBuffer<SubMesh>(f.Prefab).Clear(); f.Calculate(0.25f);
Check(f.PrefabWorkers == 24, "pure cargo still receives global reduction without usable geometry");

f = New(); f.Em.GetBuffer<SubMesh>(f.Prefab).Clear();
f.Em.AddComponentData(f.Prefab, new SchoolData { m_StudentCapacity = 1300 });
f.Em.AddComponentData(f.Prefab, new HospitalData { m_PatientCapacity = 200 });
f.Em.AddComponentData(f.Prefab, new PrisonData { m_PrisonerCapacity = 300 }); f.Calculate(0.25f);
Check(f.PrefabWorkers == 24 && f.Em.GetComponentData<SchoolData>(f.Prefab).m_StudentCapacity == 1300 &&
    f.Em.GetComponentData<HospitalData>(f.Prefab).m_PatientCapacity == 200 &&
    f.Em.GetComponentData<PrisonData>(f.Prefab).m_PrisonerCapacity == 300,
    "invalid geometry preserves school, hospital and prison capacities through deferred playback");

foreach (float uff in new[] { 0f, -1f, float.NaN, float.PositiveInfinity })
{
    f = New(); f.Em.AddComponentData(f.Prefab, new TransportDepotData());
    f.Em.AddComponentData(f.Prefab, new UsableFootprintFactor { Value = uff }); f.Calculate(0);
    Check(f.PrefabWorkers == 32, $"invalid UFF does not erase depot staffing ({uff})");
}
foreach (var dimensions in new[] { (0f, 30f, 50f), (40f, 30f, 0f), (float.NaN, 30f, 50f),
    (40f, float.PositiveInfinity, 50f) })
{
    f = New(); f.SetGeometry(dimensions.Item1, dimensions.Item2, dimensions.Item3);
    f.Em.AddComponentData(f.Prefab, new TransportDepotData()); f.Calculate(0);
    Check(f.PrefabWorkers == 32, $"invalid raw dimensions retain depot capacity ({dimensions})");
}
f = New(); f.SetGeometry(1e20f, 30f, 50f); f.Em.AddComponentData(f.Prefab, new TransportDepotData());
f.Em.AddComponentData(f.Prefab, new UsableFootprintFactor { Value = float.MaxValue }); f.Calculate(0);
Check(f.PrefabWorkers == 32, "overflowing effective footprint retains depot capacity");
f = New(); f.SetGeometry(float.Epsilon, 30f, 50f); f.Em.AddComponentData(f.Prefab, new TransportDepotData());
f.Em.AddComponentData(f.Prefab, new UsableFootprintFactor { Value = float.Epsilon }); f.Calculate(0);
Check(f.PrefabWorkers == 32, "underflowing effective footprint retains depot capacity");
f = New(); f.SetGeometry(40, 0, 50); f.Em.AddComponentData(f.Prefab, new TransportDepotData()); f.Calculate(0);
Check(f.PrefabWorkers == 31, "flat positive footprint remains a valid one-floor calculation");

f = New(); f.Em.GetBuffer<SubMesh>(f.Prefab).Clear();
f.Em.AddComponentData(f.Prefab, new PowerPlantData { m_ElectricityProduction = 50000 });
f.Em.AddComponentData(f.Prefab, new SolarPoweredData());
f.Calculate(0.25f, configure: job => { job.more_electricity = true; job.solar_reduction = 0;
    job.use_powerplant_employees_per_gw = true; job.powerplant_employees_per_gw = 2; return job; });
Check(f.PrefabWorkers == 75 && f.Em.GetComponentData<PowerPlantData>(f.Prefab).m_ElectricityProduction == 50000,
    "power production staffing works without geometry while geometry scaling and solar division are skipped");
f = New(); f.Em.GetBuffer<SubMesh>(f.Prefab).Clear();
f.Em.AddComponentData(f.Prefab, new PowerPlantData { m_ElectricityProduction = 0 });
f.Calculate(0.25f, configure: job => { job.use_powerplant_employees_per_gw = true;
    job.powerplant_employees_per_gw = 2; return job; });
Check(f.PrefabWorkers == 24, "nonpositive power production retains reduced fallback staffing");

f = New();
Check(f.System.Queries[0].Entities.Contains(f.Root) && !f.Em.HasBuffer<SubMesh>(f.Root), "normal service instance without prefab mesh buffer is selected");
var employees = f.Em.GetBuffer<Employee>(f.Root); employees.Add(new Employee { m_Worker = f.Em.Create() });
var provider = f.Em.GetComponentData<WorkProvider>(f.Root); provider.m_UneducatedCooldown = 11; provider.m_EducatedCooldown = 19; provider.m_UneducatedNotificationEntity = f.Em.Create();
f.Em.SetComponentData(f.Root, provider); f.Sync();
var synced = f.Em.GetComponentData<WorkProvider>(f.Root);
Check(f.Workers == 32 && synced.m_EfficiencyCooldown == 37 && synced.m_UneducatedCooldown == 11 && synced.m_EducatedCooldown == 19 && synced.m_UneducatedNotificationEntity == provider.m_UneducatedNotificationEntity, "existing provider retains cooldowns and notification entities");
Check(ReferenceEquals(employees, f.Em.GetBuffer<Employee>(f.Root)) && employees.Count == 1, "existing employee buffer and workers are retained");
f = New(); f.Em.RemoveComponent<WorkProvider>(f.Root); f.Sync();
Check(f.Em.HasComponent<WorkProvider>(f.Root) && f.Workers == 32, "previously removed positive-capacity provider recovers on load");
Check(f.Em.GetComponentData<WorkProvider>(f.Root).m_EfficiencyCooldown == -120, "recovered provider gets vanilla efficiency grace period");
f = New(); f.SetPrefabWorkers(0); f.Em.RemoveComponent<WorkProvider>(f.Root); f.Sync();
Check(!f.Em.HasComponent<WorkProvider>(f.Root), "zero-staff facility does not gain a provider");
f = New(); f.Em.RemoveComponent<WorkProvider>(f.Root); f.Em.RemoveComponent<Employee>(f.Root); f.Sync();
Check(!f.Em.HasComponent<WorkProvider>(f.Root), "unrelated unstaffed entity without employee archetype is not repaired");

foreach (var exclusion in new[] { typeof(Owner), typeof(Game.Buildings.ServiceUpgrade), typeof(Deleted), typeof(Temp) })
{
    f = New(); f.Em.Data[f.Root].Add(exclusion, Activator.CreateInstance(exclusion)); f.Sync();
    Check(f.Workers == 7, $"provider synchronization excludes {exclusion.FullName}");
}
f = New();
var upgradePrefab = f.Em.Create(); f.Em.AddComponentData(upgradePrefab, new WorkplaceData { m_MaxWorkers = 10 });
var upgrade = f.Em.Create(); f.Em.AddComponentData(upgrade, new PrefabRef { m_Prefab = upgradePrefab });
f.Em.AddBuffer<InstalledUpgrade>(f.Root).Add(new() { m_Upgrade = upgrade }); f.Sync();
Check(f.Workers == 42, "installed upgrade staffing contributes through vanilla aggregation");
f.Em.AddComponentData(upgrade, new Deleted()); f.Sync();
Check(f.Workers == 32, "deleted upgrade staffing is excluded");
f = New(); f.Em.AddComponentData(f.Prefab, new SchoolData { m_StudentCapacity = 100 });
f.Em.SetComponentData(f.Prefab, new WorkplaceData { m_MaxWorkers = 100, m_MinimumWorkersLimit = 10 });
f.Em.AddBuffer<InstalledUpgrade>(f.Root); var students = f.Em.AddBuffer<Student>(f.Root); for (int i = 0; i < 50; i++) students.Add(new());
f.Sync(); Check(f.Workers == 50, "school enrollment staffing follows vanilla aggregation contract");
f = New(); Mod.m_Setting.disable_cityservices_calculations = true; f.Sync();
Check(f.Workers == 7, "disabled service calculations leave providers unchanged");
Console.WriteLine($"{passed} service regression checks passed.");

sealed class Fixture
{
    public readonly CityServicesWorkproviderUpdateSystem System = new();
    public EntityManager Em => System.EntityManager;
    public readonly Entity Prefab, Root, Mesh;
    public Fixture()
    {
        System.CreateForTest(); SystemAPI.Manager = Em;
        var parameters = Em.Create(); Em.AddComponentData(parameters, new BuildingEfficiencyParameterData { m_ServiceBuildingEfficiencyGracePeriod = 120 });
        Prefab = Em.Create(); Em.AddComponentData(Prefab, new PrefabData()); Em.AddComponentData(Prefab, new BuildingData());
        Em.AddComponentData(Prefab, new WorkplaceData { m_MaxWorkers = 32 });
        Em.AddComponentData(Prefab, new CargoTransportStationData()); Em.AddComponentData(Prefab, new TransportStationData());
        Mesh = Em.Create(); SetGeometry(40, 30, 50);
        Em.AddBuffer<SubMesh>(Prefab).Add(new() { m_SubMesh = Mesh });
        Root = Em.Create(); Em.AddComponentData(Root, new PrefabRef { m_Prefab = Prefab });
        Em.AddComponentData(Root, new CargoTransportStation()); Em.AddBuffer<Employee>(Root);
        Em.AddComponentData(Root, new WorkProvider { m_MaxWorkers = 7, m_EfficiencyCooldown = 37 });
    }
    public int PrefabWorkers => Em.GetComponentData<WorkplaceData>(Prefab).m_MaxWorkers;
    public int Workers => Em.GetComponentData<WorkProvider>(Root).m_MaxWorkers;
    public void SetPrefabWorkers(int workers) => Em.SetComponentData(Prefab, new WorkplaceData { m_MaxWorkers = workers });
    public void SetGeometry(float width, float height, float length) => Em.SetComponentData(Mesh,
        new MeshData { m_State = MeshFlags.Base, m_DecalLayer = Game.Rendering.DecalLayers.Buildings, m_Bounds = new(0, new(width, height, length)) });
    public void Calculate(float reduction, bool zeroParks = false, Func<UpdateCityServicesWorkplaceJob, UpdateCityServicesWorkplaceJob> configure = null)
    {
        SystemAPI.Manager = Em;
        var commands = new EntityCommandBuffer();
        object boxedJob = new UpdateCityServicesWorkplaceJob { global_reduction = reduction, zero_park_and_parking_workers = zeroParks, ecb = commands.AsParallelWriter(), industry_avg_floor_height = 5, depot_sqm_per_worker = 65, park_sqm_per_worker = 80, vanilla_dlc_park_staffing = true };
        foreach (var field in typeof(UpdateCityServicesWorkplaceJob).GetFields())
            if (field.FieldType.IsGenericType && field.FieldType.GetGenericTypeDefinition() == typeof(ComponentLookup<>))
                field.SetValue(boxedJob, Activator.CreateInstance(field.FieldType, Em));
        var job = (UpdateCityServicesWorkplaceJob)boxedJob;
        if (configure != null) job = configure(job);
        job.Execute(new ArchetypeChunk(Em, [Prefab]), 0, false, default);
        commands.Playback();
    }
    public void Sync() { System.LoadForTest(); JobChunkExtensions.Drain(); System.World.Barrier.Playback(); }
}
