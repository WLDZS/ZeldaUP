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
public sealed class ActorCueView : ActorView, IResettableActorView, IDisposable
{
    [Serializable]
    public struct CueVariantBinding
    {
        public string EquipmentKey;
        public string CueKey;
        public string VariantKey;
        public float MinPlanarSpeed;
        public float MaxPlanarSpeed;
    }

    [SerializeField] private CueLibrary library;
    [SerializeField] private CueSocketBinding[] sockets = Array.Empty<CueSocketBinding>();
    [SerializeField] private CueVariantBinding[] variants = Array.Empty<CueVariantBinding>();
    public CueLibrary Library => library;

    private CueBinding FindBinding(string key)
    {
        string equipmentKey = Timeline != null ? Timeline.Current.WeaponKey : Actor?.Components.Get<WeaponComp>()?.Equipped?.Key;
        var velocity = Timeline != null ? Timeline.Current.Velocity : default;
        if (Timeline == null && Actor?.Components.Get<PlayerMoveComp>() is PlayerMoveComp movement)
            velocity = new Vector3(movement.Velocity.X.ToFloat(), 0f, movement.Velocity.Z.ToFloat());
        float speedSquared = velocity.x * velocity.x + velocity.z * velocity.z;
        foreach (var variant in variants)
        {
            if (variant.EquipmentKey != equipmentKey || variant.CueKey != key) continue;
            if (speedSquared < variant.MinPlanarSpeed * variant.MinPlanarSpeed
                || (variant.MaxPlanarSpeed > 0f && speedSquared >= variant.MaxPlanarSpeed * variant.MaxPlanarSpeed)) continue;
            key = variant.VariantKey;
            break;
        }
        return library == null ? null : library.Find(key);
    }

    private readonly CuePlayer player = new CuePlayer();
    private readonly Dictionary<SkillCueId, SkillCue> pending = new Dictionary<SkillCueId, SkillCue>();
    private readonly Dictionary<SkillCueId, CuePlayer.Playback> oneShots = new Dictionary<SkillCueId, CuePlayer.Playback>();
    private readonly Dictionary<int, (CuePlayer.Playback Playback, int EndTick)> loops
        = new Dictionary<int, (CuePlayer.Playback, int)>();
    private readonly HashSet<int> desiredLoops = new HashSet<int>();
    private readonly List<CuePlayer.Playback> finishingLoops = new List<CuePlayer.Playback>();
    private Func<long, ActorCueView> findView;
    private SkillComp skill, displayedSkill;
    private PlayerAnimView animationView;
    private byte[] displayedSnapshot;
    private long loopExecution, loopStart;
    private string loopSkillKey;
    private long loopFrame;
    private int loopElapsed;
    private int loopDuration;
    internal long ConfirmedFrame { private get; set; }

