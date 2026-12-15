using System;
using Colossal.Mathematics;
using Colossal.TestFramework;
using Game.Buildings;
using Game.Companies;
using Game.Economy;
using Game.Prefabs;
using Game.Rendering;
using RealisticWorkplacesAndHouseholds.Components;
using RealisticWorkplacesAndHouseholds.Systems;
using Unity.Entities;
using Unity.Mathematics;

namespace RealisticWorkplacesAndHouseholds.Tests
{
    // Optional source: include only in an isolated DEBUG test build, never the shipped mod.
    [TestDescriptor(NativeWorkplaceScenario.ScenarioName, (Category)1048576)]
    public sealed class NativeWorkplaceScenario : TestScenario
    {
        public const string ScenarioName = "RWH native workplace capacity regression";

        // Dynamic mod assemblies load after the framework's initial scenario discovery.
        // Call this from the end of OnLoad in the temporary test build only.
        public static void Register()
        {
            if (TestScenarioSystem.instance == null)
                throw new InvalidOperationException("The native test framework has not initialized.");
            TestScenarioSystem.instance.scenarios[ScenarioName] = new TestScenarioSystem.Scenario
            {
                category = (Category)1048576,
                testPhase = TestPhase.Default,
                test = typeof(NativeWorkplaceScenario),
                disabled = false
            };
        }

        [Test]
        public void NativeInitializationAndRepeatedClampRestore()
        {
            using var f = new Fixture();
            f.Calculate();
            Check(f.Manager.HasComponent<RealisticWorkplaceData>(f.Company), "Native cache component missing after calculator update");
            Equal(120, f.Target(), "Native geometry target");
            Equal(120, f.Workers(), "Native calculated capacity");
            // No command buffer/barrier playback occurs anywhere in this fixture.
            // Repeated restoration executes the real scheduled IJobChunk against native ECS.
            for (int i = 0; i < 5; i++)
            {
                f.ClampUsingNativeFittingLimit();
                f.Restore();
                Equal(120, f.Workers(), "Native restore after external clamp");
            }
            var provider = f.Manager.GetComponentData<WorkProvider>(f.Company);
            Equal(37, provider.m_EfficiencyCooldown, "Efficiency cooldown retained");
            Equal(11, provider.m_UneducatedCooldown, "Uneducated cooldown retained");
            Equal(19, provider.m_EducatedCooldown, "Educated cooldown retained");
        }

        [Test]
        public void NativeSharedCompanyPrefabRemainsUnchanged()
        {
            using var f = new Fixture();
            var other = f.CreateCompany(20);
            for (int i = 0; i < 4; i++)
            {
                f.Calculate();
                Equal(120, f.Workers(), "Wide building capacity");
                Equal(60, f.Workers(other), "Narrow building capacity");
                f.SetWorkers(25); f.SetWorkers(25, other); f.Restore();
                Equal(120, f.Workers(), "Wide building restored");
                Equal(60, f.Workers(other), "Narrow building restored");
                Equal(25, f.Manager.GetComponentData<WorkplaceData>(f.CompanyPrefab).m_MaxWorkers, "Shared workplace prefab untouched");
                Equal(17, f.Manager.GetComponentData<ServiceCompanyData>(f.CompanyPrefab).m_WorkPerUnit, "Shared service workload untouched");
                Equal(31, f.Manager.GetComponentData<IndustrialProcessData>(f.CompanyPrefab).m_WorkPerUnit, "Shared industry workload untouched");
            }
        }

        [Test]
        public void NativeABCOverridesOnBothPrefabsAreRespected()
        {
            using var f = new Fixture();
            f.Calculate();
            f.Manager.AddComponentData(f.CompanyPrefab, new ABCWorkplaceOverride());
            f.SetWorkers(77); f.Restore(); Equal(77, f.Workers(), "Company-prefab ABC ownership during restore");
            f.Calculate(); Equal(77, f.Workers(), "Company-prefab ABC ownership during calculation");
            f.Manager.RemoveComponent<ABCWorkplaceOverride>(f.CompanyPrefab);
            f.Calculate(); Equal(120, f.Workers(), "Company override removal resumes calculation");

            f.Manager.AddComponentData(f.PropertyPrefab, new ABCWorkplaceOverride());
            f.SetWorkers(88); f.Restore(); Equal(88, f.Workers(), "Building-prefab ABC ownership during restore");
            f.Calculate(); Equal(88, f.Workers(), "Building-prefab ABC ownership during calculation");
            f.Manager.RemoveComponent<ABCWorkplaceOverride>(f.PropertyPrefab);
            f.Calculate(); Equal(120, f.Workers(), "Building override removal resumes calculation");
        }

