using Game;
using Game.Buildings;
using Game.Common;
using Game.Prefabs;
using Game.Tools;
using Game.Zones;
using RealisticWorkplacesAndHouseholds.Components;
using RealisticWorkplacesAndHouseholds.Jobs;
using System;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine.Scripting;

namespace RealisticWorkplacesAndHouseholds.Systems
{
    [BurstCompile]
    public partial class HouseholdUpdateSystem : GameSystemBase
    {
        private EntityQuery m_HouseholdJobQuery;
        private EntityQuery m_AssetPackQuery;
        private PrefabSystem _prefabSystem;
        private NativeParallelHashMap<Entity, FixedString64Bytes> _prefabNames;
        private NativeParallelHashMap<Entity, float3> _assetPackFactors;

        private bool m_TriggerInitialHouseholdUpdate = false;
        public static bool InitialResetQueuedThisLoad { get; private set; }
        private int _lastAssetPackCount = -1;
        private bool _hasRunInitialHouseholdReset = false;
        private bool _loggedWaitingForFootprintBuild = false;



        [Preserve]
        protected override void OnCreate()
        {
            base.OnCreate();

            EntityQueryDesc householdQuery = new()
            {
                All = new[]
                {
                    ComponentType.ReadOnly<PrefabData>(),
                    ComponentType.ReadOnly<BuildingData>(),
                    ComponentType.ReadOnly<BuildingPropertyData>(),
                    ComponentType.ReadOnly<GroupAmbienceData>(),
                    ComponentType.ReadWrite<SpawnableBuildingData>(),
                    ComponentType.ReadWrite<SubMesh>(),
                },
                None = new[]
                {
                    ComponentType.Exclude<Deleted>(),
                    ComponentType.Exclude<Temp>()
                }
            };
            m_HouseholdJobQuery = GetEntityQuery(householdQuery);

            EntityQueryDesc query = new()
            {
                All = new[]
                {
                    ComponentType.ReadOnly<AssetPackData>(),
                    ComponentType.ReadOnly<PrefabData>(),
                },
                None = new[]
                {
                    ComponentType.Exclude<Deleted>(),
                    ComponentType.Exclude<Temp>()
                }
            };
            m_AssetPackQuery = GetEntityQuery(query);

            this.RequireForUpdate(m_HouseholdJobQuery);

            _prefabSystem = World.GetOrCreateSystemManaged<PrefabSystem>();
            _prefabNames = new NativeParallelHashMap<Entity, FixedString64Bytes>(1024, Allocator.Persistent);
            _assetPackFactors = new NativeParallelHashMap<Entity, float3>(1024, Allocator.Persistent);
        }

