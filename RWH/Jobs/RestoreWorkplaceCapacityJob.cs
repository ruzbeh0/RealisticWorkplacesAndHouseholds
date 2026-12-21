using Game.Buildings;
using Game.Companies;
using Game.Prefabs;
using RealisticWorkplacesAndHouseholds.Components;
using Unity.Burst;
using Unity.Burst.Intrinsics;
using Unity.Collections;
using Unity.Entities;

namespace RealisticWorkplacesAndHouseholds.Jobs
{
    [BurstCompile]
    public struct RestoreWorkplaceCapacityJob : IJobChunk
    {
        public bool HasChangeCompanyOverride;
        [ReadOnly] public DynamicComponentTypeHandle ChangeCompanyOverrideHandle;
        public ComponentTypeHandle<RealisticWorkplaceData> RealisticWorkplaceDataHandle;
        [ReadOnly] public ComponentTypeHandle<PrefabRef> PrefabRefHandle;
        [ReadOnly] public ComponentTypeHandle<PropertyRenter> PropertyRenterHandle;
        public ComponentTypeHandle<WorkProvider> WorkProviderHandle;
        [ReadOnly] public ComponentLookup<PrefabRef> PrefabRefLookup;
        [ReadOnly] public ComponentLookup<SpawnableBuildingData> SpawnableBuildingDataLookup;
        [ReadOnly] public ComponentLookup<ZoneData> ZoneDataLookup;
        [ReadOnly] public ComponentLookup<ExtractorCompanyData> ExtractorCompanyDataLookup;
        [ReadOnly] public ComponentLookup<ABCWorkplaceOverride> ABCWorkplaceOverrideLookup;

        public void Execute(in ArchetypeChunk chunk, int unfilteredChunkIndex,
            bool useEnabledMask, in v128 chunkEnabledMask)
        {
            var targets = chunk.GetNativeArray(ref RealisticWorkplaceDataHandle);
            if (HasChangeCompanyOverride && chunk.Has(ref ChangeCompanyOverrideHandle))
            {
                // Retire the old target even when this pass runs before the calculator.
                for (int i = 0; i < targets.Length; i++)
                {
                    var target = targets[i];
                    if (target.max_workers == 0)
                        continue;
                    target.max_workers = 0;
                    targets[i] = target;
                }
                return;
            }

            var prefabs = chunk.GetNativeArray(ref PrefabRefHandle);
            var renters = chunk.GetNativeArray(ref PropertyRenterHandle);
            var providers = chunk.GetNativeArray(ref WorkProviderHandle);

            for (int i = 0; i < chunk.Count; i++)
            {
                int target = targets[i].max_workers;
                if (target <= 0 || providers[i].m_MaxWorkers == target)
                    continue;

                var companyPrefab = prefabs[i].m_Prefab;
                if (ABCWorkplaceOverrideLookup.HasComponent(companyPrefab) ||
                    ExtractorCompanyDataLookup.HasComponent(companyPrefab) ||
                    !PrefabRefLookup.TryGetComponent(renters[i].m_Property, out var propertyPrefab) ||
                    ABCWorkplaceOverrideLookup.HasComponent(propertyPrefab.m_Prefab) ||
                    !SpawnableBuildingDataLookup.TryGetComponent(propertyPrefab.m_Prefab, out var spawnable) ||
                    !ZoneDataLookup.HasComponent(spawnable.m_ZonePrefab))
                    continue;

                var provider = providers[i];
                provider.m_MaxWorkers = target;
                providers[i] = provider;
            }
        }
    }
}
