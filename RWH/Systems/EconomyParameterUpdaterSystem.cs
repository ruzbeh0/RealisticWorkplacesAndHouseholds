using Game;
using Game.Prefabs;
using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Entities;
using static Unity.Burst.Intrinsics.X86.Avx;
using Unity.Mathematics;

namespace RealisticWorkplacesAndHouseholds.Systems
{
    public partial class EconomyParameterUpdaterSystem : GameSystemBase
    {
        private EntityQuery _query;
        private struct ExponentOverride
        {
            public float Baseline;
            public float Applied;
        }
        private readonly Dictionary<Entity, ExponentOverride> _baseline = new();

        protected override void OnCreate()
        {
            base.OnCreate();
            _query = GetEntityQuery(new EntityQueryDesc()
            {
                All = new[] {
                    ComponentType.ReadWrite<EconomyParameterData>()
                }
            });

            RequireForUpdate(_query);
        }

        protected override void OnGamePreload(Colossal.Serialization.Entities.Purpose purpose, GameMode mode)
        {
            // Mode callbacks can reset this field before or after ours. Restore
            // only a value still owned by us, then recapture after the new load.
            using (var prefabs = _query.ToEntityArray(Allocator.Temp))
                foreach (var entity in prefabs)
                {
                    if (!_baseline.TryGetValue(entity, out var previous)) continue;
                    var data = EntityManager.GetComponentData<EconomyParameterData>(entity);
                    if (Math.Abs(data.m_ResidentialUpkeepLevelExponent - previous.Applied) > 0.00001f) continue;
                    data.m_ResidentialUpkeepLevelExponent = previous.Baseline;
                    EntityManager.SetComponentData(entity, data);
                }
            _baseline.Clear();
            base.OnGamePreload(purpose, mode);
        }

        protected override void OnUpdate()
        {
            using var prefabs = _query.ToEntityArray(Allocator.Temp);
            foreach (var e in prefabs)
            {
                var data = EntityManager.GetComponentData<EconomyParameterData>(e);
                if (!_baseline.TryGetValue(e, out var original) ||
                    Math.Abs(data.m_ResidentialUpkeepLevelExponent - original.Applied) > 0.00001f)
                {
                    original = new ExponentOverride { Baseline = data.m_ResidentialUpkeepLevelExponent };
                }

                // now write from the baseline every time (no compounding)
                int lv5 = Mod.m_Setting.residential_l5_reduction;
                data.m_ResidentialUpkeepLevelExponent = Mod.m_Setting.disable_high_level_less_apt
                    ? original.Baseline
                    : 1f + (original.Baseline - 1f) * (100 - lv5) / 100f;
                original.Applied = data.m_ResidentialUpkeepLevelExponent;
                _baseline[e] = original;

                float rentK = math.max(0.01f, (100 - Mod.m_Setting.rent_discount) / 100f);
                data.m_RentPriceBuildingZoneTypeBase.x = 0.5f * rentK;
                data.m_LandValueModifier.x = 0.35f * rentK;

                EntityManager.SetComponentData(e, data);
            }
        }

        public override int GetUpdateInterval(SystemUpdatePhase phase)
        {
            // One day (or month) in-game is '262144' ticks
            return 262144 / 8;
        }
    }
}