        [Test]
        public void NativeStorageCompaniesRemainExcluded()
        {
            using var f = new Fixture();
            f.Manager.AddComponentData(f.Company, new Game.Companies.StorageCompany());
            // A preexisting cache verifies that the restore query excludes storage too.
            f.Manager.AddComponentData(f.Company, new RealisticWorkplaceData { max_workers = 999 });
            f.Calculate(); f.Restore();
            Equal(25, f.Workers(), "Storage capacity remains under warehouse ownership");
            Equal(999, f.Target(), "Storage cache untouched");
            Equal(25, f.Manager.GetComponentData<WorkplaceData>(f.CompanyPrefab).m_MaxWorkers, "Storage shared prefab untouched");
        }

        private static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        private static void Equal(int expected, int actual, string message)
        {
            Check(expected == actual, message + ": expected " + expected + ", got " + actual);
        }

        private sealed class Fixture : IDisposable
        {
            private readonly World m_World;
            private readonly WorkplaceUpdateSystem m_Calculator;
            private readonly RestoreWorkplaceCapacitySystem m_Restore;
            private readonly SettingsSnapshot m_Settings;
            public EntityManager Manager => m_World.EntityManager;
            public readonly Entity Zone;
            public readonly Entity CompanyPrefab;
            public readonly Entity PropertyPrefab;
            public readonly Entity Company;

            public Fixture()
            {
                if (Mod.m_Setting == null) throw new InvalidOperationException("RWH settings are unavailable");
                m_Settings = new SettingsSnapshot(Mod.m_Setting);
                try
                {
                    Mod.m_Setting.disable_workplace_calculations = false;
                    Mod.m_Setting.office_sqm_per_worker = 100;
                    Mod.m_Setting.commercial_avg_floor_height = 5;
                    Mod.m_Setting.office_non_usable_space = 0;
                    Mod.m_Setting.office_height_base = 10;
                    Mod.m_Setting.office_elevators_per_sqm = 0;
                    Mod.m_Setting.results_reduction = 0;

                    // Never replace the game's DefaultGameObjectInjectionWorld or alter city entities.
                    m_World = new World("RWH native workplace regression fixture");
                    m_Calculator = m_World.GetOrCreateSystemManaged<WorkplaceUpdateSystem>();
                    m_Restore = m_World.GetOrCreateSystemManaged<RestoreWorkplaceCapacitySystem>();
                    Zone = Manager.CreateEntity();
                    Manager.AddComponentData(Zone, new ZoneData
                    {
                        m_AreaType = Game.Zones.AreaType.Industrial,
                        m_ZoneFlags = ZoneFlags.Office,
                        m_MaxHeight = 20
                    });
                    CompanyPrefab = Manager.CreateEntity();
                    Manager.AddComponentData(CompanyPrefab, new WorkplaceData { m_MaxWorkers = 25 });
                    Manager.AddComponentData(CompanyPrefab, new ServiceCompanyData { m_WorkPerUnit = 17 });
                    Manager.AddComponentData(CompanyPrefab, new IndustrialProcessData
                    {
                        m_WorkPerUnit = 31,
                        m_MaxWorkersPerCell = 0.25f,
                        m_Output = new ResourceStack { m_Resource = Resource.NoResource }
                    });
                    PropertyPrefab = CreatePropertyPrefab(40);
                    Company = CreateCompanyForPrefab(PropertyPrefab);
                }
                catch
                {
                    try
                    {
                        if (m_World != null && m_World.IsCreated)
                        {
                            m_World.EntityManager.CompleteAllTrackedJobs();
                            m_World.Dispose();
                        }
                    }
                    finally { m_Settings.Restore(Mod.m_Setting); }
                    throw;
                }
            }

