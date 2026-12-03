using Game.Prefabs;
using RealisticWorkplacesAndHouseholds;
using Unity.Entities;

int checks = 0;
void Check(bool condition, string message) { if (!condition) throw new Exception(message); checks++; }
void Near(float actual, float expected, string message) => Check(Math.Abs(actual - expected) < 0.00001f, message);
var first = new Entity(1); var second = new Entity(2);
var system = new Probe();
system.EntityManager.Data[first] = new EconomyParameterData { m_ResidentialUpkeepLevelExponent = 1.5f, Unowned = 73,
    m_RentPriceBuildingZoneTypeBase = new() { y = 91 }, m_LandValueModifier = new() { z = 42 } };
Mod.m_Setting = new Setting { residential_l5_reduction = 20 };
system.Create(); system.Tick();
Near(system.EntityManager.Data[first].m_ResidentialUpkeepLevelExponent, 1.4f, "Enabled reduction uses original exponent");
system.Tick();
Near(system.EntityManager.Data[first].m_ResidentialUpkeepLevelExponent, 1.4f, "Repeated updates do not compound");
Mod.m_Setting.residential_l5_reduction = 50; system.Tick();
Near(system.EntityManager.Data[first].m_ResidentialUpkeepLevelExponent, 1.25f, "A changed reduction still uses original baseline");
Mod.m_Setting.disable_high_level_less_apt = true; system.Tick();
Near(system.EntityManager.Data[first].m_ResidentialUpkeepLevelExponent, 1.5f, "Disabling restores original exponent");
for (int i = 0; i < 64; i++) { Mod.m_Setting.disable_high_level_less_apt = i % 2 == 1; system.Tick(); }
Near(system.EntityManager.Data[first].m_ResidentialUpkeepLevelExponent, 1.5f, "Repeated toggles remain reversible");
system.EntityManager.Data[second] = new EconomyParameterData { m_ResidentialUpkeepLevelExponent = 2f };
Mod.m_Setting.disable_high_level_less_apt = false; system.Tick();
Near(system.EntityManager.Data[second].m_ResidentialUpkeepLevelExponent, 1.5f, "New prefabs capture their own baseline");
Mod.m_Setting.disable_high_level_less_apt = true; Mod.m_Setting.rent_discount = 50; system.Tick();
Near(system.EntityManager.Data[first].m_ResidentialUpkeepLevelExponent, 1.5f, "First prefab restores independently");
Near(system.EntityManager.Data[second].m_ResidentialUpkeepLevelExponent, 2f, "Second prefab restores independently");
var data = system.EntityManager.Data[first];
Near(data.m_RentPriceBuildingZoneTypeBase.x, .25f, "Rent option still applies when exponent feature disabled");
Near(data.m_LandValueModifier.x, .175f, "Owned land-value adjustment remains active");
Check(data.Unowned == 73 && data.m_RentPriceBuildingZoneTypeBase.y == 91 && data.m_LandValueModifier.z == 42,
    "Unowned economy fields are preserved");
Mod.m_Setting.disable_high_level_less_apt = false; Mod.m_Setting.residential_l5_reduction = 20; system.Tick();
data = system.EntityManager.Data[first]; data.Unowned = 99; system.EntityManager.Data[first] = data;
system.Preload();
Near(system.EntityManager.Data[first].m_ResidentialUpkeepLevelExponent, 1.5f, "Preload restores an override still owned by RWH");
Check(system.EntityManager.Data[first].Unowned == 99, "Preload preserves other writers' fields");
data = system.EntityManager.Data[first]; data.m_ResidentialUpkeepLevelExponent = 2.2f; system.EntityManager.Data[first] = data;
system.Tick();
Near(system.EntityManager.Data[first].m_ResidentialUpkeepLevelExponent, 1.96f, "New mode baseline is captured after preload");
data = system.EntityManager.Data[first]; data.m_ResidentialUpkeepLevelExponent = 3f; system.EntityManager.Data[first] = data;
system.Preload();
Near(system.EntityManager.Data[first].m_ResidentialUpkeepLevelExponent, 3f, "An earlier native mode reset is not overwritten by cleanup");
system.Tick();
Near(system.EntityManager.Data[first].m_ResidentialUpkeepLevelExponent, 2.6f, "Earlier mode reset becomes the next baseline");
Mod.m_Setting.disable_high_level_less_apt = true; system.Tick();
Near(system.EntityManager.Data[first].m_ResidentialUpkeepLevelExponent, 3f, "Disabling after mode change restores the new baseline");
data = system.EntityManager.Data[first]; data.m_ResidentialUpkeepLevelExponent = 4f; system.EntityManager.Data[first] = data;
system.Tick();
Near(system.EntityManager.Data[first].m_ResidentialUpkeepLevelExponent, 4f, "A live external write rebases the disabled option");
Mod.m_Setting.disable_high_level_less_apt = false; system.Tick();
Near(system.EntityManager.Data[first].m_ResidentialUpkeepLevelExponent, 3.4f, "Re-enabling uses the external baseline");
Mod.m_Setting.disable_high_level_less_apt = true; system.Tick();
Near(system.EntityManager.Data[first].m_ResidentialUpkeepLevelExponent, 4f, "Disabling remains reversible after external rebasing");
Check(Unity.Collections.NativeArray<Entity>.Live == 0, "Temporary query snapshots are disposed on completion");
Console.WriteLine($"PASS: {checks} production economy toggle/baseline/field-ownership regressions with managed ECS doubles; no Unity world.");
class Probe : RealisticWorkplacesAndHouseholds.Systems.EconomyParameterUpdaterSystem {
    public void Create() => base.OnCreate(); public void Tick() => base.OnUpdate();
    public void Preload() => base.OnGamePreload(Colossal.Serialization.Entities.Purpose.LoadGame, Game.GameMode.Game);
}
