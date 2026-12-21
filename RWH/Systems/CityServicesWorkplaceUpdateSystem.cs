using System.Collections.Generic;
using Colossal.Serialization.Entities;
using Game;
using Game.Buildings;
using Game.Common;
using Game.Companies;
using Game.Prefabs;
using Game.SceneFlow;
using Game.Settings;
using RealisticWorkplacesAndHouseholds;
using RealisticWorkplacesAndHouseholds.Components;
using RealisticWorkplacesAndHouseholds.Jobs;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine.Scripting;

namespace RealisticWorkplacesAndHouseholds.Systems
{
    [BurstCompile]
    public partial class CityServicesWorkplaceUpdateSystem : GameSystemBase
    {
        private EntityQuery m_UpdateCityServicesJobQuery;
        private EntityQuery m_ParkPrefabs;
        // Prefab entities may survive a city reload. Keep only the last pass's
        // changes, so a previous area estimate cannot become the vanilla input.
        private readonly Dictionary<Entity, (int original, int applied)> m_ParkChanges = new();

        EndFrameBarrier m_EndFrameBarrier;

        [Preserve]
        protected override void OnCreate()
        {
            base.OnCreate();

            m_EndFrameBarrier = World.GetOrCreateSystemManaged<EndFrameBarrier>();

            // Job Queries
            UpdateCityServicesJobQuery UpdateCityServicesJobQuery = new();
            m_UpdateCityServicesJobQuery = GetEntityQuery(UpdateCityServicesJobQuery.Query);

            m_ParkPrefabs = GetEntityQuery(ComponentType.ReadOnly<ParkData>(),
                ComponentType.ReadOnly<LeisureProviderData>(), ComponentType.ReadOnly<WorkplaceData>(),
                ComponentType.ReadOnly<BuildingData>(), ComponentType.ReadOnly<PrefabData>(),
                ComponentType.ReadOnly<SubMesh>(), ComponentType.Exclude<ABCWorkplaceOverride>());

            RequireAnyForUpdate(
                m_UpdateCityServicesJobQuery
            );
        }

        protected override void OnGamePreload(Purpose purpose, GameMode mode)
        {
            base.OnGamePreload(purpose, mode);
            if (mode != GameMode.Game)
            {
                return;
            }
        }

        protected override void OnGameLoadingComplete(Purpose purpose, GameMode mode)
        {
            base.OnGameLoadingComplete(purpose, mode);

            if (Mod.m_Setting.disable_cityservices_calculations) return;
            var inputs = PrepareDistrictParks();
            UpdateCityServices();
            // Load callbacks run outside SystemBase's normal dependency publication.
            // Finish borrowed chunk writes before another callback can change archetypes.
            Dependency.Complete();
            foreach (var input in inputs)
            {
                var applied = EntityManager.GetComponentData<WorkplaceData>(input.Key);
                if (applied.m_MaxWorkers != input.Value)
                    m_ParkChanges[input.Key] = (input.Value, applied.m_MaxWorkers);
            }
        }

        private Dictionary<Entity, int> PrepareDistrictParks()
        {
            var inputs = new Dictionary<Entity, int>();
            using var parks = m_ParkPrefabs.ToEntityArray(Allocator.Temp);
            foreach (var entity in parks)
            {
                var type = EntityManager.GetComponentData<LeisureProviderData>(entity).m_LeisureType;
                if (!UpdateCityServicesWorkplaceJob.IsDistrictAttraction(type)) continue;
                var data = EntityManager.GetComponentData<WorkplaceData>(entity);
                if (m_ParkChanges.TryGetValue(entity, out var previous) && data.m_MaxWorkers == previous.applied)
                {
                    data.m_MaxWorkers = previous.original;
                    EntityManager.SetComponentData(entity, data);
                }
                inputs.Add(entity, data.m_MaxWorkers);
            }
            m_ParkChanges.Clear();
            return inputs;
        }

        [Preserve]
        protected override void OnUpdate()
        {
            //UpdateCityServices();
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();

        }


