using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using Zelda.Simulation.Actors;
using Zelda.Simulation.Components;
using Zelda.Simulation.Configs;
using Zelda.Simulation.Skills;

/// <summary>将技能提示绑定到当前模型的挂点，在动画求值后播放。</summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(200)]
public sealed class ActorCueView : ActorView, IDisposable
{
    [SerializeField] private CueLibrary library;
    [SerializeField] private CueSocketBinding[] sockets = Array.Empty<CueSocketBinding>();
    public CueLibrary Library => library;

    private readonly CuePlayer player = new CuePlayer();
    private readonly Dictionary<SkillCueId, SkillCue> pending = new Dictionary<SkillCueId, SkillCue>();
    private readonly Dictionary<SkillCueId, CuePlayer.Playback> oneShots = new Dictionary<SkillCueId, CuePlayer.Playback>();
    private readonly Dictionary<int, CuePlayer.Playback> loops = new Dictionary<int, CuePlayer.Playback>();
    private readonly HashSet<int> desiredLoops = new HashSet<int>();
    private Func<long, ActorCueView> findView;
    private SkillComp skill, displayedSkill;
    private byte[] displayedSnapshot;
    private long loopExecution, loopStart;
    private string loopSkillKey;
    internal long ConfirmedFrame { private get; set; }

    public void Configure(CueLibrary value, CueSocketBinding[] bindings)
    {
        ResetPlayback();
        library = value;
        sockets = bindings ?? Array.Empty<CueSocketBinding>();
    }

    public Transform ResolveSocket(string key)
    {
        foreach (CueSocketBinding socket in sockets)
            if (!string.IsNullOrEmpty(key) && socket.Key == key && socket.Transform != null) return socket.Transform;
        return transform;
    }

    internal void Bind(Func<long, ActorCueView> findView) => this.findView = findView;

    public override void Init(ActorBase actor)
    {
        skill = actor.Components.Get<SkillComp>();
        displayedSkill = null;
        displayedSnapshot = null;
        if (skill != null)
        {
            displayedSkill = new SkillComp();
            displayedSkill.ApplyConfig(new CompConfig { SkillGraphKey = skill.StateMachine?.Config.Key });
            displayedSkill.Init(actor);
        }
        base.Init(actor);
    }

    internal void Queue(SkillCue cue) => pending[new SkillCueId(cue)] = cue;

    internal void Cancel(SkillCueId id)
    {
        pending.Remove(id);
        if (oneShots.TryGetValue(id, out CuePlayer.Playback playback)) playback.Stop();
        oneShots.Remove(id);
    }

    private void LateUpdate()
    {
        if (Actor == null) return;
        player.Update();
        foreach (var entry in pending)
        {
            SkillCue cue = entry.Value;
            CueBinding binding = library == null ? null : library.Find(cue.Key);
            Transform anchor = ResolveSocket(binding?.Socket);
            if (cue.TargetActorId != 0)
            {
                ActorCueView target = findView?.Invoke(cue.TargetActorId);
                if (target == null) continue;
                // 当前提示没有精确接触点，使用目标配置的 Body 挂点。
                anchor = target.ResolveSocket(string.IsNullOrEmpty(binding?.Socket) ? "Body" : binding.Socket);
            }
            CuePlayer.Playback playback = player.Play(binding, cue.Kind, anchor);
            if (playback != null) oneShots.Add(entry.Key, playback);
        }
        pending.Clear();
        foreach (SkillCueId id in oneShots.Where(pair => pair.Value.IsFinished).Select(pair => pair.Key).ToArray())
            oneShots.Remove(id);
        ReconcileLoops();
    }

    private void ReconcileLoops()
    {
        Skill current = ReadDisplayedSkill();
        if (current == null || current.ExecutionId != loopExecution || current.StartFrame != loopStart
            || current.Config.Key != loopSkillKey)
        {
            StopLoops();
            loopExecution = current?.ExecutionId ?? 0;
            loopStart = current?.StartFrame ?? 0;
            loopSkillKey = current?.Config.Key;
        }
        desiredLoops.Clear();
        long cursor = Timeline?.ReferenceFrame ?? Actor.World.Frame;
        if (current != null && library != null)
            for (int i = 0; i < current.Config.Modules.Count; i++)
                if (current.Config.Modules[i] is CueModuleConfig cue && cue.Loop
                    && current.ElapsedTicks > cue.StartTick && current.ElapsedTicks < cue.EndTick
                    && (!cue.ConfirmedOnly || cursor - current.ElapsedTicks + 1 + cue.StartTick <= ConfirmedFrame))
                {
                    desiredLoops.Add(i);
                    if (loops.ContainsKey(i)) continue;
                    CueBinding binding = library.Find(cue.CueKey);
                    CuePlayer.Playback playback = player.Play(binding, cue.Kind, ResolveSocket(binding?.Socket), true);
                    if (playback != null) loops.Add(i, playback);
                }
        foreach (int index in loops.Keys.Where(index => !desiredLoops.Contains(index)).ToArray())
        {
            loops[index].Stop();
            loops.Remove(index);
        }
    }

    private Skill ReadDisplayedSkill()
    {
        if (Timeline == null)
            return Actor.Id == Actor.World.LocalActorId ? skill?.CurrentSkill as Skill : null;
        byte[] snapshot = Timeline.Current.SkillSnapshot;
        if (snapshot == null || displayedSkill == null) return null;
        if (!ReferenceEquals(snapshot, displayedSnapshot))
        {
            using (var stream = new MemoryStream(snapshot, false))
            using (var reader = new BinaryReader(stream)) displayedSkill.ReadSnapshot(reader);
            displayedSnapshot = snapshot;
        }
        return displayedSkill.CurrentSkill as Skill;
    }

    private void StopLoops()
    {
        foreach (CuePlayer.Playback playback in loops.Values) playback.Stop();
        loops.Clear();
    }

    internal void ResetPlayback()
    {
        pending.Clear();
        oneShots.Clear();
        loops.Clear();
        player.Dispose();
        loopExecution = loopStart = 0;
        loopSkillKey = null;
        displayedSnapshot = null;
    }

    public void Dispose()
    {
        ResetPlayback();
        skill = displayedSkill = null;
        findView = null;
    }

    private void OnDestroy() => Dispose();
}
