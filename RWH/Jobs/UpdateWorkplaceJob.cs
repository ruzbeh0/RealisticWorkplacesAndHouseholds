using Game.Buildings;
using Game.Citizens;
using Game.Common;
using Game.Companies;
using Game.Economy;
using Game.Objects;
using Game.Prefabs;
using Game.Tools;
using Mono.Cecil;
using RealisticWorkplacesAndHouseholds;
using RealisticWorkplacesAndHouseholds.Components;
using System;
using System.Runtime.CompilerServices;
using Unity.Burst;
using Unity.Burst.Intrinsics;
using Unity.Collections;
using Unity.Entities;
using Unity.Entities.UniversalDelegates;
using Unity.Mathematics;
using UnityEngine;
using static Game.Prefabs.TriggerPrefabData;

namespace RealisticWorkplacesAndHouseholds.Jobs
{
    public struct UpdateWorkplaceJobQuery
    {
        public EntityQueryDesc[] Query;

        public UpdateWorkplaceJobQuery()
        {
            Query =
            [
                new()
                {
                    All =
                    [
                        ComponentType.ReadOnly<PrefabRef>(),
                        ComponentType.ReadOnly<CompanyData>(),
                        ComponentType.ReadOnly<PropertyRenter>(),
                        ComponentType.ReadWrite<WorkProvider>(),
                        ComponentType.ReadWrite<RealisticWorkplaceData>(),
                    ],
                    Any = [
               
                    ],
                    None =
                    [
                        ComponentType.Exclude<Game.Companies.StorageCompany>(),
                        ComponentType.Exclude<Game.Companies.ExtractorCompany>(),
                        ComponentType.Exclude<Deleted>(),
                        ComponentType.Exclude<Temp>()
                    ],
                },
            ];
        }
    }

    [BurstCompile]
    public struct UpdateWorkplaceJob : IJobChunk
    {
        public bool HasChangeCompanyOverride;
        [ReadOnly] public DynamicComponentTypeHandle ChangeCompanyOverrideHandle;
        public EntityTypeHandle EntityTypeHandle;
        public ComponentTypeHandle<RealisticWorkplaceData> RealisticWorkplaceDataHandle;
#if RWH_ABC_DIAGNOSTICS
        public RealisticWorkplacesAndHouseholds.Systems.ABCDiagnosticWriter Diagnostic;
#endif
        [ReadOnly]
        public ComponentLookup<RealisticWorkplacesAndHouseholds.Components.UsableFootprintFactor> UffLookup;


        [ReadOnly]
        public ComponentTypeHandle<CompanyData> CompanyDataHandle;
        [ReadOnly]
        public ComponentTypeHandle<PropertyRenter> PropertyRenterHandle;
        public ComponentTypeHandle<WorkProvider> WorkProviderHandle;
        [ReadOnly]
        public ComponentLookup<IndustrialProcessData> IndustrialProcessDataLookup;
        [ReadOnly]
        public ComponentLookup<PrefabRef> PrefabRefLookup;
        [ReadOnly]
        public ComponentTypeHandle<PrefabRef> PrefabRefHandle;
        [ReadOnly]
        public BufferLookup<SubMesh> PrefabSubMeshesLookup;
        [ReadOnly]
        public ComponentLookup<MeshData> meshDataLookup;
        [ReadOnly]
        public ComponentLookup<SpawnableBuildingData> SpawnableBuildingDataLookup;
        [ReadOnly]
        public ComponentLookup<ZoneData> ZoneDataLookup;
        [ReadOnly]
        public ComponentLookup<BuildingPropertyData> BuildingPropertyDataLookup;
        [ReadOnly]
        public ComponentLookup<ExtractorCompanyData> ExtractorCompanyDataLookup;
        [ReadOnly]
        public ComponentLookup<Game.Companies.StorageCompany> StorageCompanyLookup;
        [ReadOnly]
        public ComponentLookup<RealisticWorkplacesAndHouseholds.Components.ABCWorkplaceOverride> ABCWorkplaceOverrideLookup;
        [ReadOnly]
        public float commercial_sqm_per_employee;
        [ReadOnly]
        public float office_sqm_per_employee;
        [ReadOnly]
        public float commercial_avg_floor_height;
        [ReadOnly]
        public float industry_sqm_per_employee;
        [ReadOnly]
        public float industry_avg_floor_height;
        [ReadOnly]
        public int office_sqm_per_elevator;
        [ReadOnly]
        public bool commercial_self_service_gas;
        [ReadOnly]
        public float non_usable_space_pct;
        [ReadOnly]
        public float commercial_sqm_per_worker_restaurants;
        [ReadOnly]
        public float commercial_sqm_per_worker_supermarket;
        [ReadOnly]
        public float commercial_sqm_per_worker_rec_entertainment;
        [ReadOnly]
        public float commercial_sqm_per_worker_hotels;
        [ReadOnly]
        public float global_reduction;
        [ReadOnly]
        public bool reset;
        [ReadOnly]
        public int industry_base_threshold;
        [ReadOnly]
        public int office_height_threshold;