        private void UpdateCityServices()
        {

            UpdateCityServicesWorkplaceJob updateCityServicesJob = new UpdateCityServicesWorkplaceJob
            {
                ecb = m_EndFrameBarrier.CreateCommandBuffer().AsParallelWriter(),
                PrefabDataLookup = SystemAPI.GetComponentTypeHandle<PrefabData>(true),
                EntityTypeHandle = SystemAPI.GetEntityTypeHandle(),
                BuildingDataLookup = SystemAPI.GetComponentTypeHandle<BuildingData>(true),
                WorkplaceDataLookup = SystemAPI.GetComponentTypeHandle<WorkplaceData>(false),
                SchoolDataLookup = SystemAPI.GetComponentLookup<SchoolData>(false),
                WelfareOfficeDataLookup = SystemAPI.GetComponentLookup<WelfareOfficeData>(true),
                FireStationDataLookup = SystemAPI.GetComponentLookup<FireStationData>(true),
                PrisonDataLookup = SystemAPI.GetComponentLookup<PrisonData>(false),
                ResearchFacilityDataLookup = SystemAPI.GetComponentLookup<ResearchFacilityData>(true),
                PostFacilityDataLookup = SystemAPI.GetComponentLookup<PostFacilityData>(true),
                PowerPlantDataLookup = SystemAPI.GetComponentLookup<PowerPlantData>(false),
                HospitalDataLookup = SystemAPI.GetComponentLookup<HospitalData>(false),
                PoliceStationDataLookup = SystemAPI.GetComponentLookup<PoliceStationData>(false),
                MaintenanceDepotDataLookup = SystemAPI.GetComponentLookup<MaintenanceDepotData>(false),
                TransportDepotDataLookup = SystemAPI.GetComponentLookup<TransportDepotData>(true),
                AdminBuildingDataLookup = SystemAPI.GetComponentLookup<AdminBuildingData>(false),
                GarbageFacilityDataLookup = SystemAPI.GetComponentLookup<GarbageFacilityData>(true),
                TransportStationDataLookup = SystemAPI.GetComponentLookup<TransportStationData>(true),
                CargoTransportStationDataLookup = SystemAPI.GetComponentLookup<CargoTransportStationData>(true),
                TelecomFacilityDataLookup = SystemAPI.GetComponentLookup<TelecomFacilityData>(true),
                SolarPoweredDataLookup = SystemAPI.GetComponentLookup<SolarPoweredData>(true),
                ParkDataLookup = SystemAPI.GetComponentLookup<ParkData>(true),
                LeisureProviders = SystemAPI.GetComponentLookup<LeisureProviderData>(true),
                vanilla_dlc_park_staffing = Mod.m_Setting.vanilla_dlc_park_staffing,
                ParkingFacilityDataLookup = SystemAPI.GetComponentLookup<ParkingFacilityData>(true),
                meshDataLookup = SystemAPI.GetComponentLookup<MeshData>(true),
                subMeshHandle = SystemAPI.GetBufferTypeHandle<SubMesh>(true),
                UffLookup = SystemAPI.GetComponentLookup<UsableFootprintFactor>(true),
                ABCWorkplaceOverrideLookup = SystemAPI.GetComponentLookup<RealisticWorkplacesAndHouseholds.Components.ABCWorkplaceOverride>(true),
                zero_park_and_parking_workers = Mod.m_Setting.zero_park_and_parking_workers,
                park_sqm_per_worker = Mod.m_Setting.park_sqm_per_worker,
                studentPerTeacher = Mod.m_Setting.students_per_teacher,
                sqm_per_student = Mod.m_Setting.sqm_per_student,
                support_staff = Mod.m_Setting.support_staff / 100f,
                sqm_per_student_college_factor = Mod.m_Setting.sqm_college_adjuster,
                sqm_per_student_university_factor = Mod.m_Setting.sqm_univ_adjuster,
                sqm_per_employee_office = Mod.m_Setting.office_sqm_per_worker,
                commercial_avg_floor_height = Mod.m_Setting.commercial_avg_floor_height,
                office_sqm_per_elevator = Mod.m_Setting.office_elevators_per_sqm,
                sqm_per_employee_police = Mod.m_Setting.police_sqm_per_worker,
                industry_avg_floor_height = Mod.m_Setting.industry_avg_floor_height,
                industry_sqm_per_employee = Mod.m_Setting.industry_sqm_per_worker,
                commercial_sqm_per_employee = Mod.m_Setting.commercial_sqm_per_worker,
                postoffice_sqm_per_employee = Mod.m_Setting.postoffice_sqm_per_worker,
                sqm_per_employee_hospital = Mod.m_Setting.hospital_sqm_per_worker,
                sqm_per_patient_hospital = Mod.m_Setting.hospital_sqm_per_patient,
                sqm_per_patient_clinic = Mod.m_Setting.clinic_sqm_per_patient,
                sqm_per_employee_clinic = Mod.m_Setting.clinic_sqm_per_worker,
                powerplant_sqm_per_employee = Mod.m_Setting.powerplant_sqm_per_worker,
                sqm_per_employee_transit = 1, //TODO
                non_usable_space_pct = Mod.m_Setting.office_non_usable_space / 100f,
                prison_non_usable_area = Mod.m_Setting.prison_non_usable_space,
                prison_officers_prisoner_ratio = Mod.m_Setting.prisoners_per_officer,
                prison_sqm_per_prisoner = Mod.m_Setting.prison_sqm_per_prisoner,
                sqm_per_employee_fire = Mod.m_Setting.fire_sqm_per_worker,
                depot_sqm_per_worker = Mod.m_Setting.depot_sqm_per_worker,
                garbage_sqm_per_worker = Mod.m_Setting.garbage_sqm_per_worker,
                more_electricity = Mod.m_Setting.increase_power_production,
                transit_sqm_per_worker = Mod.m_Setting.transit_station_sqm_per_worker,
                airport_sqm_per_worker = Mod.m_Setting.airport_sqm_per_worker,
                port_sqm_per_worker = Mod.m_Setting.port_sqm_per_worker,
                admin_sqm_per_worker = Mod.m_Setting.admin_sqm_per_worker,
                global_reduction = Mod.m_Setting.results_reduction / 100f,
                solar_reduction = Mod.m_Setting.solarpowerplant_reduction_factor,
                disable_powerplant = Mod.m_Setting.disable_powerplant,
                disable_school = Mod.m_Setting.disable_school,
                disable_police = Mod.m_Setting.disable_police,
                disable_fire = Mod.m_Setting.disable_fire,
                disable_postoffice = Mod.m_Setting.disable_postoffice,
                disable_garbage = Mod.m_Setting.disable_garbage,
                disable_depot = Mod.m_Setting.disable_depot,
                disable_hospital = Mod.m_Setting.disable_hospital,
                disable_park = Mod.m_Setting.disable_park,
                disable_transport = Mod.m_Setting.disable_transit,
                disable_airport = Mod.m_Setting.disable_airport,
                disable_admin = Mod.m_Setting.disable_admin,
                use_powerplant_employees_per_gw = Mod.m_Setting.powerplant_use_employees_per_gw,
                powerplant_employees_per_gw = Mod.m_Setting.powerplant_employees_per_gw,

            };
            this.Dependency = updateCityServicesJob.ScheduleParallel(m_UpdateCityServicesJobQuery, this.Dependency);
            m_EndFrameBarrier.AddJobHandleForProducer(this.Dependency);
        }
    }
}
