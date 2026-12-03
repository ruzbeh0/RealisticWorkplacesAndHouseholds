#if RWH_ABC_DIAGNOSTICS
using System;
using System.Collections.Generic;
using Colossal.Serialization.Entities;
using Game;
using Game.Buildings;
using Game.Companies;
using Game.Prefabs;
using Game.Simulation;
using RealisticWorkplacesAndHouseholds.Components;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;

namespace RealisticWorkplacesAndHouseholds.Systems
{
    // No components, gameplay mutations or persistent save data. The whole file
    // is absent from ordinary builds; producer instrumentation uses the same flag.
    public struct ABCDiagnosticEvent
    {
        public Entity Target;
        public Entity Subject;
        public uint Frame;
        public int Source;
        public int Before;
        public int After;
        public bool Reset;
        public bool Tagged;
    }

    public readonly struct ABCDiagnosticWriter
    {
        [ReadOnly] public readonly NativeParallelHashMap<Entity, byte> Targets;
        public readonly NativeQueue<ABCDiagnosticEvent>.ParallelWriter Events;
        public readonly uint Frame;

        public ABCDiagnosticWriter(NativeParallelHashMap<Entity, byte> targets,
            NativeQueue<ABCDiagnosticEvent>.ParallelWriter events, uint frame)
        {
            Targets = targets;
            Events = events;
            Frame = frame;
        }

        // Source: 0 household direct write; 1 household skip;
        // 2 workplace provider direct write; 3 workplace property queued set;
        // 4 workplace skip; 5 workplace prefab queued set; 6 ABC compatibility
        // provider direct write. Frame is capture/scheduling, not playback.
        public void Record(Entity target, Entity subject, int source, int before,
            int after, bool reset, bool tagged)
        {
            if (!Targets.IsCreated || !Targets.ContainsKey(target))
                return;

            Events.Enqueue(new ABCDiagnosticEvent
            {
                Target = target,
                Subject = subject,
                Frame = Frame,
                Source = source,
                Before = before,
                After = after,
                Reset = reset,
                Tagged = tagged
            });
        }
    }

    public partial class ABCDiagnosticSystem : GameSystemBase
    {
        public const string DiagnosticVersion = "ABC-DIAG-20261014-1";
        private const int TargetLimit = 8192;
        private const int LogLineLimit = 20000;
        private const int BatchLineLimit = 64;
        private const int HeartbeatUpdates = 256;
        private NativeParallelHashMap<Entity, byte> m_Targets;
        private NativeQueue<ABCDiagnosticEvent> m_Events;
        private JobHandle m_Producers;
        private PrefabSystem m_PrefabSystem;
        private SimulationSystem m_SimulationSystem;
        private readonly Dictionary<TargetKey, TrackedTarget> m_Tracked = new();
        private readonly HashSet<ABCDiagnosticEvent> m_LoggedEvents = new(new EventComparer());
        private readonly HashSet<TargetKey> m_InvalidProxies = new();
        private int m_TargetCount;
        private int m_LogLines;
        private int m_BatchLines;
        private long m_BatchSuppressed;
        private long m_TotalSuppressed;
        private string m_Batch = "startup";
        private int m_CityLoads;
        private int m_UpdateCount;
        private long m_Scan;
        private long m_Drained;
        private long m_Repeated;
        private bool m_TargetLimitLogged;

        protected override void OnCreate()
        {
            base.OnCreate();
            BeginLogBatch("startup");
            m_Targets = new NativeParallelHashMap<Entity, byte>(TargetLimit, Allocator.Persistent);
            m_Events = new NativeQueue<ABCDiagnosticEvent>(Allocator.Persistent);
            m_PrefabSystem = World.GetOrCreateSystemManaged<PrefabSystem>();
            m_SimulationSystem = World.GetOrCreateSystemManaged<SimulationSystem>();
            Log($"startup assembly={typeof(Mod).Assembly.GetName().Version} " +
                $"targetLimit={TargetLimit} logLineLimit={LogLineLimit} batchLineLimit={BatchLineLimit} interval=256 " +
                "scope=UpdateHouseholdJob,UpdateWorkplaceJob,ABCCompatibilitySystem provider writes; no attribution for other writers; " +
                "direct and ECB-queued events differ; samples are NOT post-ECB proof; " +
                "producer frame is scheduling frame; parallel queue order is not a total write order; " +
                "identical events suppressed; queue fully drained after producer completion; " +
                "queue volume is not capped and diagnostics add synchronization/overhead");
            EndLogBatch();
        }