            private Entity CreatePropertyPrefab(float width)
            {
                var mesh = Manager.CreateEntity();
                Manager.AddComponentData(mesh, new MeshData
                {
                    m_State = MeshFlags.Base,
                    m_DecalLayer = DecalLayers.Buildings,
                    m_Bounds = new Bounds3(new float3(0), new float3(width, 30, 50))
                });
                var prefab = Manager.CreateEntity();
                Manager.AddBuffer<SubMesh>(prefab).Add(new SubMesh { m_SubMesh = mesh });
                Manager.AddComponentData(prefab, new SpawnableBuildingData { m_ZonePrefab = Zone, m_Level = 1 });
                Manager.AddComponentData(prefab, new BuildingData { m_LotSize = new int2(5, 6) });
                Manager.AddComponentData(prefab, new BuildingPropertyData { m_SpaceMultiplier = 1 });
                return prefab;
            }

            public Entity CreateCompany(float width) => CreateCompanyForPrefab(CreatePropertyPrefab(width));

            private Entity CreateCompanyForPrefab(Entity prefab)
            {
                var property = Manager.CreateEntity();
                Manager.AddComponentData(property, new PrefabRef { m_Prefab = prefab });
                var company = Manager.CreateEntity();
                Manager.AddComponentData(company, new CompanyData());
                Manager.AddComponentData(company, new PrefabRef { m_Prefab = CompanyPrefab });
                Manager.AddComponentData(company, new PropertyRenter { m_Property = property });
                Manager.AddComponentData(company, new WorkProvider
                {
                    m_MaxWorkers = 25, m_EfficiencyCooldown = 37,
                    m_UneducatedCooldown = 11, m_EducatedCooldown = 19
                });
                return company;
            }

            public void Calculate()
            {
                m_Calculator.Update();
                Manager.CompleteAllTrackedJobs();
            }

            public void Restore()
            {
                m_Restore.Update();
                Manager.CompleteAllTrackedJobs();
            }

            public int Workers(Entity company = default) => Manager.GetComponentData<WorkProvider>(company == Entity.Null ? Company : company).m_MaxWorkers;
            public int Target() => Manager.GetComponentData<RealisticWorkplaceData>(Company).max_workers;

            public void ClampUsingNativeFittingLimit()
            {
                var building = Manager.GetComponentData<BuildingData>(PropertyPrefab);
                var properties = Manager.GetComponentData<BuildingPropertyData>(PropertyPrefab);
                var process = Manager.GetComponentData<IndustrialProcessData>(CompanyPrefab);
                int fitting = Game.Simulation.CompanyUtils.GetIndustrialAndOfficeFittingWorkers(building, properties, 1, process);
                Check(fitting > 0 && fitting < Target(), "Native fitting limit must reproduce a lower capacity");
                var provider = Manager.GetComponentData<WorkProvider>(Company);
                provider.m_MaxWorkers = math.clamp(provider.m_MaxWorkers, 5, fitting);
                Manager.SetComponentData(Company, provider);
                Equal(fitting, Workers(), "External clamp used actual native fitting formula");
            }

            public void SetWorkers(int value, Entity company = default)
            {
                company = company == Entity.Null ? Company : company;
                var provider = Manager.GetComponentData<WorkProvider>(company);
                provider.m_MaxWorkers = value;
                Manager.SetComponentData(company, provider);
            }

            public void Dispose()
            {
                try { Manager.CompleteAllTrackedJobs(); m_World.Dispose(); }
                finally { m_Settings.Restore(Mod.m_Setting); }
            }
        }

        private readonly struct SettingsSnapshot
        {
            private readonly bool m_Disabled;
            private readonly int m_OfficeArea, m_NonUsable, m_HeightBase, m_ElevatorArea, m_Reduction;
            private readonly float m_FloorHeight;
            public SettingsSnapshot(Setting settings)
            {
                m_Disabled = settings.disable_workplace_calculations;
                m_OfficeArea = settings.office_sqm_per_worker;
                m_NonUsable = settings.office_non_usable_space;
                m_HeightBase = settings.office_height_base;
                m_ElevatorArea = settings.office_elevators_per_sqm;
                m_Reduction = settings.results_reduction;
                m_FloorHeight = settings.commercial_avg_floor_height;
            }
            public void Restore(Setting settings)
            {
                settings.disable_workplace_calculations = m_Disabled;
                settings.office_sqm_per_worker = m_OfficeArea;
                settings.office_non_usable_space = m_NonUsable;
                settings.office_height_base = m_HeightBase;
                settings.office_elevators_per_sqm = m_ElevatorArea;
                settings.results_reduction = m_Reduction;
                settings.commercial_avg_floor_height = m_FloorHeight;
            }
        }
    }
}
