using System.Numerics;
using System.Threading;
using JetBrains.Annotations;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Shared.Timing.Systems;

[ByRefEvent]
public readonly record struct ScheduledUpdateEvent<TComp>(TimeSpan ScheduledTime, MetaDataComponent Meta)
    where TComp : IComponent;

/// <summary>
/// Priority-queue scheduler that raises <see cref="ScheduledUpdateEvent{TComp}"/>
/// when an entity's scheduled game time arrives.
/// </summary>
public sealed partial class ScheduledUpdateSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;

    private const int OverflowBitIndex = 63;
    private const ulong OverflowBit = 1UL << OverflowBitIndex;

    private static int _nextQueueId;

    private EntityQuery<MetaDataComponent> _metaQuery;
    private ScheduledQueue?[] _queuesById = new ScheduledQueue?[8];
    private readonly List<ScheduledQueue> _queues = new();
    private readonly Dictionary<EntityUid, ulong> _trackedEntities = new();
    private Dictionary<EntityUid, int>? _overflowCounts;

    public override void Initialize()
    {
        base.Initialize();

        _metaQuery = GetEntityQuery<MetaDataComponent>();

        SubscribeLocalEvent<MetaDataComponent, EntityUnpausedEvent>(OnEntityUnpaused);
        SubscribeLocalEvent<EntityTerminatingEvent>(OnEntityTerminating);
    }

    [PublicAPI]
    public void Schedule<TComp>(EntityUid uid, TimeSpan wakeTime, MetaDataComponent? meta = null)
        where TComp : IComponent
    {
        if (!_metaQuery.Resolve(uid, ref meta, false) || meta.EntityLifeStage >= EntityLifeStage.Terminating)
            return;

        var queue = GetOrCreateQueue<TComp>();
        if (queue.Schedule(uid, wakeTime, meta, _timing.CurTime))
            TrackEntity(uid, queue.Id);
    }

    [PublicAPI]
    public bool Cancel<TComp>(EntityUid uid)
        where TComp : IComponent
    {
        if (_trackedEntities.Count == 0)
            return false;

        var queue = TryGetQueue<TComp>();
        if (queue == null || !queue.Cancel(uid))
            return false;

        UntrackEntity(uid, queue.Id);
        return true;
    }

    [PublicAPI]
    public bool IsScheduled<TComp>(EntityUid uid)
        where TComp : IComponent
    {
        return TryGetQueue<TComp>()?.Contains(uid) == true;
    }

    [PublicAPI]
    public bool TryGetScheduledTime<TComp>(EntityUid uid, out TimeSpan wakeTime)
        where TComp : IComponent
    {
        var queue = TryGetQueue<TComp>();
        if (queue != null)
            return queue.TryGetScheduledTime(uid, out wakeTime);

        wakeTime = default;
        return false;
    }

    public override void Update(float frameTime)
    {
        if (_queues.Count == 0)
            return;

        var curTime = _timing.CurTime;
        for (var i = 0; i < _queues.Count; i++)
            _queues[i].ProcessDue(curTime);
    }

    private void OnEntityUnpaused(Entity<MetaDataComponent> ent, ref EntityUnpausedEvent args)
    {
        if (_trackedEntities.Count == 0 || !_trackedEntities.TryGetValue(ent.Owner, out var mask))
            return;

        var curTime = _timing.CurTime;
        var lowMask = mask & ~OverflowBit;
        while (lowMask != 0)
        {
            var id = BitOperations.TrailingZeroCount(lowMask);
            lowMask &= lowMask - 1;
            _queuesById[id]?.OnEntityUnpaused(ent.Owner, args.PausedTime, curTime);
        }

        if ((mask & OverflowBit) != 0)
        {
            for (var i = OverflowBitIndex; i < _queuesById.Length; i++)
                _queuesById[i]?.OnEntityUnpaused(ent.Owner, args.PausedTime, curTime);
        }
    }

    private void OnEntityTerminating(ref EntityTerminatingEvent ev)
    {
        if (_trackedEntities.Count == 0)
            return;

        var uid = ev.Entity.Owner;
        if (!_trackedEntities.Remove(uid, out var mask))
            return;

        var lowMask = mask & ~OverflowBit;
        while (lowMask != 0)
        {
            var id = BitOperations.TrailingZeroCount(lowMask);
            lowMask &= lowMask - 1;
            _queuesById[id]?.RemoveWithoutUntrack(uid);
        }

        if ((mask & OverflowBit) != 0)
        {
            _overflowCounts?.Remove(uid);
            for (var i = OverflowBitIndex; i < _queuesById.Length; i++)
                _queuesById[i]?.RemoveWithoutUntrack(uid);
        }
    }

    private ScheduledQueue<TComp>? TryGetQueue<TComp>()
        where TComp : IComponent
    {
        var id = QueueSlot<TComp>.Id;
        return (uint)id < (uint)_queuesById.Length
            ? (ScheduledQueue<TComp>?)_queuesById[id]
            : null;
    }

    private ScheduledQueue<TComp> GetOrCreateQueue<TComp>()
        where TComp : IComponent
    {
        var id = QueueSlot<TComp>.Id;
        if ((uint)id >= (uint)_queuesById.Length)
        {
            var newSize = Math.Max(_queuesById.Length * 2, id + 1);
            Array.Resize(ref _queuesById, newSize);
        }

        if (_queuesById[id] is ScheduledQueue<TComp> existing)
            return existing;

        var queue = new ScheduledQueue<TComp>(this, EntityManager, id);
        _queuesById[id] = queue;
        _queues.Add(queue);
        return queue;
    }

    private void TrackEntity(EntityUid uid, int queueId)
    {
        var bit = queueId < OverflowBitIndex ? 1UL << queueId : OverflowBit;
        if (queueId >= OverflowBitIndex)
        {
            _overflowCounts ??= new Dictionary<EntityUid, int>();
            _overflowCounts[uid] = _overflowCounts.GetValueOrDefault(uid) + 1;
        }

        if (_trackedEntities.TryGetValue(uid, out var mask))
            _trackedEntities[uid] = mask | bit;
        else
            _trackedEntities[uid] = bit;
    }

    private void UntrackEntity(EntityUid uid, int queueId)
    {
        if (!_trackedEntities.TryGetValue(uid, out var mask))
            return;

        if (queueId < OverflowBitIndex)
        {
            mask &= ~(1UL << queueId);
        }
        else if (_overflowCounts != null && _overflowCounts.TryGetValue(uid, out var count))
        {
            if (count <= 1)
            {
                _overflowCounts.Remove(uid);
                mask &= ~OverflowBit;
            }
            else
            {
                _overflowCounts[uid] = count - 1;
                return;
            }
        }

        if (mask == 0)
            _trackedEntities.Remove(uid);
        else
            _trackedEntities[uid] = mask;
    }

    private static class QueueSlot<TComp>
        where TComp : IComponent
    {
        public static readonly int Id = Interlocked.Increment(ref _nextQueueId) - 1;
    }

    private readonly record struct QueueNode(TimeSpan WakeTime, EntityUid Uid, MetaDataComponent Meta, uint Version);

    private sealed class EarliestWakeComparer : IComparer<QueueNode>
    {
        public static readonly EarliestWakeComparer Instance = new();

        // Robust.Shared.Utility.PriorityQueue is a max-heap, so invert comparison for earliest WakeTime first.
        public int Compare(QueueNode x, QueueNode y) => y.WakeTime.CompareTo(x.WakeTime);
    }

    private abstract class ScheduledQueue
    {
        public readonly int Id;

        protected ScheduledQueue(int id)
        {
            Id = id;
        }

        public abstract bool Cancel(EntityUid uid);
        public abstract bool Contains(EntityUid uid);
        public abstract bool TryGetScheduledTime(EntityUid uid, out TimeSpan wakeTime);
        public abstract void RemoveWithoutUntrack(EntityUid uid);
        public abstract void OnEntityUnpaused(EntityUid uid, TimeSpan pausedTime, TimeSpan curTime);
        public abstract void ProcessDue(TimeSpan curTime);
    }

    private sealed class ScheduledQueue<TComp> : ScheduledQueue
        where TComp : IComponent
    {
        private readonly ScheduledUpdateSystem _owner;
        private readonly IEntityManager _entMan;
        private readonly Dictionary<EntityUid, Entry> _entries = new();
        private readonly PriorityQueue<QueueNode> _heap = new(EarliestWakeComparer.Instance);
        private readonly List<(EntityUid Uid, MetaDataComponent Meta, TimeSpan WakeTime)> _due = new();
        private readonly List<EntityUid> _scratchUids = new();
        private uint _nextVersion;

        private struct Entry
        {
            public MetaDataComponent Meta;
            public TimeSpan WakeTime;
            public TimeSpan ScheduledAt;
            public uint Version;
            public bool Queued;
        }

        public ScheduledQueue(ScheduledUpdateSystem owner, IEntityManager entMan, int id) : base(id)
        {
            _owner = owner;
            _entMan = entMan;
        }

        public bool Schedule(EntityUid uid, TimeSpan wakeTime, MetaDataComponent meta, TimeSpan curTime)
        {
            var isPaused = meta.EntityPaused;
            if (_entries.TryGetValue(uid, out var existing))
            {
                if (existing.WakeTime == wakeTime && (isPaused || existing.Queued))
                    return false;

                var version = ++_nextVersion;
                existing.Meta = meta;
                existing.WakeTime = wakeTime;
                existing.ScheduledAt = curTime;
                existing.Version = version;
                existing.Queued = !isPaused;
                _entries[uid] = existing;

                if (!isPaused)
                    _heap.Add(new QueueNode(wakeTime, uid, meta, version));

                CompactIfNeeded();
                return false;
            }

            var newVersion = ++_nextVersion;
            _entries[uid] = new Entry
            {
                Meta = meta,
                WakeTime = wakeTime,
                ScheduledAt = curTime,
                Version = newVersion,
                Queued = !isPaused,
            };

            if (!isPaused)
                _heap.Add(new QueueNode(wakeTime, uid, meta, newVersion));

            CompactIfNeeded();
            return true;
        }

        public override bool Cancel(EntityUid uid)
        {
            if (_entries.Count == 0 || !_entries.Remove(uid))
                return false;

            if (_entries.Count == 0 && _heap.Count > 64)
                _heap.Clear();

            return true;
        }

        public override bool Contains(EntityUid uid)
        {
            return _entries.Count > 0 && _entries.ContainsKey(uid);
        }

        public override bool TryGetScheduledTime(EntityUid uid, out TimeSpan wakeTime)
        {
            if (_entries.Count > 0 && _entries.TryGetValue(uid, out var entry))
            {
                wakeTime = entry.WakeTime;
                return true;
            }

            wakeTime = default;
            return false;
        }

        public override void RemoveWithoutUntrack(EntityUid uid)
        {
            if (_entries.Count > 0 && _entries.Remove(uid) && _entries.Count == 0 && _heap.Count > 64)
                _heap.Clear();
        }

        public override void OnEntityUnpaused(EntityUid uid, TimeSpan pausedTime, TimeSpan curTime)
        {
            if (!_entries.TryGetValue(uid, out var entry))
                return;

            // Skip entries already freshly scheduled during this unpause by an earlier EntityUnpausedEvent handler.
            if (entry.Queued && entry.ScheduledAt > curTime - pausedTime)
                return;

            if (entry.WakeTime > TimeSpan.Zero)
                entry.WakeTime += pausedTime;

            var version = ++_nextVersion;
            entry.ScheduledAt = curTime;
            entry.Version = version;
            entry.Queued = true;
            _entries[uid] = entry;

            _heap.Add(new QueueNode(entry.WakeTime, uid, entry.Meta, version));
            CompactIfNeeded();
        }

        public override void ProcessDue(TimeSpan curTime)
        {
            if (_entries.Count == 0 || _heap.Count == 0 || curTime < _heap.Peek().WakeTime)
                return;

            _due.Clear();

            while (_heap.Count > 0)
            {
                var top = _heap.Peek();
                if (curTime < top.WakeTime)
                    break;

                _heap.Take();

                var meta = top.Meta;
                if (meta.EntityLifeStage >= EntityLifeStage.Terminating)
                    continue;

                if (meta.EntityPaused)
                {
                    if (_entries.TryGetValue(top.Uid, out var pausedEntry) && pausedEntry.Version == top.Version)
                    {
                        pausedEntry.Queued = false;
                        _entries[top.Uid] = pausedEntry;
                    }
                    continue;
                }

                if (!_entries.TryGetValue(top.Uid, out var entry) || entry.Version != top.Version)
                    continue;

                _entries.Remove(top.Uid);
                _owner.UntrackEntity(top.Uid, Id);
                _due.Add((top.Uid, meta, top.WakeTime));
            }

            CompactIfNeeded();

            for (var i = 0; i < _due.Count; i++)
            {
                var (uid, meta, wakeTime) = _due[i];
                if (meta.EntityLifeStage >= EntityLifeStage.Terminating)
                    continue;

                if (_due.Count > 1 && _entries.ContainsKey(uid))
                    continue;

                if (meta.EntityPaused)
                {
                    if (Schedule(uid, wakeTime, meta, curTime))
                        _owner.TrackEntity(uid, Id);
                    continue;
                }

                var ev = new ScheduledUpdateEvent<TComp>(wakeTime, meta);
                _entMan.EventBus.RaiseLocalEvent(uid, ref ev);
            }
        }

        private void CompactIfNeeded()
        {
            if (_heap.Count > _entries.Count * 2 + 64)
                RebuildHeap();
        }

        private void RebuildHeap()
        {
            _heap.Clear();
            if (_entries.Count == 0)
                return;

            _scratchUids.Clear();
            foreach (var (uid, entry) in _entries)
            {
                if (entry.Meta.EntityLifeStage >= EntityLifeStage.Terminating)
                    _scratchUids.Add(uid);
            }

            for (var i = 0; i < _scratchUids.Count; i++)
            {
                if (_entries.Remove(_scratchUids[i]))
                    _owner.UntrackEntity(_scratchUids[i], Id);
            }

            _scratchUids.Clear();
            foreach (var (uid, entry) in _entries)
            {
                if (entry.Meta.EntityPaused)
                {
                    if (entry.Queued)
                        _scratchUids.Add(uid);
                    continue;
                }

                _heap.Add(new QueueNode(entry.WakeTime, uid, entry.Meta, entry.Version));
            }

            for (var i = 0; i < _scratchUids.Count; i++)
            {
                var uid = _scratchUids[i];
                if (_entries.TryGetValue(uid, out var entry))
                {
                    entry.Queued = false;
                    _entries[uid] = entry;
                }
            }
        }
    }
}
