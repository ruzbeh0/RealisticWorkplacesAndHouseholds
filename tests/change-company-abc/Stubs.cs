// Managed doubles for the production ABC instance writer. No native ECS/Burst emulation.
using Unity.Entities;
namespace UnityEngine.Scripting { public class PreserveAttribute : Attribute { } }
namespace Unity.Collections
{
    public enum Allocator { Temp }
    public readonly struct NativeArray<T>(T[] values) : IDisposable
    { public int Length => values.Length; public T this[int i] => values[i]; public void Dispose() { } }
}
namespace Colossal.Serialization.Entities
{
    public enum Purpose { LoadGame }
    public interface ISerializable { }
    public interface IWriter { void Write(int value); void Write(float value); }
    public interface IReader { void Read(out int value); void Read(out float value); }
}
namespace Colossal.Entities { }
namespace Unity.Entities
{
    public interface IComponentData { }
    public interface IQueryTypeParameter { }
    public readonly record struct Entity(int Index, int Version = 1) { public static Entity Null => default; }
    public readonly record struct ComponentType(Type Type)
    {
        public static ComponentType ReadOnly<T>() => new(typeof(T));
        public static ComponentType ReadOnly(Type type) => new(type);
        public static ComponentType ReadWrite<T>() => new(typeof(T));
        public static ComponentType Exclude<T>() => new(typeof(T));
    }
    public sealed class EntityQueryDesc { public ComponentType[] All = [], None = []; }
    public sealed class EntityQuery(EntityManager manager, EntityQueryDesc description)
    {
        public Unity.Collections.NativeArray<Entity> ToEntityArray(Unity.Collections.Allocator allocator) => new(
            manager.Data.Keys.Where(entity => description.All.All(c => manager.HasComponent(entity, c)) &&
                description.None.All(c => !manager.HasComponent(entity, c))).ToArray());
    }
    public sealed class DynamicBuffer<T> { }
    public sealed class EntityManager
    {
        private int next;
        public readonly Dictionary<Entity, Dictionary<Type, object>> Data = [];
        public Entity Create() { Entity entity = new(++next); Data.Add(entity, []); return entity; }
        public bool Exists(Entity entity) => Data.ContainsKey(entity);
        public bool HasComponent<T>(Entity entity) => HasComponent(entity, new(typeof(T)));
        public bool HasComponent(Entity entity, ComponentType type) => Data.TryGetValue(entity, out var data) && data.ContainsKey(type.Type);
        public void AddComponent<T>(Entity entity) => Data[entity].Add(typeof(T), default(T));
        public void SetComponentData<T>(Entity entity, T value) => Data[entity][typeof(T)] = value;
        public T GetComponentData<T>(Entity entity) => (T)Data[entity][typeof(T)];
        public bool TryGetComponent<T>(Entity entity, out T value)
        { bool found = HasComponent<T>(entity); value = found ? GetComponentData<T>(entity) : default; return found; }
        public void RemoveComponent<T>(Entity entity) => Data[entity].Remove(typeof(T));
        public bool HasBuffer<T>(Entity entity) => false;
        public DynamicBuffer<T> GetBuffer<T>(Entity entity, bool readOnly) => throw new NotSupportedException();
    }
    public sealed class World
    { public T GetOrCreateSystemManaged<T>() where T : new() => new(); }
}
namespace Game
{
    public enum GameMode { Game }
    public enum SystemUpdatePhase { GameSimulation }
    public abstract class GameSystemBase
    {
        public EntityManager EntityManager = new();
        public World World = new();
        protected virtual void OnCreate() { }
        protected virtual void OnGameLoadingComplete(Colossal.Serialization.Entities.Purpose purpose, GameMode mode) { }
        protected abstract void OnUpdate();
        public virtual int GetUpdateInterval(SystemUpdatePhase phase) => 1;
        protected EntityQuery GetEntityQuery(EntityQueryDesc desc) => new(EntityManager, desc);
        public void CreateForTest() => OnCreate();
    }
}
namespace Game.Common { public struct Deleted { } public struct Updated { } }
namespace Game.Tools { public struct Temp { } }
namespace Game.City { public sealed class CitySystem { public Entity City; } }
namespace Game.Simulation { }
namespace Game.Prefabs { public struct PrefabRef { public Entity m_Prefab; } }
namespace Game.Buildings { public struct PropertyRenter { public Entity m_Property; } }
namespace Game.Companies
{
    public struct WorkProvider { public int m_MaxWorkers; public short m_EfficiencyCooldown; }
}
namespace Colossal.IO.AssetDatabase
{ public sealed class ExecutableAsset { public string name; public System.Reflection.Assembly assembly; } }
namespace Game.Modding
{
    public sealed class ModManager : List<ModManager.ModInfo>
    {
        public sealed class ModInfo
        {
            public enum State { Unknown, Loaded, Disposed, GeneralError }
            public State state;
            public Colossal.IO.AssetDatabase.ExecutableAsset asset;
        }
    }
}
namespace Game.SceneFlow
{
    public sealed class GameManager
    { public static GameManager instance; public Game.Modding.ModManager modManager; }
}
namespace RealisticWorkplacesAndHouseholds
{
    public static class Mod { public static Logger log = new(); }
    public sealed class Logger { public void Info(string value) { } public void Warn(string value) { } }
}