        private float3 GetFactorsForPackName(string name)
        {
            // default: no change
            float low = 1f;
            float rowhomes = 1f;
            float medHigh = 1f;

            // normalize for simple comparisons
            string n = name.ToLowerInvariant();
            int index = -1;

            // NOTE: adjust the substring checks if your prefab names differ.
            try
            {
                if (n.Contains("uk"))
                {
                    Mod.m_Setting.packIndexLookup.TryGetValue((int)Setting.PacksEnum.UK, out index);
                    low = Mod.m_Setting.pack_low_density_factor_[index];
                    rowhomes = Mod.m_Setting.pack_row_homes_factor_[index];
                    medHigh = Mod.m_Setting.pack_medhigh_density_factor_[index];
                }
                else if (n.Contains("de"))
                {
                    Mod.m_Setting.packIndexLookup.TryGetValue((int)Setting.PacksEnum.Germany, out index);
                    low = Mod.m_Setting.pack_low_density_factor_[index];
                    rowhomes = Mod.m_Setting.pack_row_homes_factor_[index];
                    medHigh = Mod.m_Setting.pack_medhigh_density_factor_[index];
                }
                else if (n.Contains("nl"))
                {
                    Mod.m_Setting.packIndexLookup.TryGetValue((int)Setting.PacksEnum.Netherlands, out index);
                    low = Mod.m_Setting.pack_low_density_factor_[index];
                    rowhomes = Mod.m_Setting.pack_row_homes_factor_[index];
                    medHigh = Mod.m_Setting.pack_medhigh_density_factor_[index];
                }
                else if (n.Contains("fr"))
                {
                    Mod.m_Setting.packIndexLookup.TryGetValue((int)Setting.PacksEnum.France, out index);
                    low = Mod.m_Setting.pack_low_density_factor_[index];
                    rowhomes = Mod.m_Setting.pack_row_homes_factor_[index];
                    medHigh = Mod.m_Setting.pack_medhigh_density_factor_[index];
                }
                else if (n.Contains("jp"))
                {
                    Mod.m_Setting.packIndexLookup.TryGetValue((int)Setting.PacksEnum.Japan, out index);
                    low = Mod.m_Setting.pack_low_density_factor_[index];
                    rowhomes = Mod.m_Setting.pack_row_homes_factor_[index];
                    medHigh = Mod.m_Setting.pack_medhigh_density_factor_[index];
                }
                else if (n.Contains("cn"))
                {
                    Mod.m_Setting.packIndexLookup.TryGetValue((int)Setting.PacksEnum.China, out index);
                    low = Mod.m_Setting.pack_low_density_factor_[index];
                    rowhomes = Mod.m_Setting.pack_row_homes_factor_[index];
                    medHigh = Mod.m_Setting.pack_medhigh_density_factor_[index];
                }
                else if (n.Contains("ee"))
                {
                    Mod.m_Setting.packIndexLookup.TryGetValue((int)Setting.PacksEnum.EasterEurope, out index);
                    low = Mod.m_Setting.pack_low_density_factor_[index];
                    rowhomes = Mod.m_Setting.pack_row_homes_factor_[index];
                    medHigh = Mod.m_Setting.pack_medhigh_density_factor_[index];
                }
                else if (n.Contains("ussw"))
                {
                    Mod.m_Setting.packIndexLookup.TryGetValue((int)Setting.PacksEnum.USSW, out index);
                    low = Mod.m_Setting.pack_low_density_factor_[index];
                    rowhomes = Mod.m_Setting.pack_row_homes_factor_[index];
                    medHigh = Mod.m_Setting.pack_medhigh_density_factor_[index];
                }
                else if (n.Contains("usne"))
                {
                    Mod.m_Setting.packIndexLookup.TryGetValue((int)Setting.PacksEnum.USNE, out index);
                    low = Mod.m_Setting.pack_low_density_factor_[index];
                    rowhomes = Mod.m_Setting.pack_row_homes_factor_[index];
                    medHigh = Mod.m_Setting.pack_medhigh_density_factor_[index];
                }
                else if (n.Contains("mediterraneanheritage"))
                {
                    Mod.m_Setting.packIndexLookup.TryGetValue((int)Setting.PacksEnum.Mediterranean, out index);
                    low = Mod.m_Setting.pack_low_density_factor_[index];
                    rowhomes = Mod.m_Setting.pack_row_homes_factor_[index];
                    medHigh = Mod.m_Setting.pack_medhigh_density_factor_[index];
                }
                else if (n.Contains("dragongate"))
                {
                    Mod.m_Setting.packIndexLookup.TryGetValue((int)Setting.PacksEnum.DragonGate, out index);
                    low = Mod.m_Setting.pack_low_density_factor_[index];
                    rowhomes = Mod.m_Setting.pack_row_homes_factor_[index];
                    medHigh = Mod.m_Setting.pack_medhigh_density_factor_[index];
                }
                else if (n.Contains("skyscrapers"))
                {
                    Mod.m_Setting.packIndexLookup.TryGetValue((int)Setting.PacksEnum.Skyscrapers, out index);
                    low = Mod.m_Setting.pack_low_density_factor_[index];
                    rowhomes = Mod.m_Setting.pack_row_homes_factor_[index];
                    medHigh = Mod.m_Setting.pack_medhigh_density_factor_[index];
                }
            }
            catch (Exception e)
            {
                Mod.log.Error($"Error processing asset pack name '{n}', index:{index}: {e}");
            }
            
            return new float3(low, rowhomes, medHigh);
        }


