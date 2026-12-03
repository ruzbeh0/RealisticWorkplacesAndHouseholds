using System.Collections;
namespace Game {
    public enum SystemUpdatePhase { GameSimulation }
    public enum GameMode { Game, Editor }
    public class GameSystemBase {
        public Unity.Entities.EntityManager EntityManager = new();
        protected virtual void OnCreate() { } protected virtual void OnUpdate() { }
        protected virtual void OnGamePreload(Colossal.Serialization.Entities.Purpose purpose, GameMode mode) { }
        public virtual int GetUpdateInterval(SystemUpdatePhase phase) => 1;
        protected Unity.Entities.EntityQuery GetEntityQuery(Unity.Entities.EntityQueryDesc description) => new(EntityManager);
        protected void RequireForUpdate(Unity.Entities.EntityQuery query) { }
    }
}
namespace Colossal.Serialization.Entities { public enum Purpose { LoadGame } }
namespace Unity.Entities {
    public readonly record struct Entity(int Id);
    public class EntityQueryDesc { public ComponentType[] All; }
    public struct ComponentType { public static ComponentType ReadWrite<T>() => new(); }
    public class EntityQuery(EntityManager manager) {
        public Unity.Collections.NativeArray<Entity> ToEntityArray(Unity.Collections.Allocator allocator) => new(manager.Data.Keys.ToArray());
    }
    public class EntityManager {
        public Dictionary<Entity, Game.Prefabs.EconomyParameterData> Data = new();
        public T GetComponentData<T>(Entity entity) => (T)(object)Data[entity];
        public void SetComponentData<T>(Entity entity, T data) => Data[entity] = (Game.Prefabs.EconomyParameterData)(object)data;
    }
}
namespace Unity.Collections {
    public enum Allocator { Temp }
    public class NativeArray<T>(T[] data) : IEnumerable<T>, IDisposable {
        public static int Live; private bool disposed;
        private readonly T[] values = Initialize(data);
        private static T[] Initialize(T[] source) { Live++; return source; }
        public IEnumerator<T> GetEnumerator() => ((IEnumerable<T>)values).GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
        public void Dispose() { if (!disposed) { disposed = true; Live--; } }
    }
}
namespace Unity.Burst.Intrinsics { public class X86 { public class Avx { } } }
namespace Unity.Mathematics {
    public struct float3 { public float x, y, z; }
    public static class math { public static float max(float a, float b) => Math.Max(a, b); }
}
namespace Game.Prefabs {
    public struct EconomyParameterData {
        public float m_ResidentialUpkeepLevelExponent, Unowned;
        public Unity.Mathematics.float3 m_RentPriceBuildingZoneTypeBase, m_LandValueModifier;
    }
}
namespace RealisticWorkplacesAndHouseholds {
    public class Setting { public bool disable_high_level_less_apt; public int residential_l5_reduction, rent_discount; }
    public static class Mod { public static Setting m_Setting; }
}
