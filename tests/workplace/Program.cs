using Game.Buildings;
using Game.Common;
using Game.Companies;
using Game.Economy;
using Game.Prefabs;
using Game.Tools;
using RealisticWorkplacesAndHouseholds;
using RealisticWorkplacesAndHouseholds.Components;
using RealisticWorkplacesAndHouseholds.Systems;
using Unity.Entities;

// Execute the production system/job and calculation; only game/ECS APIs are doubled.
internal static class Program
{
    private static int passed, failed;
    private static void Main()
    {
        Run("processed companies remain in the normal capacity query", ProcessedQuery);
        Run("cached marked capacity repairs repeated vanilla overwrites", ReversionAfterPlayback);
        Run("new companies get their capacity cache before deferred playback", SynchronousInitialization);
        Run("previously saved markers do not prevent the load reset", LoadedMarker);
        Run("repeated corrections preserve shared company prefab data", SharedPrefabStability);
        Run("different buildings sharing one company prefab retain individual capacities", SharedPrefabTenants);
        Run("ABC company-prefab override is respected and removal resumes updates", CompanyOverride);
        Run("ABC building-prefab override is respected and removal resumes updates", BuildingOverride);
        Run("Change Company workplace override is left alone and removal resumes updates", ChangeCompanyOverride);
        Run("storage companies are never handled by the workplace calculation", StorageExcluded);
        Run("deleted and temporary companies remain excluded", DeletedAndTempExcluded);
        Run("settings updates affect previously processed companies", SettingsChange);
        Run("footprint changes affect previously processed companies", FootprintChange);
        Run("moving to a different building recalculates capacity", PropertyChange);
        Run("industrial capacity recovers while extractors remain untouched", IndustryAndExtractors);
        Run("commercial capacity restores without changing shared production data", CommercialCapacity);
        Run("unchanged worker capacity does not change prefab data", UnchangedCapacity);
        Run("cache refreshes even when worker capacity already matches", StaleCacheRefresh);
        Run("uninitialized cache does not enforce a zero capacity", ZeroCacheIgnored);
        Run("mixed marked and new company chunks are handled together", MixedCompanyChunks);
        Run("unsupported properties are left untouched", UnsupportedProperty);
        Run("capacity reduction retains at least one workplace", MinimumCapacity);
        Run("stable capacities produce no writes or deferred commands", SteadyState);
        Run("invalidated zone data clears a previously valid target", InvalidatedZone);
        Run("empty geometry preserves native capacity and retires stale targets", EmptyGeometry);
        Run("excluded building meshes preserve native capacity and recover later", ExcludedGeometry);
        Run("zero and nonfinite dimensions preserve native capacity", InvalidDimensions);
        Run("invalid footprint factors retire cached targets and recover later", InvalidFootprint);
        Run("overflowed effective dimensions preserve native capacity", InvalidEffectiveDimensions);
        Run("tiny positive geometry retains the one-worker minimum", TinyValidGeometry);
        Run("flat positive company footprints retain one-floor calculations", FlatValidGeometry);
        Run("runtime disabling stops both calculation and restoration", RuntimeDisable);
        Console.WriteLine($"{passed} passed; {failed} failed workplace regression cases.");
        Environment.ExitCode = failed == 0 ? 0 : 1;
    }

    private static void Run(string name, Action test)
    {
        Mod.m_Setting = new();
        JobChunkExtensions.Pending.Clear();
        try { test(); passed++; Console.WriteLine($"PASS {name}"); }
        catch (Exception ex) { failed++; Console.WriteLine($"FAIL {name}: {ex.Message}"); }
    }
    private static void Check(bool condition, string message)
    { if (!condition) throw new Exception(message); }
    private static void Equal<T>(T expected, T actual, string message)
    { Check(EqualityComparer<T>.Default.Equals(expected, actual), $"{message}: expected {expected}, got {actual}"); }