        private void BuildPrefabMaps(EntityQuery query)
        {
            _prefabNames.Clear();
            _assetPackFactors.Clear();

            using var entities = query.ToEntityArray(Allocator.Temp);
            _lastAssetPackCount = entities.Length;

            for (int i = 0; i < entities.Length; i++)
            {
                Entity pack = entities[i];
                FixedString64Bytes fs = _prefabSystem.GetPrefabName(pack);
                _prefabNames.TryAdd(pack, fs);

                float3 factors = GetFactorsForPackName(fs.ToString());
                _assetPackFactors.TryAdd(pack, factors);

                Mod.log.Info($"Asset Pack:{fs} - Factors: LowDensity={factors.x}, RowHomes={factors.y}, MedHigh={factors.z}");
            }
        }



        protected override void OnGameLoadingComplete(Colossal.Serialization.Entities.Purpose purpose, GameMode mode)
        {
            base.OnGameLoadingComplete(purpose, mode);

            InitialResetQueuedThisLoad = false;
            _hasRunInitialHouseholdReset = false;
            _loggedWaitingForFootprintBuild = false;
            _lastAssetPackCount = -1;

            if (_prefabNames.IsCreated)
                _prefabNames.Clear();
            if (_assetPackFactors.IsCreated)
                _assetPackFactors.Clear();

            if (mode == GameMode.Game && !Mod.m_Setting.disable_households_calculations)
            {
                m_TriggerInitialHouseholdUpdate = true;
                // Reset before the first simulation tick: prefabs still hold vanilla capacity
                // here, and vanilla PropertyRenterSystem/PropertyRenterRemoveSystem drop every
                // renter above it with no limit.
                RunPendingReset();
            }
            else
            {
                m_TriggerInitialHouseholdUpdate = false;
            }
        }

        // The job writes prefab BuildingPropertyData, so every run stalls all vanilla jobs that
        // read it. Prefab data rarely changes; the change filter covers the gap. The load-time
        // reset does not wait for this: it runs from OnGameLoadingComplete.
        public override int GetUpdateInterval(SystemUpdatePhase phase) => 64;

        [Preserve]
        protected override void OnUpdate()
        {
            if (!RunPendingReset() && !m_TriggerInitialHouseholdUpdate)
                UpdateHouseholds(reset: false);
        }

        // Returns true when a reset was scheduled.
        private bool RunPendingReset()
        {
            int packCountNow = m_AssetPackQuery.CalculateEntityCount();

            // Rebuild when the set of packs changed since we last built (-1 forces the first build);
            // an empty map is not a trigger, or setups without packs would reset every run.
            if (_lastAssetPackCount != packCountNow)
            {
                Mod.log.Info($"(Re)building Asset Pack maps. last={_lastAssetPackCount}, now={packCountNow}");
                BuildPrefabMaps(m_AssetPackQuery);

                if (_hasRunInitialHouseholdReset)
                    m_TriggerInitialHouseholdUpdate = true;
            }

            if (!m_TriggerInitialHouseholdUpdate)
                return false;

            if (!UsableFootprintBuildSystem.IsBuilt)
                World.GetExistingSystemManaged<UsableFootprintBuildSystem>()?.EnsureBuilt();

            if (!UsableFootprintBuildSystem.IsBuilt)
            {
                if (!_loggedWaitingForFootprintBuild)
                {
                    Mod.log.Info("[RWH] Waiting for usable footprint data before household reset.");
                    _loggedWaitingForFootprintBuild = true;
                }

                return false;
            }

            UpdateHouseholds(reset: true);
            m_TriggerInitialHouseholdUpdate = false;
            _hasRunInitialHouseholdReset = true;
            _loggedWaitingForFootprintBuild = false;
            return true;
        }