    public void Configure(CueLibrary value, CueSocketBinding[] bindings)
    {
        ResetPresentation();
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

    internal void PlayLocal(string key, SkillCueKind kind)
    {
        if (string.IsNullOrEmpty(key)) return;
        CueBinding binding = FindBinding(key);
        player.Play(binding, kind, ResolveSocket(binding?.Socket), ResolveSocket, null, null);
    }

    public override void Init(ActorBase actor)
    {
        animationView = GetComponent<PlayerAnimView>();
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
        foreach (var entry in pending)
        {
            SkillCue cue = entry.Value;
            CueBinding binding = FindBinding(cue.Key);
            Transform anchor = ResolveSocket(binding?.Socket);
            ActorCueView owner = this;
            Vector3? hitPosition = null, hitNormal = null;
            if (cue.TargetActorId != 0)
            {
                ActorCueView target = findView?.Invoke(cue.TargetActorId);
                if (target == null) continue;
                owner = target;
                // 保留查询时的参考朝向；同 Tick 受击转身不能将接触点翻到身体另一侧。
                anchor = cue.HasContact && binding != null && binding.PositionSource == CuePositionSource.Socket
                    ? target.ResolveSocket(binding.Socket) : target.transform;
                hitPosition = target.transform.position;
                if (cue.HasContact)
                {
                    var reference = cue.ReferenceRotation;
                    var rotation = new Quaternion(reference.X.ToFloat(), reference.Y.ToFloat(),
                        reference.Z.ToFloat(), reference.W.ToFloat());
                    hitPosition += rotation * new Vector3(cue.LocalPoint.X.ToFloat(), cue.LocalPoint.Y.ToFloat(), cue.LocalPoint.Z.ToFloat());
                    hitNormal = rotation * new Vector3(cue.LocalNormal.X.ToFloat(), cue.LocalNormal.Y.ToFloat(), cue.LocalNormal.Z.ToFloat());
                }
            }
            CuePlayer.Playback playback = player.Play(binding, cue.Kind, anchor, owner.ResolveSocket, hitPosition, hitNormal);
            if (playback != null) oneShots.Add(entry.Key, playback);
        }
        pending.Clear();
        ReconcileLoops();
        player.Update();
        finishingLoops.RemoveAll(playback => playback.IsFinished);
        foreach (SkillCueId id in oneShots.Where(pair => pair.Value.IsFinished).Select(pair => pair.Key).ToArray())
            oneShots.Remove(id);
    }

    private void ReconcileLoops()
    {
        Skill current = ReadDisplayedSkill();
        long cursor = Timeline?.ReferenceFrame ?? Actor.World.Frame;
        if (current == null || current.ExecutionId != loopExecution || current.StartFrame != loopStart
            || current.Config.Key != loopSkillKey)
        {
            int elapsed = loopElapsed + (int)Math.Max(0, cursor - loopFrame);
            if (elapsed < loopDuration)
            {
                foreach (CuePlayer.Playback tail in finishingLoops) tail.Stop();
                finishingLoops.Clear();
                StopLoops(-1);
            }
            else StopLoops(elapsed);
            loopExecution = current?.ExecutionId ?? 0;
            loopStart = current?.StartFrame ?? 0;
            loopSkillKey = current?.Config.Key;
        }
        desiredLoops.Clear();
        if (current != null && library != null)
            for (int i = 0; i < current.Config.Modules.Count; i++)
                if (current.Config.Modules[i] is CueModuleConfig cue && cue.Loop
                    && current.ElapsedTicks > cue.StartTick && (current.ElapsedTicks < cue.EndTick
                        || (current.Config.WaitForGrounded && current.ElapsedTicks == current.Config.DurationTicks
                            && cue.EndTick == current.Config.DurationTicks))
                    && (!cue.ConfirmedOnly || current.StartFrame + cue.StartTick <= ConfirmedFrame))
                {
                    desiredLoops.Add(i);
                    if (loops.ContainsKey(i)) continue;
                    CueBinding binding = FindBinding(cue.CueKey);
                    CuePlayer.Playback playback = player.Play(binding, cue.Kind, ResolveSocket(binding?.Socket),
                        ResolveSocket, null, null, true);
                    if (playback != null) loops.Add(i, (playback, cue.EndTick));
                }
        // 使用动画播放器实际提交的相位，远端、预测与回滚不再靠显示帧积累刀光历史。
        foreach (var loop in loops)
        {
            var cue = (CueModuleConfig)current.Config.Modules[loop.Key];
            CueBinding binding = FindBinding(cue.CueKey);
            if (binding?.SwordBlur == null || animationView == null) continue;
            var animation = binding.SwordBlur.Find(animationView.SkillAnimationKey);
            if (animation != null)
                loop.Value.Playback.SetTrailAnimation(animation, animationView.SkillAnimationPhase,
                    ResolveSocket(binding.TrailBaseSocket));
        }
        foreach (int index in loops.Keys.Where(index => !desiredLoops.Contains(index)).ToArray())
        {
            if (current != null && current.ElapsedTicks >= loops[index].EndTick) FinishLoop(loops[index].Playback);
            else loops[index].Playback.Stop();
            loops.Remove(index);
        }
        loopFrame = cursor;
        loopElapsed = current?.ElapsedTicks ?? 0;
        loopDuration = current?.Config.DurationTicks ?? 0;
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

    private void StopLoops(int elapsed)
    {
        foreach (var loop in loops.Values)
            if (elapsed >= loop.EndTick) FinishLoop(loop.Playback);
            else loop.Playback.Stop();
        loops.Clear();
    }

    private void FinishLoop(CuePlayer.Playback playback)
    {
        playback.Finish();
        finishingLoops.Add(playback);
    }

    public void ResetPresentation()
    {
        pending.Clear();
        oneShots.Clear();
        loops.Clear();
        finishingLoops.Clear();
        player.Dispose();
        loopExecution = loopStart = 0;
        loopSkillKey = null;
        loopFrame = loopElapsed = 0;
        loopDuration = 0;
        displayedSnapshot = null;
    }

    public void Dispose()
    {
        ResetPresentation();
        skill = displayedSkill = null;
        findView = null;
    }

    private void OnDestroy() => Dispose();
}