    private sealed class Fixture
    {
        public readonly WorkplaceUpdateSystem System = new();
        public readonly RestoreWorkplaceCapacitySystem Restore = new();
        public EntityManager Manager => System.EntityManager;
        public readonly Entity Zone, CompanyPrefab, PropertyPrefab, Property, Company;
        public Fixture(bool office = true, bool processed = false, int workers = 25)
        {
            System.CreateForTest();
            Zone = Manager.Create();
            Manager.AddComponentData(Zone, new ZoneData
            {
                m_AreaType = Game.Zones.AreaType.Industrial,
                m_ZoneFlags = office ? ZoneFlags.Office : 0,
                m_MaxHeight = 20
            });
            CompanyPrefab = Manager.Create();
            Manager.AddComponentData(CompanyPrefab, new WorkplaceData { m_MaxWorkers = 25 });
            Manager.AddComponentData(CompanyPrefab, new ServiceCompanyData { m_WorkPerUnit = 17 });
            Manager.AddComponentData(CompanyPrefab, new IndustrialProcessData
            { m_WorkPerUnit = 31, m_Output = new() { m_Resource = Resource.NoResource } });
            PropertyPrefab = CreatePropertyPrefab(40);
            Property = Manager.Create();
            Manager.AddComponentData(Property, new PrefabRef { m_Prefab = PropertyPrefab });
            Company = CreateCompany(Property, processed, workers);
            Restore.EntityManager = Manager;
            Restore.World = System.World;
            Restore.CreateForTest();
        }
        public Entity CreatePropertyPrefab(float width)
        {
            var mesh = Manager.Create();
            Manager.AddComponentData(mesh, new MeshData
            {
                m_State = MeshFlags.Base,
                m_DecalLayer = Game.Rendering.DecalLayers.Buildings,
                m_Bounds = new(0, new(width, 30, 50))
            });
            var prefab = Manager.Create();
            Manager.AddBuffer<SubMesh>(prefab).Add(new() { m_SubMesh = mesh });
            Manager.AddComponentData(prefab, new SpawnableBuildingData { m_ZonePrefab = Zone });
            Manager.AddComponentData(prefab, new BuildingPropertyData());
            return prefab;
        }
        public Entity CreateCompany(Entity property, bool processed = false, int workers = 25)
        {
            var company = Manager.Create();
            Manager.AddComponentData(company, new CompanyData());
            Manager.AddComponentData(company, new PrefabRef { m_Prefab = CompanyPrefab });
            Manager.AddComponentData(company, new PropertyRenter { m_Property = property });
            Manager.AddComponentData(company, new WorkProvider { m_MaxWorkers = workers, m_EfficiencyCooldown = 37 });
            if (processed) Manager.AddComponentData(company, new RealisticWorkplaceData { max_workers = 120 });
            return company;
        }
        public int Workers(Entity company = default) => Manager.GetComponentData<WorkProvider>(company == Entity.Null ? Company : company).m_MaxWorkers;
        public void SetWorkers(int workers, Entity company = default)
        {
            company = company == Entity.Null ? Company : company;
            var provider = Manager.GetComponentData<WorkProvider>(company);
            provider.m_MaxWorkers = workers;
            Manager.SetComponentData(company, provider);
        }
        public void Tick()
        {
            System.UpdateForTest();
            JobChunkExtensions.Drain();
            Restore.UpdateForTest();
            JobChunkExtensions.Drain();
            System.World.Barrier.Playback();
        }
        public void RestoreOnly()
        {
            Restore.UpdateForTest();
            JobChunkExtensions.Drain();
            System.World.Barrier.Playback();
        }
        // Covers an internal periodic rescan too; native frame scheduling is outside this double.
        public void Scan() { for (int i = 0; i < 64; i++) Tick(); }
        public void CheckPrefabUntouched()
        {
            Equal(25, Manager.GetComponentData<WorkplaceData>(CompanyPrefab).m_MaxWorkers, "Shared WorkplaceData");
            Equal(17, Manager.GetComponentData<ServiceCompanyData>(CompanyPrefab).m_WorkPerUnit, "Shared service workload");
            Equal(31, Manager.GetComponentData<IndustrialProcessData>(CompanyPrefab).m_WorkPerUnit, "Shared industrial workload");
        }
    }