        public UpdateWorkplaceJob()
        {

        }

        float GetIndustryFactor(Game.Economy.Resource resource)
        {
            return resource switch
            {
                Game.Economy.Resource.Furniture => 1.2f,
                Game.Economy.Resource.Textiles => 1.3f,
                Game.Economy.Resource.Chemicals => 0.8f,
                Game.Economy.Resource.Plastics => 0.9f,
                Game.Economy.Resource.Electronics => 0.7f,
                Game.Economy.Resource.Vehicles => 0.6f,
                Game.Economy.Resource.Food => 1.1f,
                Game.Economy.Resource.Beverages => 1.05f,
                Game.Economy.Resource.Paper => 0.9f,
                Game.Economy.Resource.Pharmaceuticals => 0.75f,
                Game.Economy.Resource.Fish => 3f,
                _ => 1.0f
            };
        }

        public void Execute(in ArchetypeChunk chunk,
    int unfilteredChunkIndex,
    bool useEnabledMask,
    in v128 chunkEnabledMask)
        {
            var entities = chunk.GetNativeArray(EntityTypeHandle);
            var workProviderArr = chunk.GetNativeArray(ref WorkProviderHandle);
            var propertyRenterArr = chunk.GetNativeArray(ref PropertyRenterHandle);
            var prefabRefArr = chunk.GetNativeArray(ref PrefabRefHandle);
            var realisticWorkplaceArr = chunk.GetNativeArray(ref RealisticWorkplaceDataHandle);

            if (HasChangeCompanyOverride && chunk.Has(ref ChangeCompanyOverrideHandle))
            {
                // Retire cached targets so removal cannot restore a pre-override value.
                for (int i = 0; i < realisticWorkplaceArr.Length; i++)
                    ClearTarget(realisticWorkplaceArr, i);
                return;
            }

            //Mod.log.Info($"reset:{reset}, length:{workProviderArr.Length}");
            for (int i = 0; i < workProviderArr.Length; i++)
            {
                var entity = entities[i];
                PropertyRenter propertyRenter = propertyRenterArr[i];
                WorkProvider workProvider = workProviderArr[i];
                PrefabRef prefab1 = prefabRefArr[i];

                var realisticWorkplace = realisticWorkplaceArr[i];

                if (StorageCompanyLookup.HasComponent(entity))
                {
                    ClearTarget(realisticWorkplaceArr, i);
                    continue;
                }

                if (!PrefabRefLookup.TryGetComponent(propertyRenter.m_Property, out var prefab2))
                {
                    ClearTarget(realisticWorkplaceArr, i);
                    continue;
                }

                var prefab2Entity = prefab2.m_Prefab;
                var prefab1Entity = prefab1.m_Prefab;

                if (ExtractorCompanyDataLookup.HasComponent(prefab1Entity))
                {
                    ClearTarget(realisticWorkplaceArr, i);
                    continue;
                }

                // ABC can own the company prefab's WorkplaceData or a building-prefab
                // target whose renters receive the matching WorkProvider override.
                if (ABCWorkplaceOverrideLookup.HasComponent(prefab1Entity) ||
                    ABCWorkplaceOverrideLookup.HasComponent(prefab2Entity))
                {
#if RWH_ABC_DIAGNOSTICS
                    Diagnostic.Record(prefab1Entity, entity, 4, workProvider.m_MaxWorkers, workProvider.m_MaxWorkers, reset, true);
                    Diagnostic.Record(prefab2Entity, entity, 4, workProvider.m_MaxWorkers, workProvider.m_MaxWorkers, reset, true);
#endif
                    ClearTarget(realisticWorkplaceArr, i);
                    continue;
                }

                bool hasSpawnableBuildingData = SpawnableBuildingDataLookup.TryGetComponent(prefab2Entity, out var spawnBuildingData);
                bool hasBuildingPropertyData = BuildingPropertyDataLookup.TryGetComponent(prefab2Entity, out var buildingPropertyData);
                bool hasIndustrialProcessData = IndustrialProcessDataLookup.TryGetComponent(prefab1Entity, out var industrialProcessData);

                if (!hasSpawnableBuildingData || spawnBuildingData.m_ZonePrefab == Entity.Null)
                {
                    ClearTarget(realisticWorkplaceArr, i);
                    continue;
                }

                if (!ZoneDataLookup.TryGetComponent(spawnBuildingData.m_ZonePrefab, out var zonedata))
                {
                    ClearTarget(realisticWorkplaceArr, i);
                    continue;
                }

                if (!PrefabSubMeshesLookup.TryGetBuffer(prefab2Entity, out var subMeshes))
                {
                    ClearTarget(realisticWorkplaceArr, i);
                    continue;
                }

                var dimensions = BuildingUtils.GetBuildingDimensions(subMeshes, meshDataLookup);
                var size = BuildingUtils.GetBuildingSize(dimensions);
                float width = size.x;
                float length = size.z;
                float height = size.y;

                // An empty or non-building mesh buffer has no usable dimensions.
                // Retire its cached target instead of turning missing geometry into
                // a persistent one-worker override.
                // A flat positive footprint still uses GetPeople's one-floor minimum.
                if (!IsUsableDimension(width) || !IsUsableDimension(length) ||
                    !math.isfinite(height) || height < 0f)
                {
                    ClearTarget(realisticWorkplaceArr, i);
                    continue;
                }

                int original_workers = workProvider.m_MaxWorkers;
                int new_workers = original_workers;

                // High density buildings have lobby
                int floor_offset = (zonedata.m_MaxHeight > 25) ? 1 : 0;

                float uff = UffLookup.HasComponent(prefab2Entity) ? UffLookup[prefab2Entity].Value : 1f;
                if (!IsUsableDimension(uff))
                {
                    ClearTarget(realisticWorkplaceArr, i);
                    continue;
                }
                width *= (float)Math.Sqrt(uff);
                length *= (float)Math.Sqrt(uff);

                if (!IsUsableDimension(width) || !IsUsableDimension(length))
                {
                    ClearTarget(realisticWorkplaceArr, i);
                    continue;
                }


                if (zonedata.m_AreaType == Game.Zones.AreaType.Residential)
                {
                    new_workers = BuildingUtils.GetPeople(width, length, height, commercial_avg_floor_height, commercial_sqm_per_employee, 0, 0, 1);
                }
                else if (zonedata.m_AreaType == Game.Zones.AreaType.Commercial)
                {
                    float area = commercial_sqm_per_employee;

                    if (hasBuildingPropertyData)
                    {
                        var resource = buildingPropertyData.m_AllowedSold;
                        bool specialSmoothing = true;

                        if (resource == Game.Economy.Resource.Petrochemicals && commercial_self_service_gas)
                        {
                            area *= 1.8f;
                            specialSmoothing = false;
                        }
                        else if (resource == Game.Economy.Resource.Meals)
                        {
                            area = commercial_sqm_per_worker_restaurants;
                        }
                        else if (resource == Game.Economy.Resource.Beverages ||
                                 resource == Game.Economy.Resource.ConvenienceFood ||
                                 resource == Game.Economy.Resource.Food)
                        {
                            area = commercial_sqm_per_worker_supermarket;
                        }
                        else if (resource == Game.Economy.Resource.Recreation ||
                                 resource == Game.Economy.Resource.Entertainment)
                        {
                            area = commercial_sqm_per_worker_rec_entertainment;
                            specialSmoothing = false;
                        }
                        else if ((resource & Game.Economy.Resource.Lodging) != Game.Economy.Resource.NoResource)
                        {
                            area = commercial_sqm_per_worker_hotels;
                            specialSmoothing = false;
                        }

                        if (specialSmoothing)
                        {
                            // Increases workers for small commercial buildings, decreases for large ones. 
                            area /= BuildingUtils.supermarket_worker_size_multiplier(width, length);
                        } else
                        {
                            area *= BuildingUtils.smooth_area_factor(70 * 70, width, length);
                        }
                    }

                    new_workers = BuildingUtils.GetPeople(width, length, height, commercial_avg_floor_height, area, 0, office_sqm_per_elevator);
                }
                else if ((zonedata.m_ZoneFlags & ZoneFlags.Office) != 0)
                {
                    float employee_area = office_sqm_per_employee;
                    float area = employee_area * (1 + non_usable_space_pct);
                    float height_factor = BuildingUtils.smooth_height_factor(office_height_threshold, height / commercial_avg_floor_height);

                    new_workers = BuildingUtils.GetPeople(width, length, height, commercial_avg_floor_height, area * height_factor, floor_offset, office_sqm_per_elevator);
                }
                else
                {

                    float area_factor = BuildingUtils.smooth_area_factor4(industry_base_threshold, width, length);

                    if (hasIndustrialProcessData)
                    {
                        
                        var resource = industrialProcessData.m_Output.m_Resource;
                        
                        if (resource == Game.Economy.Resource.Wood || resource == Game.Economy.Resource.Vegetables || resource == Game.Economy.Resource.Cotton || resource == Game.Economy.Resource.Grain ||
                            resource == Game.Economy.Resource.Livestock || resource == Game.Economy.Resource.Oil || resource == Game.Economy.Resource.Ore || resource == Game.Economy.Resource.Coal || resource == Game.Economy.Resource.Stone)
                        {
                            ClearTarget(realisticWorkplaceArr, i);
                            continue; // Skip extractors
                        }

                        area_factor *= GetIndustryFactor(resource);

                    }
                    //Using max floors of 2 for industry
                    new_workers = BuildingUtils.GetPeople(width, length, height, industry_avg_floor_height, industry_sqm_per_employee * area_factor, 0, 0, 2);
                }

                new_workers = Math.Max(1, (int)(new_workers * (1f - global_reduction)));

                // Store the target on the company, never on its shared company prefab.
                // The restoration pass reads this after vanilla's staffing clamps.
                if (realisticWorkplace.max_workers != new_workers)
                {
                    realisticWorkplace.max_workers = new_workers;
                    realisticWorkplaceArr[i] = realisticWorkplace;
                }

                if (new_workers != original_workers)
                {
                    workProvider.m_MaxWorkers = new_workers;
#if RWH_ABC_DIAGNOSTICS
                    Diagnostic.Record(prefab1Entity, entity, 2, original_workers, new_workers, reset, false);
                    Diagnostic.Record(prefab2Entity, entity, 2, original_workers, new_workers, reset, false);
#endif
                    workProviderArr[i] = workProvider;
                }
            }
        }

        private static bool IsUsableDimension(float value) => value > 0f && math.isfinite(value);

        private static void ClearTarget(NativeArray<RealisticWorkplaceData> targets, int index)
        {
            var target = targets[index];
            if (target.max_workers == 0)
                return;

            // Retire unsupported/externally-owned targets without rewriting stable caches.
            target.max_workers = 0;
            targets[index] = target;
        }

    }
}