        public override int GetUpdateInterval(SystemUpdatePhase phase) => 256;

        public ABCDiagnosticWriter GetWriter() => new(m_Targets, m_Events.AsParallelWriter(), Frame);

        public void AddProducer(JobHandle handle)
        {
            m_Producers = JobHandle.CombineDependencies(m_Producers, handle);
        }

        public void Note(string message) => Log(message);

        public void CompleteProducers()
        {
            m_Producers.Complete();
            m_Producers = default;
            Dependency.Complete();
        }

        public void BeginABCScan(int entries)
        {
            BeginLogBatch("ABC-scan");
            // Attribute prior queued events to the prior request state, before
            // advancing the scan or accepting newly requested ABC values.
            CompleteProducers();
            DrainEvents();
            m_Scan++;
            if (m_Scan == 1)
                Log($"ABC-scan first entries={entries} cityLoad={m_CityLoads}");
        }

        public void ObserveABCEntry(Entity proxy, bool workplace, long requested, bool enabled)
        {
            // Complete before accessing native state on the main thread. This
            // also protects additions if this API is used outside BeginABCScan.
            CompleteProducers();
            DrainEvents();
            if (proxy == Entity.Null || !EntityManager.Exists(proxy) ||
                !EntityManager.HasComponent<PrefabRef>(proxy))
            {
                NoteInvalidProxy(proxy, workplace, requested, enabled, "missing proxy or PrefabRef");
                return;
            }

            Entity target = EntityManager.GetComponentData<PrefabRef>(proxy).m_Prefab;
            if (target == Entity.Null || !EntityManager.Exists(target))
            {
                NoteInvalidProxy(proxy, workplace, requested, enabled, "missing resolved target");
                return;
            }

            m_InvalidProxies.Remove(new TargetKey(proxy, workplace));

            if (!m_Targets.ContainsKey(target))
            {
                if (m_TargetCount >= TargetLimit)
                {
                    if (!m_TargetLimitLogged)
                    {
                        Log($"target limit reached ({TargetLimit}); additional targets omitted until next preload");
                        m_TargetLimitLogged = true;
                    }
                    return;
                }
                m_Targets.TryAdd(target, 0);
                m_TargetCount++;
            }

            TargetKey key = new(target, workplace);
            if (!m_Tracked.TryGetValue(key, out TrackedTarget tracked))
            {
                tracked = new TrackedTarget();
                m_Tracked.Add(key, tracked);
            }
            else if (tracked.Requested != requested || tracked.Enabled != enabled || tracked.Removed)
            {
                // A new ABC action opens a fresh dedup epoch. A previously seen
                // write/skip is relevant again after the requested state changes.
                m_LoggedEvents.Clear();
            }
            tracked.Proxy = proxy;
            tracked.Requested = requested;
            tracked.Enabled = enabled;
            tracked.Removed = false;
            tracked.SeenScan = m_Scan;
            Sample(key, tracked, enabled, "ABC-entry");
        }

        public void EndABCScan()
        {
            CompleteProducers();
            DrainEvents();
            foreach (var pair in m_Tracked)
            {
                if (pair.Value.SeenScan == m_Scan)
                    continue;
                pair.Value.Enabled = false;
                pair.Value.Removed = true;
                pair.Value.SeenScan = m_Scan;
                m_LoggedEvents.Clear();
                Sample(pair.Key, pair.Value, false, "ABC-entry-removed");
            }
            EndLogBatch();
        }

        private void NoteInvalidProxy(Entity proxy, bool workplace, long requested, bool enabled, string reason)
        {
            TargetKey key = new(proxy, workplace);
            if (m_LogLines < LogLineLimit && !m_InvalidProxies.Contains(key) &&
                Log($"ABC-entry-unresolved kind={(workplace ? "workplace" : "household")} " +
                    $"proxy={proxy} requested={requested} enabled={enabled} reason={reason}; target not tracked"))
                m_InvalidProxies.Add(key);
        }

