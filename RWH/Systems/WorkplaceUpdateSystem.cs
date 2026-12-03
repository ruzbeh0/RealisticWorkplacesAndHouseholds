using Game;
using Game.Buildings;
using Game.Common;
using Game.Companies;
using Game.Prefabs;
using Game.Tools;
using RealisticWorkplacesAndHouseholds.Components;
using RealisticWorkplacesAndHouseholds.Jobs;
using Unity.Burst;
using Unity.Entities;
using Unity.Jobs;
using UnityEngine.Scripting;

namespace RealisticWorkplacesAndHouseholds.Systems
{
    [BurstCompile]
    public partial class WorkplaceUpdateSystem : GameSystemBase
    {
        private EntityQuery m_UpdateWorkplaceJobQuery;
        private EntityQuery m_ResetWorkplaceJobQuery;
        private EndFrameBarrier m_EndFrameBarrier;

        private bool m_TriggerInitialWorkplaceUpdate = false;

        [Preserve]
        protected override void OnCreate()
        {
            base.OnCreate();
            m_EndFrameBarrier = World.GetOrCreateSystemManaged<EndFrameBarrier>();

            // Query: excludes already updated entities
            UpdateWorkplaceJobQuery standardQuery = new();
            m_UpdateWorkplaceJobQuery = GetEntityQuery(standardQuery.Query);

            // Query: allows all entities (including already updated ones) for reset
            EntityQueryDesc resetQuery = new()
            {
                All = new[]
                {
                    ComponentType.ReadOnly<PrefabRef>(),
                    ComponentType.ReadOnly<CompanyData>(),
                    ComponentType.ReadOnly<PropertyRenter>(),
                    ComponentType.ReadWrite<WorkProvider>(),
                },
                None = new[]
                {
                    ComponentType.Exclude<Deleted>(),
                    ComponentType.Exclude<Temp>()
                }
            };
            m_ResetWorkplaceJobQuery = GetEntityQuery(resetQuery);

            // A loaded city may already have our marker on every company.
            // The reset pass still needs to run after settings/prefabs reload.
            this.RequireForUpdate(m_ResetWorkplaceJobQuery);
        }

        protected override void OnGameLoadingComplete(Colossal.Serialization.Entities.Purpose purpose, GameMode mode)
        {
            base.OnGameLoadingComplete(purpose, mode);
            m_TriggerInitialWorkplaceUpdate = true;
        }

        // Matches the vanilla spawn cadence; the change filter still catches everything
        // that changed since the previous run, so running every tick only added job stalls.
        public override int GetUpdateInterval(SystemUpdatePhase phase) => 16;

        [Preserve]
        protected override void OnUpdate()
        {
            //Mod.log.Info($"OnUpdate, Reset:{m_TriggerInitialWorkplaceUpdate}");
            if (m_TriggerInitialWorkplaceUpdate)
            {
                UpdateWorkplace(true); // Reset mode
                m_TriggerInitialWorkplaceUpdate = false;
            }
            else
            {
                UpdateWorkplace(false); // Standard update
            }
        }

        private void UpdateWorkplace(bool reset)
        {
            var activeQuery = reset ? m_ResetWorkplaceJobQuery : m_UpdateWorkplaceJobQuery;
            if (activeQuery.IsEmptyIgnoreFilter)
                return;

            if (reset)
            {
                activeQuery.ResetFilter(); // include all entities
            }
            else
            {
                activeQuery.SetChangedVersionFilter(typeof(WorkProvider));
            }

            UpdateWorkplaceJob updateZonableWorkplace = new UpdateWorkplaceJob
            {
#if RWH_ABC_DIAGNOSTICS
                Diagnostic = World.GetOrCreateSystemManaged<ABCDiagnosticSystem>().GetWriter(),
#endif
                ecb = m_EndFrameBarrier.CreateCommandBuffer().AsParallelWriter(),
                EntityTypeHandle = SystemAPI.GetEntityTypeHandle(),
                PrefabRefHandle = SystemAPI.GetComponentTypeHandle<PrefabRef>(true),
                PropertyRenterHandle = SystemAPI.GetComponentTypeHandle<PropertyRenter>(true),
                CompanyDataHandle = SystemAPI.GetComponentTypeHandle<CompanyData>(true),
                ServiceCompanyDataLookup = SystemAPI.GetComponentLookup<ServiceCompanyData>(true),
                IndustrialProcessDataLookup = SystemAPI.GetComponentLookup<IndustrialProcessData>(true),
                WorkplaceDataLookup = SystemAPI.GetComponentLookup<WorkplaceData>(true),
                SpawnableBuildingDataLookup = SystemAPI.GetComponentLookup<SpawnableBuildingData>(true),
                ZoneDataLookup = SystemAPI.GetComponentLookup<ZoneData>(true),
                WorkProviderHandle = SystemAPI.GetComponentTypeHandle<WorkProvider>(false),
                PrefabRefLookup = SystemAPI.GetComponentLookup<PrefabRef>(true),
                PrefabSubMeshesLookup = SystemAPI.GetBufferLookup<SubMesh>(true),
                meshDataLookup = SystemAPI.GetComponentLookup<MeshData>(true),
                BuildingPropertyDataLookup = SystemAPI.GetComponentLookup<BuildingPropertyData>(true),
                ExtractorCompanyDataLookup = SystemAPI.GetComponentLookup<ExtractorCompanyData>(true),
                RealisticWorkplaceDataLookup = SystemAPI.GetComponentLookup<RealisticWorkplaceData>(true),
                StorageCompanyLookup = SystemAPI.GetComponentLookup<Game.Companies.StorageCompany>(true),
                UffLookup = SystemAPI.GetComponentLookup<RealisticWorkplacesAndHouseholds.Components.UsableFootprintFactor>(true),
                ABCWorkplaceOverrideLookup = SystemAPI.GetComponentLookup<RealisticWorkplacesAndHouseholds.Components.ABCWorkplaceOverride>(true),
                reset = reset,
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

            this.Dependency = updateZonableWorkplace.ScheduleParallel(activeQuery, this.Dependency);
            m_EndFrameBarrier.AddJobHandleForProducer(this.Dependency);
#if RWH_ABC_DIAGNOSTICS
            World.GetOrCreateSystemManaged<ABCDiagnosticSystem>().AddProducer(this.Dependency);
#endif
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
        }
    }
}
