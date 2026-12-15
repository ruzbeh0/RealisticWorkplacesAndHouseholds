using Game;
using Game.Buildings;
using Game.Common;
using Game.Companies;
using Game.Prefabs;
using RealisticWorkplacesAndHouseholds.Components;
using RealisticWorkplacesAndHouseholds.Jobs;
using Unity.Entities;
using Unity.Jobs;
using UnityEngine.Scripting;

namespace RealisticWorkplacesAndHouseholds.Systems
{
    public partial class CityServicesWorkproviderUpdateSystem : GameSystemBase
    {
        private EntityQuery m_WorkplaceQuery;
        private EntityQuery m_EfficiencyParameterQuery;
        private EndFrameBarrier m_EndFrameBarrier;

        [Preserve]
        protected override void OnCreate()
        {
            base.OnCreate();
            m_EndFrameBarrier = World.GetOrCreateSystemManaged<EndFrameBarrier>();
            m_WorkplaceQuery = GetEntityQuery(new UpdateCityServicesWorkplaceJobQuery().Query);
            m_EfficiencyParameterQuery = GetEntityQuery(ComponentType.ReadOnly<BuildingEfficiencyParameterData>());
            RequireForUpdate(m_WorkplaceQuery);
        }

        protected override void OnGameLoadingComplete(Colossal.Serialization.Entities.Purpose purpose, GameMode mode)
        {
            base.OnGameLoadingComplete(purpose, mode);
            if (mode != GameMode.Game || Mod.m_Setting.disable_cityservices_calculations)
                return;

            var job = new UpdateCityServicesWorkproviderJob
            {
                EntityTypeHandle = SystemAPI.GetEntityTypeHandle(),
                WorkProviderHandle = SystemAPI.GetComponentTypeHandle<WorkProvider>(false),
                PrefabRefHandle = SystemAPI.GetComponentTypeHandle<PrefabRef>(true),
                PrefabRefLookup = SystemAPI.GetComponentLookup<PrefabRef>(true),
                WorkplaceDataLookup = SystemAPI.GetComponentLookup<WorkplaceData>(true),
                SchoolDataLookup = SystemAPI.GetComponentLookup<SchoolData>(true),
                DeletedLookup = SystemAPI.GetComponentLookup<Deleted>(true),
                ABCWorkplaceOverrideLookup = SystemAPI.GetComponentLookup<ABCWorkplaceOverride>(true),
                InstalledUpgradeLookup = SystemAPI.GetBufferLookup<InstalledUpgrade>(true),
                StudentLookup = SystemAPI.GetBufferLookup<Game.Buildings.Student>(true),
                InitialEfficiencyCooldown = m_EfficiencyParameterQuery.IsEmptyIgnoreFilter ? (short)0 :
                    (short)-m_EfficiencyParameterQuery.GetSingleton<BuildingEfficiencyParameterData>().m_ServiceBuildingEfficiencyGracePeriod,
                ecb = m_EndFrameBarrier.CreateCommandBuffer().AsParallelWriter()
            };
            Dependency = job.ScheduleParallel(m_WorkplaceQuery, Dependency);
            m_EndFrameBarrier.AddJobHandleForProducer(Dependency);
            // Loading hooks run outside normal SystemBase dependency publication.
            Dependency.Complete();
        }

        [Preserve]
        protected override void OnUpdate()
        {
        }
    }
}