        protected override void OnGamePreload(Purpose purpose, GameMode mode)
        {
            base.OnGamePreload(purpose, mode);
            BeginLogBatch("preload");
            CompleteProducers();
            DrainEvents();
            m_Targets.Clear();
            m_Tracked.Clear();
            m_LoggedEvents.Clear();
            m_InvalidProxies.Clear();
            m_TargetCount = 0;
            m_Scan = 0;
            m_UpdateCount = 0;
            m_Drained = 0;
            m_Repeated = 0;
            m_TargetLimitLogged = false;
            // Preserve the session log budget across city changes. Clearing at
            // loading-complete would discard traces from earlier load callbacks.
            Log($"preload cleared diagnostic city state purpose={purpose} mode={mode}");
            EndLogBatch();
        }

        protected override void OnGameLoadingComplete(Purpose purpose, GameMode mode)
        {
            base.OnGameLoadingComplete(purpose, mode);
            BeginLogBatch("city-load");
            m_CityLoads++;
            var settings = Mod.m_Setting;
            string officeSettings = settings == null ? "settings=unavailable" :
                $"office_sqm_per_worker={settings.office_sqm_per_worker} " +
                $"office_height_base={settings.office_height_base} " +
                $"office_non_usable_space={settings.office_non_usable_space} " +
                $"office_elevators_per_sqm={settings.office_elevators_per_sqm} " +
                $"commercial_avg_floor_height={settings.commercial_avg_floor_height} " +
                $"results_reduction={settings.results_reduction}";
            Log($"city-load count={m_CityLoads} purpose={purpose} mode={mode} {officeSettings}");
            EndLogBatch();
        }

        protected override void OnUpdate()
        {
            BeginLogBatch("update");
            CompleteProducers();
            DrainEvents();
            foreach (var pair in m_Tracked)
            {
                bool enabled = pair.Value.Enabled && pair.Value.SeenScan == m_Scan;
                // Also sample a disabled/removed entry until its last enabled
                // state or stale override tag has been observed to clear.
                if (enabled || !pair.Value.HasSnapshot || pair.Value.Last.Enabled || pair.Value.Last.Tagged ||
                    pair.Value.Last.Requested != pair.Value.Requested || pair.Value.Last.Removed != pair.Value.Removed)
                    Sample(pair.Key, pair.Value, enabled, "sample");
            }

            if (++m_UpdateCount % HeartbeatUpdates == 0)
                Log($"heartbeat scan={m_Scan} targets={m_TargetCount} " +
                    $"entries={m_Tracked.Count} drained={m_Drained} repeatedSuppressed={m_Repeated} " +
                    $"budgetSuppressed={m_TotalSuppressed} " +
                    $"cityLoad={m_CityLoads}; sample is NOT post-ECB proof");
            EndLogBatch();
        }

        private void DrainEvents()
        {
            // Callers must complete producers first. Always drain ALL entries,
            // including when the dedup/log budget has been exhausted.
            while (m_Events.TryDequeue(out ABCDiagnosticEvent item))
            {
                m_Drained++;
                if (m_LogLines >= LogLineLimit)
                    continue;
                if (m_LoggedEvents.Contains(item))
                {
                    m_Repeated++;
                    continue;
                }

                // Source 3 writes a BuildingPropertyData snapshot from the
                // workplace job, so its target belongs to the household key.
                bool requestWorkplace = item.Source >= 2 && item.Source != 3;
                bool subjectWorkplace = item.Source >= 2;
                m_Tracked.TryGetValue(new TargetKey(item.Target, requestWorkplace), out TrackedTarget tracked);
                string request = tracked == null ? "request=unavailable" :
                    $"lastRequested={tracked.Requested} enabled={tracked.Enabled && tracked.SeenScan == m_Scan} removed={tracked.Removed}";
                string subjectState = "subjectSample=missing";
                if (item.Subject != Entity.Null && EntityManager.Exists(item.Subject))
                {
                    bool processed = subjectWorkplace
                        ? EntityManager.HasComponent<RealisticWorkplaceData>(item.Subject)
                        : EntityManager.HasComponent<RealisticHouseholdData>(item.Subject);
                    subjectState = $"subjectSampleProcessed={processed}";
                    if (subjectWorkplace && EntityManager.HasComponent<WorkProvider>(item.Subject))
                        subjectState += $" subjectSampleWorkers={EntityManager.GetComponentData<WorkProvider>(item.Subject).m_MaxWorkers}";
                }
                if (Log($"event source={SourceName(item.Source)} scheduledFrame={item.Frame} " +
                    $"target={Identity(item.Target)} subject={item.Subject} before={item.Before} after={item.After} " +
                    $"reset={item.Reset} guardKind={(subjectWorkplace ? "workplace-either-target" : "household")} guardMatchedAtProducer={item.Tagged} {request} {subjectState}; " +
                    "subject sample is NOT post-ECB proof"))
                    m_LoggedEvents.Add(item);
            }
        }