        private void UpdateHouseholds(bool reset)
        {
            var query = m_HouseholdJobQuery;

            if (reset)
                InitialResetQueuedThisLoad = true;

            if (reset)
                query.ResetFilter();
            else
                query.SetChangedVersionFilter(typeof(BuildingPropertyData));

            UpdateHouseholdJob job = new UpdateHouseholdJob
            {
#if RWH_ABC_DIAGNOSTICS
                Diagnostic = World.GetOrCreateSystemManaged<ABCDiagnosticSystem>().GetWriter(),
#endif
                EntityTypeHandle = SystemAPI.GetEntityTypeHandle(),
                BuildingDataHandle = SystemAPI.GetComponentTypeHandle<BuildingData>(true),
                meshDataLookup = SystemAPI.GetComponentLookup<MeshData>(true),
                SubMeshHandle = SystemAPI.GetBufferTypeHandle<SubMesh>(true),
                SpawnableBuildingHandle = SystemAPI.GetComponentTypeHandle<SpawnableBuildingData>(true),
                AssetPackElementBufferLookup = SystemAPI.GetBufferLookup<AssetPackElement>(true),
                AssetPackDataLookup = SystemAPI.GetComponentLookup<AssetPackData>(true),
                PrefabDataLookup = SystemAPI.GetComponentLookup<PrefabData>(true),
                BuildingPropertyDataHandle = SystemAPI.GetComponentTypeHandle<BuildingPropertyData>(false),
                ZoneDataLookup = SystemAPI.GetComponentLookup<ZoneData>(true),
                GroupAmbienceDataHandle = SystemAPI.GetComponentTypeHandle<GroupAmbienceData>(true),
                ABCHouseholdOverrideLookup = SystemAPI.GetComponentLookup<RealisticWorkplacesAndHouseholds.Components.ABCHouseholdOverride>(true),
                sqm_per_apartment = Mod.m_Setting.residential_sqm_per_apartment,
                sqm_per_apartment_lowrent = Mod.m_Setting.residential_lowrent_sqm_per_apartment,
                residential_avg_floor_height = Mod.m_Setting.residential_avg_floor_height,
                enable_low_density_roof_deduction = Mod.m_Setting.enable_low_density_roof_deduction,
                low_density_roof_deduction = Mod.m_Setting.low_density_roof_deduction,
                enable_rh_apt_per_floor = !Mod.m_Setting.disable_row_homes_apt_per_floor,
                rowhome_apt_per_floor = Mod.m_Setting.rowhomes_apt_per_floor,
                rowhome_basement = Mod.m_Setting.rowhomes_basement,
                units_per_elevator = Mod.m_Setting.residential_units_per_elevator,
                single_family = Mod.m_Setting.single_household_low_density,
                allow_shared_single_family_homes = Mod.m_Setting.allow_shared_single_family_homes,
                shared_single_family_home_rate = Mod.m_Setting.shared_single_family_home_rate,
                luxury_highrise_less_apt = !Mod.m_Setting.disable_high_level_less_apt,
                lv4_increase = Mod.m_Setting.residential_l4_reduction / 100f,
                lv5_increase = Mod.m_Setting.residential_l5_reduction / 100f,
                hallway_pct = Mod.m_Setting.residential_hallway_space / 100f,
                global_reduction = Mod.m_Setting.results_reduction / 100f,
                residential_footprint_max_reduction = Mod.m_Setting.footprint_max_reduction,
                sqm_per_apartment_lowdensity = Mod.m_Setting.residential_lowdensity_sqm_per_apartment,
                UffLookup = SystemAPI.GetComponentLookup<RealisticWorkplacesAndHouseholds.Components.UsableFootprintFactor>(true),
                RowHomeLikeLookup = SystemAPI.GetComponentLookup<RowHomeLike>(true),
                PrefabNameMap = _prefabNames,
                AssetPackFactorsLookup = _assetPackFactors,
                reset = reset,
            };

            this.Dependency = job.ScheduleParallel(query, this.Dependency);
#if RWH_ABC_DIAGNOSTICS
            World.GetOrCreateSystemManaged<ABCDiagnosticSystem>().AddProducer(this.Dependency);
#endif

            // Scheduled from OnGameLoadingComplete the job is invisible to ECS dependency tracking,
            // so vanilla could read capacity before it is written. Finish it now.
            if (reset)
                this.Dependency.Complete();
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            if (_prefabNames.IsCreated)
                _prefabNames.Dispose();
            if (_assetPackFactors.IsCreated)                 
                _assetPackFactors.Dispose();
        }
    }
}