    private static void ProcessedQuery()
    {
        var f = new Fixture(processed: true);
        Check(f.System.Queries.Any(query => query.Entities.Contains(f.Company)), "Processed company was excluded from capacity queries");
    }
    private static void ReversionAfterPlayback()
    {
        var f = new Fixture(); f.Scan();
        Equal(120, f.Workers(), "Geometry-based office capacity");
        Check(f.Manager.HasComponent<RealisticWorkplaceData>(f.Company), "Calculated company needs a capacity cache");
        for (int i = 0; i < 4; i++)
        {
            // Model vanilla's externally imposed worker cap, not a copy of RWH's algorithm.
            f.SetWorkers(25); f.RestoreOnly();
            Equal(120, f.Workers(), "Capacity repaired by lightweight restore without recalculation");
        }
        Equal(37, f.Manager.GetComponentData<WorkProvider>(f.Company).m_EfficiencyCooldown, "Unowned provider field");
    }
    private static void SynchronousInitialization()
    {
        var f = new Fixture(); f.System.UpdateForTest();
        Check(f.Manager.HasComponent<RealisticWorkplaceData>(f.Company), "Cache component must exist before scheduled jobs run");
        JobChunkExtensions.Drain();
        Equal(120, f.Manager.GetComponentData<RealisticWorkplaceData>(f.Company).max_workers, "Calculated target available without ECB playback");
        f.SetWorkers(25); f.Restore.UpdateForTest(); JobChunkExtensions.Drain();
        Equal(120, f.Workers(), "Restore works in the same frame before barrier playback");
        Equal(0, f.System.World.Barrier.CommandCount, "Capacity initialization and writes require no deferred commands");
    }
    private static void LoadedMarker()
    {
        var f = new Fixture(processed: true); f.System.LoadForTest(); f.Scan();
        Equal(120, f.Workers(), "Loaded company corrected");
        f.SetWorkers(25); f.Scan(); Equal(120, f.Workers(), "Subsequent correction after loading");
    }
    private static void SharedPrefabStability()
    {
        var f = new Fixture();
        for (int i = 0; i < 5; i++) { f.SetWorkers(25); f.Scan(); f.CheckPrefabUntouched(); }
    }
    private static void SharedPrefabTenants()
    {
        var f = new Fixture();
        var otherProperty = f.Manager.Create();
        f.Manager.AddComponentData(otherProperty, new PrefabRef { m_Prefab = f.CreatePropertyPrefab(20) });
        var otherCompany = f.CreateCompany(otherProperty);
        f.Scan();
        Equal(120, f.Workers(), "Wide office capacity"); Equal(60, f.Workers(otherCompany), "Narrow office capacity");
        f.SetWorkers(25); f.SetWorkers(25, otherCompany); f.Scan();
        Equal(120, f.Workers(), "Wide office restored"); Equal(60, f.Workers(otherCompany), "Narrow office restored");
        f.CheckPrefabUntouched();
    }
    private static void CompanyOverride() => Override(true);
    private static void BuildingOverride() => Override(false);
    private static void Override(bool onCompany)
    {
        var f = new Fixture(processed: true);
        var target = onCompany ? f.CompanyPrefab : f.PropertyPrefab;
        f.Manager.AddComponentData(target, new ABCWorkplaceOverride());
        f.Scan(); Equal(25, f.Workers(), "ABC capacity remains owned by ABC"); f.CheckPrefabUntouched();
        f.SetWorkers(0); f.RestoreOnly(); f.Scan();
        Equal(0, f.Workers(), "Explicit ABC zero staffing must not be revived");
        f.Manager.RemoveComponent<ABCWorkplaceOverride>(target); f.Scan();
        Equal(120, f.Workers(), "Removing override resumes capacity calculation");
    }
    private static void ChangeCompanyOverride()
    {
        var f = new Fixture(processed: true); f.System.LoadForTest(); f.Restore.LoadForTest();
        f.Manager.AddComponentData(f.Company, new ChangeCompany.WorkplacesOverride { Value = 300 });
        f.SetWorkers(300); f.Scan();
        Equal(300, f.Workers(), "Change Company capacity must not be restored to the RWH target");
        // Change Company's reset removes both components so RWH recalculates.
        f.Manager.RemoveComponent<ChangeCompany.WorkplacesOverride>(f.Company);
        f.Manager.RemoveComponent<RealisticWorkplaceData>(f.Company); f.Scan();
        Equal(120, f.Workers(), "Removing override resumes capacity calculation");
    }
    private static void StorageExcluded()
    {
        var f = new Fixture(processed: true); f.Manager.AddComponentData(f.Company, new StorageCompany());
        f.Scan(); Equal(25, f.Workers(), "Warehouse capacity untouched"); f.CheckPrefabUntouched();
    }
    private static void DeletedAndTempExcluded()
    {
        var deleted = new Fixture(processed: true); deleted.Manager.AddComponentData(deleted.Company, new Deleted());
        deleted.Scan(); Equal(25, deleted.Workers(), "Deleted company untouched");
        var temp = new Fixture(processed: true); temp.Manager.AddComponentData(temp.Company, new Temp());
        temp.Scan(); Equal(25, temp.Workers(), "Preview company untouched");
    }
    private static void SettingsChange()
    {
        var f = new Fixture(processed: true); f.Scan(); Equal(120, f.Workers(), "Initial capacity");
        Mod.m_Setting.office_sqm_per_worker = 200; f.Scan(); Equal(60, f.Workers(), "Settings recalculation");
        Mod.m_Setting.results_reduction = 50; f.Scan(); Equal(30, f.Workers(), "Final reduction");
        f.CheckPrefabUntouched();
    }
    private static void FootprintChange()
    {
        var f = new Fixture(processed: true); f.Scan();
        f.Manager.AddComponentData(f.PropertyPrefab, new UsableFootprintFactor { Value = 0.25f });
        f.Scan(); Equal(30, f.Workers(), "Footprint recalculation");
    }
    private static void PropertyChange()
    {
        var f = new Fixture(processed: true); f.Scan();
        var newProperty = f.Manager.Create();
        f.Manager.AddComponentData(newProperty, new PrefabRef { m_Prefab = f.CreatePropertyPrefab(20) });
        f.Manager.SetComponentData(f.Company, new PropertyRenter { m_Property = newProperty });
        f.Scan(); Equal(60, f.Workers(), "Capacity after move");
    }
    private static void IndustryAndExtractors()
    {
        var industry = new Fixture(office: false, processed: true); industry.Scan();
        Equal(40, industry.Workers(), "Two-floor industry capacity");
        industry.SetWorkers(25); industry.Scan(); Equal(40, industry.Workers(), "Industry recovered from overwrite");
        industry.CheckPrefabUntouched();
        var extractor = new Fixture(office: false, processed: true);
        extractor.Manager.AddComponentData(extractor.CompanyPrefab, new ExtractorCompanyData());
        var process = extractor.Manager.GetComponentData<IndustrialProcessData>(extractor.CompanyPrefab);
        process.m_Output = new() { m_Resource = Resource.Wood };
        extractor.Manager.SetComponentData(extractor.CompanyPrefab, process);
        extractor.Scan(); Equal(25, extractor.Workers(), "Extractor untouched");
    }
    private static void UnchangedCapacity()
    {
        var f = new Fixture(workers: 120); f.Scan(); Equal(120, f.Workers(), "Capacity unchanged"); f.CheckPrefabUntouched();
        f.SetWorkers(25); f.Scan(); Equal(120, f.Workers(), "Initially matching capacity can still recover");
    }
    private static void StaleCacheRefresh()
    {
        var f = new Fixture(processed: true, workers: 120);
        f.Manager.SetComponentData(f.Company, new RealisticWorkplaceData { max_workers = 77 });
        f.Scan();
        Equal(120, f.Manager.GetComponentData<RealisticWorkplaceData>(f.Company).max_workers, "Stale cache refreshed even without a provider change");
        f.SetWorkers(25); f.RestoreOnly(); Equal(120, f.Workers(), "Restore uses refreshed target");
    }
    private static void ZeroCacheIgnored()
    {
        var f = new Fixture(processed: true);
        f.Manager.SetComponentData(f.Company, new RealisticWorkplaceData());
        f.RestoreOnly(); Equal(25, f.Workers(), "Uninitialized cache must not impose zero workers");
    }
    private static void MixedCompanyChunks()
    {
        var f = new Fixture(processed: true);
        var other = f.CreateCompany(f.Property);
        f.Scan(); Equal(120, f.Workers(), "Previously processed company"); Equal(120, f.Workers(other), "New company");
        f.SetWorkers(25); f.SetWorkers(25, other); f.RestoreOnly();
        Equal(120, f.Workers(), "Processed company restored"); Equal(120, f.Workers(other), "New company restored");
    }
    private static void UnsupportedProperty()
    {
        var f = new Fixture(processed: true);
        f.Manager.RemoveComponent<SpawnableBuildingData>(f.PropertyPrefab);
        f.RestoreOnly(); Equal(25, f.Workers(), "Unsupported building must not use a cached target");
        f.Scan(); Equal(25, f.Workers(), "Calculator must skip unsupported building");
        Equal(0, f.Manager.GetComponentData<RealisticWorkplaceData>(f.Company).max_workers, "Unsupported building invalidates stale target");
    }
    private static void MinimumCapacity()
    {
        var f = new Fixture(processed: true);
        Mod.m_Setting.results_reduction = 100;
        f.Scan(); Equal(1, f.Workers(), "Complete reduction still has one workplace");
        Equal(1, f.Manager.GetComponentData<RealisticWorkplaceData>(f.Company).max_workers, "Cache retains the same minimum");
    }
    private static void SteadyState()
    {
        var f = new Fixture(); f.Scan();
        int before = f.Manager.Writes.GetValueOrDefault(typeof(WorkProvider));
        int cacheWrites = f.Manager.Writes.GetValueOrDefault(typeof(RealisticWorkplaceData));
        f.Scan();
        Equal(before, f.Manager.Writes.GetValueOrDefault(typeof(WorkProvider)), "No steady-state WorkProvider writes");
        Equal(cacheWrites, f.Manager.Writes.GetValueOrDefault(typeof(RealisticWorkplaceData)), "No steady-state capacity cache writes");
        Equal(0, f.System.World.Barrier.CommandCount, "No deferred commands");
        f.CheckPrefabUntouched();
    }
    private static void CommercialCapacity()
    {
        var f = new Fixture();
        f.Manager.SetComponentData(f.Zone, new ZoneData { m_AreaType = Game.Zones.AreaType.Commercial, m_MaxHeight = 20 });
        f.Manager.SetComponentData(f.PropertyPrefab, new BuildingPropertyData { m_AllowedSold = Resource.Meals });
        f.Manager.AddBuffer<Employee>(f.Company).Add(new Employee { m_Worker = f.Property });
        f.Scan();
        Equal(134, f.Workers(), "Restaurant geometry capacity including commercial size adjustment");
        f.SetWorkers(5); f.RestoreOnly();
        Equal(134, f.Workers(), "Commercial capacity survives native downsizing");
        Equal(1, f.Manager.GetBuffer<Employee>(f.Company).Count, "Existing employee buffer retained");
        Mod.m_Setting.commercial_sqm_per_worker_restaurants = 200;
        f.Scan(); Equal(67, f.Workers(), "Restaurant staffing setting applies to marked company");
        f.CheckPrefabUntouched();
    }
    private static void InvalidatedZone()
    {
        var f = new Fixture(); f.Scan();
        var zone = f.Manager.GetComponentData<ZoneData>(f.Zone);
        f.Manager.RemoveComponent<ZoneData>(f.Zone); f.SetWorkers(25); f.Scan();
        Equal(25, f.Workers(), "Missing zone data must not restore old target");
        Equal(0, f.Manager.GetComponentData<RealisticWorkplaceData>(f.Company).max_workers, "Missing zone data invalidates target");
        f.Manager.AddComponentData(f.Zone, zone); f.Scan();
        Equal(120, f.Workers(), "Late zone data resumes calculation");
    }
    private static void GeometryLifecycle(Action<Fixture> invalidate, Action<Fixture> repair)
    {
        var f = new Fixture(); f.Scan();
        Equal(120, f.Workers(), "Initial valid geometry target");
        invalidate(f);
        f.SetWorkers(25);
        int providerWrites = f.Manager.Writes.GetValueOrDefault(typeof(WorkProvider));
        f.Scan();
        Equal(25, f.Workers(), "Unusable geometry must leave native capacity untouched");
        Equal(providerWrites, f.Manager.Writes.GetValueOrDefault(typeof(WorkProvider)), "Invalid geometry must not write WorkProvider");
        Equal(0, f.Manager.GetComponentData<RealisticWorkplaceData>(f.Company).max_workers, "Unusable geometry must retire its cached target");
        f.RestoreOnly(); Equal(25, f.Workers(), "Restoration must not enforce an invalid geometry target");
        Equal(37, f.Manager.GetComponentData<WorkProvider>(f.Company).m_EfficiencyCooldown, "Other provider fields are preserved");
        repair(f); f.Scan();
        Equal(120, f.Workers(), "Later valid geometry resumes calculation");
        Equal(120, f.Manager.GetComponentData<RealisticWorkplaceData>(f.Company).max_workers, "Later valid geometry restores target cache");
        f.CheckPrefabUntouched();
    }
    private static Entity BuildingMesh(Fixture f) => f.Manager.GetBuffer<SubMesh>(f.PropertyPrefab)[0].m_SubMesh;
    private static void SetGeometry(Fixture f, float width = 40, float height = 30, float length = 50)
    {
        var mesh = BuildingMesh(f);
        var data = f.Manager.GetComponentData<MeshData>(mesh);
        data.m_Bounds = new(0, new(width, height, length));
        f.Manager.SetComponentData(mesh, data);
    }
    private static void EmptyGeometry()
    {
        var fresh = new Fixture(); fresh.Manager.GetBuffer<SubMesh>(fresh.PropertyPrefab).Clear(); fresh.Scan();
        Equal(25, fresh.Workers(), "New company without usable meshes keeps its native capacity");
        Equal(0, fresh.Manager.GetComponentData<RealisticWorkplaceData>(fresh.Company).max_workers, "No target is initialized from empty geometry");
        Entity mesh = default;
        GeometryLifecycle(f => { mesh = BuildingMesh(f); f.Manager.GetBuffer<SubMesh>(f.PropertyPrefab).Clear(); },
            f => f.Manager.GetBuffer<SubMesh>(f.PropertyPrefab).Add(new() { m_SubMesh = mesh }));
    }
    private static void ExcludedGeometry()
    {
        foreach (bool missingBase in new[] { true, false })
        {
            MeshData original = default;
            GeometryLifecycle(f =>
            {
                var mesh = BuildingMesh(f); original = f.Manager.GetComponentData<MeshData>(mesh);
                var data = original;
                if (missingBase) data.m_State = 0; else data.m_DecalLayer = 0;
                f.Manager.SetComponentData(mesh, data);
            }, f => f.Manager.SetComponentData(BuildingMesh(f), original));
        }
    }
    private static void InvalidDimensions()
    {
        foreach (var dimensions in new (float width, float height, float length)[]
        {
            (0,30,50), (40,30,0),
            (float.NaN,30,50), (40,float.NaN,50), (40,30,float.NaN),
            (float.PositiveInfinity,30,50), (40,float.PositiveInfinity,50), (40,30,float.PositiveInfinity),
            (float.NegativeInfinity,30,50), (40,30,float.NegativeInfinity)
        })
            GeometryLifecycle(f => SetGeometry(f, dimensions.width, dimensions.height, dimensions.length), f => SetGeometry(f));
    }
    private static void InvalidFootprint()
    {
        foreach (float factor in new[] { 0f, -1f, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
            GeometryLifecycle(f => f.Manager.AddComponentData(f.PropertyPrefab, new UsableFootprintFactor { Value = factor }),
                f => f.Manager.RemoveComponent<UsableFootprintFactor>(f.PropertyPrefab));
    }
    private static void InvalidEffectiveDimensions()
    {
        GeometryLifecycle(f =>
        {
            SetGeometry(f, float.MaxValue);
            f.Manager.AddComponentData(f.PropertyPrefab, new UsableFootprintFactor { Value = 4f });
        }, f => { SetGeometry(f); f.Manager.RemoveComponent<UsableFootprintFactor>(f.PropertyPrefab); });
        GeometryLifecycle(f =>
        {
            SetGeometry(f, float.Epsilon);
            f.Manager.AddComponentData(f.PropertyPrefab, new UsableFootprintFactor { Value = float.Epsilon });
        }, f => { SetGeometry(f); f.Manager.RemoveComponent<UsableFootprintFactor>(f.PropertyPrefab); });
    }
    private static void TinyValidGeometry()
    {
        var f = new Fixture(); SetGeometry(f, 1f, 0.1f, 1f); f.Scan();
        Equal(1, f.Workers(), "Tiny positive geometry still has one workplace");
        Equal(1, f.Manager.GetComponentData<RealisticWorkplaceData>(f.Company).max_workers, "Tiny valid geometry retains a restorable target");
        f.SetWorkers(25); f.RestoreOnly(); Equal(1, f.Workers(), "One-worker target from usable geometry remains owned");
        var smallFootprint = new Fixture();
        smallFootprint.Manager.AddComponentData(smallFootprint.PropertyPrefab, new UsableFootprintFactor { Value = 0.0001f });
        smallFootprint.Scan();
        Equal(1, smallFootprint.Workers(), "Small positive usable footprint retains minimum capacity");
        Equal(1, smallFootprint.Manager.GetComponentData<RealisticWorkplaceData>(smallFootprint.Company).max_workers, "Small positive footprint remains owned");
    }
    private static void FlatValidGeometry()
    {
        foreach (bool commercial in new[] { false, true })
        {
            var f = new Fixture(office: false);
            if (commercial)
                f.Manager.SetComponentData(f.Zone, new ZoneData { m_AreaType = Game.Zones.AreaType.Commercial, m_MaxHeight = 20 });
            SetGeometry(f, 40, 0, 50); f.Scan();
            int expected = commercial ? 22 : 20;
            Equal(expected, f.Workers(), "Flat company footprint keeps the existing one-floor formula");
            Equal(expected, f.Manager.GetComponentData<RealisticWorkplaceData>(f.Company).max_workers, "Flat geometry retains an owned target");
            f.SetWorkers(25); f.RestoreOnly();
            Equal(expected, f.Workers(), "Flat geometry target remains restorable");
            SetGeometry(f); f.Scan();
            Equal(commercial ? 134 : 40, f.Workers(), "Positive-height geometry still updates a previously flat company");
            f.CheckPrefabUntouched();
        }
    }
    private static void RuntimeDisable()
    {
        var f = new Fixture(); f.Scan();
        Mod.m_Setting.disable_workplace_calculations = true;
        f.SetWorkers(25); f.Scan(); Equal(25, f.Workers(), "Disabled system must leave vanilla capacity alone");
        Mod.m_Setting.disable_workplace_calculations = false;
        f.Scan(); Equal(120, f.Workers(), "Re-enabling restores capacity"); f.CheckPrefabUntouched();
    }
}