        private void Sample(TargetKey key, TrackedTarget tracked, bool enabled, string phase)
        {
            var state = new TargetSnapshot
            {
                Requested = tracked.Requested,
                Enabled = enabled,
                Removed = tracked.Removed,
                Exists = EntityManager.Exists(key.Target)
            };
            if (state.Exists)
            {
                if (key.Workplace)
                {
                    state.Tagged = EntityManager.HasComponent<ABCWorkplaceOverride>(key.Target);
                    state.Processed = EntityManager.HasComponent<RealisticWorkplaceData>(key.Target);
                    state.HasValue = EntityManager.HasComponent<WorkplaceData>(key.Target);
                    if (state.HasValue)
                        state.Actual = EntityManager.GetComponentData<WorkplaceData>(key.Target).m_MaxWorkers;
                }
                else
                {
                    state.Tagged = EntityManager.HasComponent<ABCHouseholdOverride>(key.Target);
                    state.Processed = EntityManager.HasComponent<RealisticHouseholdData>(key.Target);
                    state.HasValue = EntityManager.HasComponent<BuildingPropertyData>(key.Target);
                    if (state.HasValue)
                        state.Actual = EntityManager.GetComponentData<BuildingPropertyData>(key.Target).m_ResidentialProperties;
                }
            }

            if (!tracked.HasSnapshot || !state.Equals(tracked.Last))
            {
                bool mismatch = enabled
                    ? !state.Exists || !state.Tagged || !state.HasValue || state.Actual != state.Requested
                    : state.Tagged;
                if (Log($"{phase} kind={(key.Workplace ? "workplace" : "household")} " +
                    $"target={Identity(key.Target)} proxy={tracked.Proxy} requested={state.Requested} " +
                    $"enabled={enabled} removed={state.Removed} exists={state.Exists} hasValue={state.HasValue} actual={state.Actual} " +
                    $"tagged={state.Tagged} targetProcessed={state.Processed} mismatch={mismatch} " +
                    $"scan={m_Scan}; snapshot only, NOT post-ECB proof"))
                {
                    // Retry a suppressed state change in a later batch. Printed
                    // states deduplicate, letting later targets get a turn.
                    tracked.Last = state;
                    tracked.HasSnapshot = true;
                }
            }
        }

        private uint Frame => m_SimulationSystem == null ? 0u : m_SimulationSystem.frameIndex;

        private string Identity(Entity entity)
        {
            try
            {
                if (entity != Entity.Null && EntityManager.Exists(entity) && m_PrefabSystem != null)
                    return $"{entity} '{m_PrefabSystem.GetPrefabName(entity)}'";
            }
            catch (Exception)
            {
                // Non-prefab subjects and disappearing prefabs may have no name.
            }
            return entity.ToString();
        }

        private void BeginLogBatch(string batch)
        {
            EndLogBatch();
            m_Batch = batch;
            m_BatchLines = 0;
            m_BatchSuppressed = 0;
        }

        private void EndLogBatch()
        {
            // Reserve one of the 64 lines for a suppression summary. Queue
            // dequeue is independent of this logging budget.
            if (m_BatchSuppressed > 0 && m_BatchLines < BatchLineLimit && m_LogLines < LogLineLimit)
                EmitLog($"batch-summary batch={m_Batch} suppressed={m_BatchSuppressed} " +
                    $"totalBudgetSuppressed={m_TotalSuppressed}; message budget does not limit queue draining; suppressed state samples retry later");
            m_BatchSuppressed = 0;
        }

