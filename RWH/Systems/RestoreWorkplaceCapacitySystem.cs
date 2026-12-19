using Game;
using Game.Buildings;
using Game.Companies;
using Game.Prefabs;
using RealisticWorkplacesAndHouseholds.Components;
using RealisticWorkplacesAndHouseholds.Jobs;
using Unity.Entities;
using Unity.Jobs;
using UnityEngine.Scripting;

namespace RealisticWorkplacesAndHouseholds.Systems
{
    public partial class RestoreWorkplaceCapacitySystem : GameSystemBase
    {
        private EntityQuery m_WorkplaceQuery;

        [Preserve]
        protected override void OnCreate()
        {
            base.OnCreate();
            m_WorkplaceQuery = GetEntityQuery(new UpdateWorkplaceJobQuery().Query);
            RequireForUpdate(m_WorkplaceQuery);
        }

        protected override void OnGameLoadingComplete(Colossal.Serialization.Entities.Purpose purpose, GameMode mode)
        {
            base.OnGameLoadingComplete(purpose, mode);
            m_WorkplaceQuery = GetEntityQuery(new UpdateWorkplaceJobQuery().Query);
        }

        // Run at the end of every simulation iteration, including multiple iterations
        // within one frame. The next WorkProvider pass must see the restored capacity.
        public override int GetUpdateInterval(SystemUpdatePhase phase) => 1;

        [Preserve]
        protected override void OnUpdate()
        {
            if (Mod.m_Setting.disable_workplace_calculations)
                return;

            var job = new RestoreWorkplaceCapacityJob
            {
                RealisticWorkplaceDataHandle = SystemAPI.GetComponentTypeHandle<RealisticWorkplaceData>(true),
                PrefabRefHandle = SystemAPI.GetComponentTypeHandle<PrefabRef>(true),
                PropertyRenterHandle = SystemAPI.GetComponentTypeHandle<PropertyRenter>(true),
                WorkProviderHandle = SystemAPI.GetComponentTypeHandle<WorkProvider>(false),
                PrefabRefLookup = SystemAPI.GetComponentLookup<PrefabRef>(true),
                SpawnableBuildingDataLookup = SystemAPI.GetComponentLookup<SpawnableBuildingData>(true),
                ZoneDataLookup = SystemAPI.GetComponentLookup<ZoneData>(true),
                ExtractorCompanyDataLookup = SystemAPI.GetComponentLookup<ExtractorCompanyData>(true),
                ABCWorkplaceOverrideLookup = SystemAPI.GetComponentLookup<ABCWorkplaceOverride>(true),
            };
            Dependency = job.ScheduleParallel(m_WorkplaceQuery, Dependency);
        }
    }
}
