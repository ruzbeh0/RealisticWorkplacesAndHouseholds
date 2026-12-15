using Colossal.IO.AssetDatabase;
using Colossal.Logging;
using Colossal.PSI.Environment;
using Game;
using Game.Modding;
using Game.SceneFlow;
using Game.Settings;
using Game.Simulation;
using HarmonyLib;
using RealisticWorkplacesAndHouseholds.Jobs;
using RealisticWorkplacesAndHouseholds.Systems;
using System.IO;
using System.Linq;
using Unity.Entities;

namespace RealisticWorkplacesAndHouseholds
{
    public class Mod : IMod
    {
        public static ILog log = LogManager.GetLogger($"{nameof(RealisticWorkplacesAndHouseholds)}.{nameof(Mod)}").SetShowsErrorsInUI(false);
        public static Setting m_Setting;
        public static readonly string harmonyID = "RWH";

        // Mods Settings Folder
        public static string SettingsFolder = Path.Combine(EnvPath.kUserDataPath, "ModsSettings", nameof(RealisticWorkplacesAndHouseholds));
        readonly public static int kComponentVersion = 1;
        public static string DataFolder = Path.Combine(EnvPath.kUserDataPath, "ModsData", "RWH");


        public void OnLoad(UpdateSystem updateSystem)
        {
            log.Info(nameof(OnLoad));
#if RWH_ABC_DIAGNOSTICS
            World.DefaultGameObjectInjectionWorld.GetOrCreateSystemManaged<ABCDiagnosticSystem>();
            updateSystem.UpdateAfter<ABCDiagnosticSystem>(SystemUpdatePhase.GameSimulation);
#endif

            if (GameManager.instance.modManager.TryGetExecutableAsset(this, out var asset))
                log.Info($"Current mod asset at {asset.path}");

            if (!Directory.Exists(SettingsFolder))
            {
                Directory.CreateDirectory(SettingsFolder);
            }

            if (!Directory.Exists(DataFolder))
            {
                Directory.CreateDirectory(DataFolder);
            }

            m_Setting = new Setting(this);
            m_Setting.RegisterInOptionsUI();
            GameManager.instance.localizationManager.AddSource("en-US", new LocaleEN(m_Setting));
            GameManager.instance.localizationManager.AddSource("pt-BR", new LocalePT(m_Setting));


            AssetDatabase.global.LoadSettings(nameof(RealisticWorkplacesAndHouseholds), m_Setting, new Setting(this));

            m_Setting.TryLoadAssetPackFactorsFromCsv();
#if RWH_ABC_DIAGNOSTICS
            log.Info($"[ABC-DIAG] Settings loaded: office_sqm_per_worker={m_Setting.office_sqm_per_worker}, reduction={m_Setting.results_reduction}; settings key={nameof(RealisticWorkplacesAndHouseholds)}; asset-pack CSV={Path.Combine(DataFolder, "asset_pack_factors.csv")}");
#endif

            //Harmony
            var harmony = new Harmony(harmonyID);
            //Harmony.DEBUG = true;
            harmony.PatchAll(typeof(Mod).Assembly);
            var patchedMethods = harmony.GetPatchedMethods().ToArray();
            log.Info($"Plugin {harmonyID} made patches! Patched methods: " + patchedMethods);
            foreach (var patchedMethod in patchedMethods)
            {
                log.Info($"Patched method: {patchedMethod.Module.Name}:{patchedMethod.Name}");
            }

            bool urbanInequalityMod = false;
            foreach (var modInfo in GameManager.instance.modManager)
            {
                if (modInfo.asset.name.Equals("UrbanInequality"))
                {
                    Mod.log.Info($"Urban Inequality Mod is present");
                    urbanInequalityMod = true;
                }
            }

            bool plopTheGrowablesMod = false;
            foreach (var modInfo in GameManager.instance.modManager)
            {
                if (modInfo.asset.name.Equals("PlopTheGrowables"))
                {
                    Mod.log.Info($"Plop The Growables Mod is present");
                    plopTheGrowablesMod = true;
                }
            }

            if (!urbanInequalityMod && !plopTheGrowablesMod)
            {               World.DefaultGameObjectInjectionWorld.GetOrCreateSystemManaged<Game.Simulation.BuildingUpkeepSystem>().Enabled = false;
                updateSystem.UpdateAt<RealisticWorkplacesAndHouseholds.Systems.RWHBuildingUpkeepSystem>(SystemUpdatePhase.GameSimulation);
            }

            // Disable original systems
            World.DefaultGameObjectInjectionWorld.GetOrCreateSystemManaged<Game.Simulation.BudgetApplySystem>().Enabled = false;
            World.DefaultGameObjectInjectionWorld.GetOrCreateSystemManaged<Game.Simulation.HouseholdSpawnSystem>().Enabled = false;

            updateSystem.UpdateBefore<ABCCompatibilitySystem>(SystemUpdatePhase.GameSimulation);
            updateSystem.UpdateBefore<ABCCompatibilitySystem, HouseholdUpdateSystem>(SystemUpdatePhase.GameSimulation);
            updateSystem.UpdateBefore<ABCCompatibilitySystem, WorkplaceUpdateSystem>(SystemUpdatePhase.GameSimulation);
            updateSystem.UpdateBefore<ABCCompatibilitySystem, CityServicesWorkplaceUpdateSystem>(SystemUpdatePhase.GameSimulation);
            updateSystem.UpdateBefore<ABCCompatibilitySystem, CityServicesWorkproviderUpdateSystem>(SystemUpdatePhase.GameSimulation);

            if (!Mod.m_Setting.disable_households_calculations)
            {
                //updateSystem.UpdateBefore<HouseholdUpdateSystem>(SystemUpdatePhase.PrefabUpdate);
                updateSystem.UpdateBefore<HouseholdUpdateSystem>(SystemUpdatePhase.GameSimulation);
                updateSystem.UpdateAfter<CheckBuildingsSystem>(SystemUpdatePhase.GameSimulation);
                //World.DefaultGameObjectInjectionWorld.GetOrCreateSystemManaged<Game.Simulation.ZoneSpawnSystem>().Enabled = false;
            } 
            updateSystem.UpdateAfter<NoisePollutionParameterUpdaterSystem>(SystemUpdatePhase.PrefabUpdate);
            updateSystem.UpdateBefore<NoisePollutionParameterUpdaterSystem>(SystemUpdatePhase.PrefabReferences);
            updateSystem.UpdateAfter<ConsumptionDataUpdaterSystem>(SystemUpdatePhase.PrefabUpdate);
            updateSystem.UpdateBefore<ConsumptionDataUpdaterSystem>(SystemUpdatePhase.PrefabReferences);
            updateSystem.UpdateAfter<UsableFootprintBuildSystem>(SystemUpdatePhase.PrefabUpdate);
            updateSystem.UpdateAfter<SignatureUnlockRequirementScalerSystem, Game.Prefabs.BuildingInitializeSystem>(SystemUpdatePhase.PrefabUpdate);
            updateSystem.UpdateAt<RWHBudgetApplySystem>(SystemUpdatePhase.GameSimulation);

            if (!Mod.m_Setting.disable_workplace_calculations)
            {
                updateSystem.UpdateAt<StorageWorkplacePrefabSeederSystem>(SystemUpdatePhase.PrefabUpdate);
                //updateSystem.UpdateAt<EnsureWarehouseWorkProviderSystem>(SystemUpdatePhase.GameSimulation);
                updateSystem.UpdateBefore<WarehouseUpdateSystem>(SystemUpdatePhase.GameSimulation);
                updateSystem.UpdateBefore<WarehouseUpdateSystem, Game.Simulation.WorkProviderSystem>(SystemUpdatePhase.GameSimulation);
                updateSystem.UpdateBefore<WarehouseUpdateSystem, WorkplaceUpdateSystem>(SystemUpdatePhase.GameSimulation);
                updateSystem.UpdateBefore<WorkplaceUpdateSystem, Game.Simulation.WorkProviderSystem>(SystemUpdatePhase.GameSimulation);
                updateSystem.UpdateAfter<RestoreWorkplaceCapacitySystem>(SystemUpdatePhase.GameSimulation);
            }
            
            if(!Mod.m_Setting.disable_cityservices_calculations)
            {
                updateSystem.UpdateBefore<CityServicesWorkplaceUpdateSystem>(SystemUpdatePhase.GameSimulation);
                updateSystem.UpdateBefore<CityServicesWorkproviderUpdateSystem>(SystemUpdatePhase.GameSimulation);
            }
            
            //updateSystem.UpdateAt<ResetHouseholdsSystem>(SystemUpdatePhase.GameSimulation);
            updateSystem.UpdateAt<ResidentialVacancySystem>(SystemUpdatePhase.GameSimulation);
            updateSystem.UpdateAt<RWHHouseholdSpawnSystem>(SystemUpdatePhase.GameSimulation);
            updateSystem.UpdateAt<EconomyParameterUpdaterSystem>(SystemUpdatePhase.GameSimulation);
            //updateSystem.UpdateAt<RealisticWorkplacesAndHouseholds.Systems.RWHRentAdjustSystem>(SystemUpdatePhase.GameSimulation);
            //updateSystem.UpdateAfter<WarehouseDebugSystem>(SystemUpdatePhase.GameSimulation);

            // Data Export System
            updateSystem.UpdateAt<BuildingDataExportSystem>(SystemUpdatePhase.MainLoop);
        }

        public void OnDispose()
        {
#if RWH_ABC_DIAGNOSTICS
            if (m_Setting != null)
                log.Info($"[ABC-DIAG] Session-end settings: office_sqm_per_worker={m_Setting.office_sqm_per_worker}, reduction={m_Setting.results_reduction}");
#endif
            log.Info(nameof(OnDispose));
        }
    }
}
