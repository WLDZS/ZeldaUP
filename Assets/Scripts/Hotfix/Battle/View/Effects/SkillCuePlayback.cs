using System;
using System.Collections.Generic;
using System.Linq;
using Zelda.Simulation.Skills;
using Zelda.Simulation.World;

/// <summary>表现去重不进入模拟快照；同一次技能重演不会重复发声。</summary>
internal readonly struct SkillCueId : IEquatable<SkillCueId>
{
    private readonly long source, execution, start, target;
    private readonly int module;
    private readonly SkillCueKind kind;
    private readonly string key;

    public SkillCueId(SkillCue cue)
    {
        source = cue.SourceActorId; execution = cue.ExecutionId; start = cue.StartFrame;
        target = cue.TargetActorId; module = cue.ModuleIndex; kind = cue.Kind; key = cue.Key;
    }

    public bool Equals(SkillCueId other) => source == other.source && execution == other.execution
        && start == other.start && target == other.target && module == other.module && kind == other.kind && key == other.key;
    public override bool Equals(object obj) => obj is SkillCueId other && Equals(other);
    public override int GetHashCode() => (source, execution, start, target, module, kind, key).GetHashCode();
}

/// <summary>复制确认提示，按显示游标消费；预测修正只取消失效实例，不清除已播身份。</summary>
internal sealed class SkillCuePlayback
{
    private sealed class Record
    {
        public SkillCue Cue;
        public bool Confirmed, Dispatched;
    }

    private readonly Func<long, IReadOnlyList<SkillCue>> readHistory;
    private readonly Func<long, ActorCueView> findView;
    private readonly Dictionary<SkillCueId, Record> records = new Dictionary<SkillCueId, Record>();
    private SimulationWorld world;
    private long scannedFrame, confirmedFrame, baseline;
    private bool restoring;

    public SkillCuePlayback(Func<long, IReadOnlyList<SkillCue>> readHistory, Func<long, ActorCueView> findView)
    { this.readHistory = readHistory; this.findView = findView; }

    public void BindWorld(SimulationWorld value)
    {
        records.Clear();
        world = value;
        baseline = scannedFrame = confirmedFrame = value?.Frame ?? 0;
        restoring = false;
    }

    public void Reset()
    {
        records.Clear();
        baseline = scannedFrame = Math.Max(baseline, Math.Max(scannedFrame, world?.Frame ?? 0));
        restoring = true;
    }

    public void RemoveActor(long actorId)
    {
        foreach (var entry in records.Where(pair => pair.Value.Cue.SourceActorId == actorId
            || pair.Value.Cue.TargetActorId == actorId).ToArray())
        {
            Cancel(entry.Key, entry.Value);
            records.Remove(entry.Key);
        }
    }

    public void RecordConfirmed(long frame)
    {
        if (restoring)
        {
            // 完整重同步建立新的表现基准，恢复前已经经过的预测区间不补播旧音。
            baseline = scannedFrame = Math.Max(frame, scannedFrame);
            confirmedFrame = frame;
            restoring = false;
            return;
        }
        if (frame <= confirmedFrame) return;
        confirmedFrame = frame;
        IReadOnlyList<SkillCue> cues = readHistory?.Invoke(frame);
        if (cues == null) return;
        var valid = new HashSet<SkillCueId>();
        foreach (SkillCue cue in cues)
        {
            if (cue.Kind == SkillCueKind.ProjectileImpact) continue;
            var id = new SkillCueId(cue);
            valid.Add(id);
            if (cue.Frame <= baseline) continue;
            if (records.TryGetValue(id, out Record record)) record.Confirmed = true;
            else records.Add(id, new Record { Cue = cue, Confirmed = true });
        }
        foreach (var entry in records)
            if (!entry.Value.Confirmed && entry.Value.Cue.Frame == frame && !valid.Contains(entry.Key))
                Cancel(entry.Key, entry.Value);
    }

    public void Reconcile()
    {
        if (world == null || restoring) return;
        foreach (var entry in records)
        {
            Record record = entry.Value;
            if (record.Confirmed || record.Cue.Frame <= confirmedFrame) continue;
            IReadOnlyList<SkillCue> corrected = readHistory?.Invoke(record.Cue.Frame);
            // 被回收的历史并不意味着预测事件被否定。
            if (corrected != null && !corrected.Any(cue => new SkillCueId(cue).Equals(entry.Key)))
                Cancel(entry.Key, record);
        }
        // 既有游标之前也可能因重演新增合法事件。
        ScanPrediction(confirmedFrame + 1, world.Frame);
    }

    public void Update()
    {
        if (world == null || restoring) return;
        ScanPrediction(scannedFrame + 1, world.Frame);
        scannedFrame = Math.Max(scannedFrame, world.Frame);
        foreach (var entry in records.ToArray())
        {
            Record record = entry.Value;
            ActorCueView view = findView(record.Cue.SourceActorId);
            if (view == null)
            {
                if (record.Cue.Frame <= confirmedFrame) records.Remove(entry.Key);
                continue;
            }
            long cursor = record.Cue.SourceActorId == world.LocalActorId ? world.Frame
                : view.Timeline?.ReferenceFrame ?? confirmedFrame;
            if (cursor < record.Cue.Frame) continue;
            if (!record.Dispatched)
            {
                view.Queue(record.Cue);
                record.Dispatched = true;
            }
            // 已确认并消费的帧不会再回滚，释放其去重记录。
            if (record.Cue.Frame <= confirmedFrame && record.Cue.Frame <= scannedFrame) records.Remove(entry.Key);
        }
    }

    private void ScanPrediction(long first, long last)
    {
        for (long frame = Math.Max(first, baseline + 1); frame <= last; frame++)
        {
            IReadOnlyList<SkillCue> cues = readHistory?.Invoke(frame);
            if (cues == null) continue;
            foreach (SkillCue cue in cues)
            {
                if (cue.SourceActorId != world.LocalActorId || cue.ConfirmedOnly) continue;
                var id = new SkillCueId(cue);
                if (!records.ContainsKey(id)) records.Add(id, new Record { Cue = cue });
            }
        }
    }

    private void Cancel(SkillCueId id, Record record)
    {
        findView(record.Cue.SourceActorId)?.Cancel(id);
        record.Dispatched = true;
    }
}
