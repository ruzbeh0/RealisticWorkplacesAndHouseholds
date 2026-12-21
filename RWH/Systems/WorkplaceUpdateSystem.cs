using Game;
using Game.Buildings;
using Game.Common;
using Game.Companies;
using Game.Prefabs;
using Game.Tools;
using RealisticWorkplacesAndHouseholds.Components;
using RealisticWorkplacesAndHouseholds.Compatibility;
using RealisticWorkplacesAndHouseholds.Jobs;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;
using UnityEngine.Scripting;

namespace RealisticWorkplacesAndHouseholds.Systems
{
    public partial class WorkplaceUpdateSystem : GameSystemBase
    {
        private EntityQuery m_UpdateWorkplaceJobQuery;
        private EntityQuery m_InitializeWorkplaceQuery;
        private bool m_TriggerInitialWorkplaceUpdate;

        [Preserve]
        protected override void OnCreate()
        {
            base.OnCreate();
            m_UpdateWorkplaceJobQuery = GetEntityQuery(new UpdateWorkplaceJobQuery().Query);
            m_InitializeWorkplaceQuery = GetEntityQuery(new EntityQueryDesc
            {
                All = new[]
                {
                    ComponentType.ReadOnly<PrefabRef>(),
                    ComponentType.ReadOnly<CompanyData>(),
                    ComponentType.ReadOnly<PropertyRenter>(),
                    ComponentType.ReadOnly<WorkProvider>(),
                },
                None = new[]
                {
                    ComponentType.Exclude<RealisticWorkplaceData>(),
                    ComponentType.Exclude<Game.Companies.StorageCompany>(),
                    ComponentType.Exclude<Game.Companies.ExtractorCompany>(),
                    ComponentType.Exclude<Deleted>(),
                    ComponentType.Exclude<Temp>(),
                }
            });
            RequireAnyForUpdate(m_InitializeWorkplaceQuery, m_UpdateWorkplaceJobQuery);
        }

        protected override void OnGameLoadingComplete(Colossal.Serialization.Entities.Purpose purpose, GameMode mode)
        {
            base.OnGameLoadingComplete(purpose, mode);
            m_TriggerInitialWorkplaceUpdate = true;
        }

        // Registered immediately before vanilla WorkProviderSystem. Matching its interval
        // inherits its offset, so calculation finishes before it can dismiss excess workers.
        public override int GetUpdateInterval(SystemUpdatePhase phase) => 32;

        [Preserve]
        protected override void OnUpdate()
        {
            if (Mod.m_Setting.disable_workplace_calculations)
                return;

            bool hasChangeCompanyOverride = ChangeCompanyCompatibility.TryGetOverrideComponent(out var overrideComponent);

            // Initialize synchronously, like WarehouseUpdateSystem. Several simulation
            // iterations can run before ECB playback; restoration needs the cache now.
            if (!m_InitializeWorkplaceQuery.IsEmptyIgnoreFilter)
            {
                Dependency.Complete();
                using var companies = m_InitializeWorkplaceQuery.ToEntityArray(Allocator.Temp);
                foreach (var company in companies)
                {
                    if (!hasChangeCompanyOverride || !EntityManager.HasComponent(company, overrideComponent))
                        EntityManager.AddComponentData(company, new RealisticWorkplaceData());
                }
            }

            if (m_UpdateWorkplaceJobQuery.IsEmptyIgnoreFilter)
                return;

            // Scan marked companies too. Provider-only change filtering misses settings,
            // geometry, property moves, and removal of an ABC override.
            var job = new UpdateWorkplaceJob
            {
                HasChangeCompanyOverride = hasChangeCompanyOverride,
                ChangeCompanyOverrideHandle = GetDynamicComponentTypeHandle(overrideComponent),
#if RWH_ABC_DIAGNOSTICS
                Diagnostic = World.GetOrCreateSystemManaged<ABCDiagnosticSystem>().GetWriter(),
#endif
                EntityTypeHandle = SystemAPI.GetEntityTypeHandle(),
                PrefabRefHandle = SystemAPI.GetComponentTypeHandle<PrefabRef>(true),
                PropertyRenterHandle = SystemAPI.GetComponentTypeHandle<PropertyRenter>(true),
                CompanyDataHandle = SystemAPI.GetComponentTypeHandle<CompanyData>(true),
                IndustrialProcessDataLookup = SystemAPI.GetComponentLookup<IndustrialProcessData>(true),
                SpawnableBuildingDataLookup = SystemAPI.GetComponentLookup<SpawnableBuildingData>(true),
                ZoneDataLookup = SystemAPI.GetComponentLookup<ZoneData>(true),
                WorkProviderHandle = SystemAPI.GetComponentTypeHandle<WorkProvider>(false),
                RealisticWorkplaceDataHandle = SystemAPI.GetComponentTypeHandle<RealisticWorkplaceData>(false),
                PrefabRefLookup = SystemAPI.GetComponentLookup<PrefabRef>(true),
                PrefabSubMeshesLookup = SystemAPI.GetBufferLookup<SubMesh>(true),
                meshDataLookup = SystemAPI.GetComponentLookup<MeshData>(true),
                BuildingPropertyDataLookup = SystemAPI.GetComponentLookup<BuildingPropertyData>(true),
                ExtractorCompanyDataLookup = SystemAPI.GetComponentLookup<ExtractorCompanyData>(true),
                StorageCompanyLookup = SystemAPI.GetComponentLookup<Game.Companies.StorageCompany>(true),
                UffLookup = SystemAPI.GetComponentLookup<UsableFootprintFactor>(true),
                ABCWorkplaceOverrideLookup = SystemAPI.GetComponentLookup<ABCWorkplaceOverride>(true),
                reset = m_TriggerInitialWorkplaceUpdate,
                commercial_sqm_per_employee = Mod.m_Setting.commercial_sqm_per_worker,
                office_sqm_per_employee = Mod.m_Setting.office_sqm_per_worker,
                commercial_avg_floor_height = Mod.m_Setting.commercial_avg_floor_height,
                industry_avg_floor_height = Mod.m_Setting.industry_avg_floor_height,
                industry_sqm_per_employee = Mod.m_Setting.industry_sqm_per_worker,
                office_sqm_per_elevator = Mod.m_Setting.office_elevators_per_sqm,
                commercial_self_service_gas = Mod.m_Setting.commercial_self_service_gas,
                non_usable_space_pct = Mod.m_Setting.office_non_usable_space / 100f,
                commercial_sqm_per_worker_restaurants = Mod.m_Setting.commercial_sqm_per_worker_restaurants,
                commercial_sqm_per_worker_supermarket = Mod.m_Setting.commercial_sqm_per_worker_supermarket,
                commercial_sqm_per_worker_hotels = Mod.m_Setting.commercial_sqm_per_worker_hotel,
                global_reduction = Mod.m_Setting.results_reduction / 100f,
                industry_base_threshold = Mod.m_Setting.industry_area_base,
                office_height_threshold = Mod.m_Setting.office_height_base,
                commercial_sqm_per_worker_rec_entertainment = Mod.m_Setting.commercial_sqm_per_worker_rec_entertainment,
            };
            Dependency = job.ScheduleParallel(m_UpdateWorkplaceJobQuery, Dependency);
            m_TriggerInitialWorkplaceUpdate = false;
#if RWH_ABC_DIAGNOSTICS
            World.GetOrCreateSystemManaged<ABCDiagnosticSystem>().AddProducer(Dependency);
#endif
        }
    }
}