        private bool Log(string message)
        {
            if (m_LogLines >= LogLineLimit)
                return false;
            if (m_BatchLines >= BatchLineLimit - 1)
            {
                m_BatchSuppressed++;
                m_TotalSuppressed++;
                return false;
            }
            EmitLog(message);
            return true;
        }

        private void EmitLog(string message)
        {
            m_LogLines++;
            m_BatchLines++;
            if (m_LogLines == LogLineLimit)
                message += "; session log limit reached; further diagnostic lines suppressed, queue still drained";
            // A prefab name or externally supplied note may contain newlines;
            // keep each budgeted diagnostic record to one actual log line.
            message = (message ?? string.Empty).Replace('\r', ' ').Replace('\n', ' ');
            Mod.log.Info($"[{DiagnosticVersion}] frame={Frame} {message}");
        }

        private static string SourceName(int source) => source switch
        {
            0 => "HouseholdWrite/direct",
            1 => "HouseholdSkip",
            2 => "WorkplaceProviderWrite/direct",
            3 => "WorkplacePropertyWrite/ECB-queued",
            4 => "WorkplaceSkip",
            5 => "WorkplacePrefabWrite/ECB-queued",
            6 => "ABCCompatibilityProviderWrite/direct",
            _ => $"unknown({source})"
        };

        protected override void OnDestroy()
        {
            BeginLogBatch("destroy");
            CompleteProducers();
            if (m_Events.IsCreated)
            {
                DrainEvents();
                m_Events.Dispose();
            }
            if (m_Targets.IsCreated)
                m_Targets.Dispose();
            m_Tracked.Clear();
            m_LoggedEvents.Clear();
            m_InvalidProxies.Clear();
            EndLogBatch();
            base.OnDestroy();
        }

        private readonly struct TargetKey : IEquatable<TargetKey>
        {
            public readonly Entity Target;
            public readonly bool Workplace;
            public TargetKey(Entity target, bool workplace) { Target = target; Workplace = workplace; }
            public bool Equals(TargetKey other) => Target == other.Target && Workplace == other.Workplace;
            public override bool Equals(object obj) => obj is TargetKey other && Equals(other);
            public override int GetHashCode() => unchecked(Target.GetHashCode() * 397 ^ Workplace.GetHashCode());
        }

        private sealed class TrackedTarget
        {
            public Entity Proxy;
            public long Requested;
            public bool Enabled;
            public bool Removed;
            public long SeenScan;
            public bool HasSnapshot;
            public TargetSnapshot Last;
        }

        private struct TargetSnapshot : IEquatable<TargetSnapshot>
        {
            public long Requested;
            public int Actual;
            public bool Enabled, Removed, Exists, Tagged, Processed, HasValue;
            public bool Equals(TargetSnapshot other) => Requested == other.Requested && Actual == other.Actual &&
                Enabled == other.Enabled && Removed == other.Removed && Exists == other.Exists && Tagged == other.Tagged &&
                Processed == other.Processed && HasValue == other.HasValue;
        }

        private sealed class EventComparer : IEqualityComparer<ABCDiagnosticEvent>
        {
            public bool Equals(ABCDiagnosticEvent a, ABCDiagnosticEvent b) =>
                a.Target == b.Target && a.Subject == b.Subject && a.Source == b.Source &&
                a.Before == b.Before && a.After == b.After && a.Reset == b.Reset && a.Tagged == b.Tagged;

            public int GetHashCode(ABCDiagnosticEvent value)
            {
                unchecked
                {
                    int hash = value.Target.GetHashCode();
                    hash = hash * 397 ^ value.Subject.GetHashCode();
                    hash = hash * 397 ^ value.Source;
                    hash = hash * 397 ^ value.Before;
                    hash = hash * 397 ^ value.After;
                    hash = hash * 397 ^ value.Reset.GetHashCode();
                    return hash * 397 ^ value.Tagged.GetHashCode();
                }
            }
        }
    }
}
#endif
