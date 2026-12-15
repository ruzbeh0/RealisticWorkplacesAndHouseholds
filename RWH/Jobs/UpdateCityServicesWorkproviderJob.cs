using Game.Buildings;
using Game.City;
using Game.Common;
using Game.Companies;
using Game.Prefabs;
using Game.Tools;
using RealisticWorkplacesAndHouseholds.Components;
using Unity.Burst;
using Unity.Burst.Intrinsics;
using Unity.Collections;
using Unity.Entities;

namespace RealisticWorkplacesAndHouseholds.Jobs
{
    public struct UpdateCityServicesWorkplaceJobQuery
    {
        public EntityQueryDesc[] Query;

        public UpdateCityServicesWorkplaceJobQuery()
        {
            Query = new[]
            {
                new EntityQueryDesc
                {
                    // Employee is retained when vanilla removes a zero-capacity
                    // provider. Including it allows a staffed root to recover on load.
                    All = new[]
                    {
                        ComponentType.ReadOnly<PrefabRef>(),
                        ComponentType.ReadOnly<Employee>()
                    },
                    Any = new[]
                    {
                        ComponentType.ReadOnly<ElectricityProducer>(),
                        ComponentType.ReadOnly<Game.Buildings.School>(),
                        ComponentType.ReadOnly<Game.Buildings.Hospital>(),
                        ComponentType.ReadOnly<Game.Buildings.PoliceStation>(),
                        ComponentType.ReadOnly<Game.Buildings.Prison>(),
                        ComponentType.ReadOnly<Game.Buildings.FireStation>(),
                        ComponentType.ReadOnly<Game.Buildings.CargoTransportStation>(),
                        ComponentType.ReadOnly<Game.Buildings.TransportDepot>(),
                        ComponentType.ReadOnly<Game.Buildings.GarbageFacility>(),
                        ComponentType.ReadOnly<Game.Buildings.MaintenanceDepot>(),
                        ComponentType.ReadOnly<Game.Buildings.PostFacility>(),
                        ComponentType.ReadOnly<Game.Buildings.AdminBuilding>(),
                        ComponentType.ReadOnly<Game.Buildings.WelfareOffice>(),
                        ComponentType.ReadOnly<Game.Buildings.ResearchFacility>(),
                        ComponentType.ReadOnly<Game.Buildings.TransportStation>(),
                        ComponentType.ReadOnly<Game.Buildings.TelecomFacility>(),
                        ComponentType.ReadOnly<Game.Buildings.Park>(),
                        ComponentType.ReadOnly<Game.Buildings.ParkingFacility>()
                    },
                    None = new[]
                    {
                        ComponentType.Exclude<Game.Buildings.ServiceUpgrade>(),
                        ComponentType.Exclude<Owner>(),
                        ComponentType.Exclude<Deleted>(),
                        ComponentType.Exclude<Temp>()
                    }
                }
            };
        }
    }

    [BurstCompile]
    public struct UpdateCityServicesWorkproviderJob : IJobChunk
    {
        public EntityTypeHandle EntityTypeHandle;
        public ComponentTypeHandle<WorkProvider> WorkProviderHandle;
        [ReadOnly] public ComponentTypeHandle<PrefabRef> PrefabRefHandle;
        [ReadOnly] public ComponentLookup<PrefabRef> PrefabRefLookup;
        [ReadOnly] public ComponentLookup<WorkplaceData> WorkplaceDataLookup;
        [ReadOnly] public ComponentLookup<SchoolData> SchoolDataLookup;
        [ReadOnly] public ComponentLookup<Deleted> DeletedLookup;
        [ReadOnly] public ComponentLookup<ABCWorkplaceOverride> ABCWorkplaceOverrideLookup;
        [ReadOnly] public BufferLookup<InstalledUpgrade> InstalledUpgradeLookup;
        [ReadOnly] public BufferLookup<Game.Buildings.Student> StudentLookup;
        public short InitialEfficiencyCooldown;
        public EntityCommandBuffer.ParallelWriter ecb;

        public void Execute(in ArchetypeChunk chunk, int unfilteredChunkIndex,
            bool useEnabledMask, in v128 chunkEnabledMask)
        {
            var entities = chunk.GetNativeArray(EntityTypeHandle);
            var prefabs = chunk.GetNativeArray(ref PrefabRefHandle);
            var providers = chunk.GetNativeArray(ref WorkProviderHandle);

            for (int i = 0; i < entities.Length; i++)
            {
                Entity prefab = prefabs[i].m_Prefab;
                if (ABCWorkplaceOverrideLookup.HasComponent(prefab) ||
                    !WorkplaceDataLookup.HasComponent(prefab))
                    continue;

                // Prefab capacities have already been calculated once. Use vanilla's
                // aggregation for upgrades and school enrollment instead of a second,
                // divergent geometry calculation or a second global reduction.
                int workers = CityUtils.GetCityServiceWorkplaceMaxWorkers(entities[i],
                    ref PrefabRefLookup, ref InstalledUpgradeLookup, ref DeletedLookup,
                    ref WorkplaceDataLookup, ref SchoolDataLookup, ref StudentLookup);
                if (providers.Length > 0)
                {
                    var provider = providers[i];
                    if (provider.m_MaxWorkers == workers)
                        continue;
                    provider.m_MaxWorkers = workers;
                    providers[i] = provider;
                }
                else if (workers > 0)
                {
                    // Never replace the employee buffer or manufacture an employer
                    // for an intentionally zero-staffed asset/upgrade.
                    ecb.AddComponent(unfilteredChunkIndex, entities[i],
                        new WorkProvider
                        {
                            m_MaxWorkers = workers,
                            m_EfficiencyCooldown = InitialEfficiencyCooldown
                        });
                }
            }
        }
    }
}
