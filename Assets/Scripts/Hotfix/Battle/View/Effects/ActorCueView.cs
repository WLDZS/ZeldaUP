using System;
using System.Collections.Generic;
using UnityEngine;
using Zelda.Core;
using Zelda.Simulation.Battle;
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
    internal ActorViewTimeline SupplyTimeline { private get; set; }
    private CuePlayer.Playback supplyAudio;
    private (long ItemId, long StartFrame) supplyIdentity;

    private CueBinding FindBinding(string key)
    {
        string equipmentKey = Timeline != null ? Timeline.Current.Data.WeaponKey : Actor?.Components.Get<WeaponComp>()?.EquippedItem?.Config.Key;
        var velocity = Timeline != null ? Timeline.Current.Velocity : default;
        if (Timeline == null && Actor?.Components.Get<PlayerMoveComp>() is PlayerMoveComp movement)
            velocity = new Vector3(movement.Velocity.X.ToFloat(), 0f, movement.Velocity.Z.ToFloat());
        CueBinding binding = ResolveBinding(key, equipmentKey, velocity.x * velocity.x + velocity.z * velocity.z);
        return binding != null && binding.LocalOnly && (Actor == null || Actor.Id != Actor.World.LocalActorId)
            ? null : binding;
    }

    public CueBinding ResolveBinding(string key, string equipmentKey, float planarSpeedSquared)
    {
        foreach (var variant in variants)
        {
            if (variant.EquipmentKey != equipmentKey || variant.CueKey != key) continue;
            if (planarSpeedSquared < variant.MinPlanarSpeed * variant.MinPlanarSpeed
                || (variant.MaxPlanarSpeed > 0f && planarSpeedSquared >= variant.MaxPlanarSpeed * variant.MaxPlanarSpeed)) continue;
            key = variant.VariantKey;
            break;
        }
        return library == null ? null : library.Find(key);
    }

    private readonly CuePlayer player = new CuePlayer();
    private readonly Dictionary<SkillCueId, SkillCue> pending = new Dictionary<SkillCueId, SkillCue>();
    private readonly Dictionary<SkillCueId, (CuePlayer.Playback Playback, long StartFrame, long EndFrame)> oneShots
        = new Dictionary<SkillCueId, (CuePlayer.Playback, long, long)>();
    private readonly Dictionary<int, (CuePlayer.Playback Playback, CueBinding Binding)> windows
        = new Dictionary<int, (CuePlayer.Playback, CueBinding)>();
    private readonly HashSet<int> desiredWindows = new HashSet<int>();
    private readonly List<int> inactiveWindows = new List<int>();
    private readonly List<SkillCueId> finishedOneShots = new List<SkillCueId>();
    private ActorViews views;
    private SkillComp skill;
    private PlayerAnimView animationView;
    private long windowExecution, windowStart;
    private string windowSkillKey;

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

    internal void Bind(ActorViews value) => views = value;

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
        base.Init(actor);
    }

    internal void Queue(SkillCue cue) => pending[new SkillCueId(cue)] = cue;

    internal void Cancel(SkillCueId id)
    {
        pending.Remove(id);
        if (oneShots.TryGetValue(id, out var record)) record.Playback.Stop();
        oneShots.Remove(id);
    }

    private void LateUpdate()
    {
        if (Actor == null) return;
        long cursor = Timeline?.ReferenceFrame ?? Actor.World.Frame;
        foreach (var entry in pending)
        {
            SkillCue cue = entry.Value;
            bool boundedAudio = cue.Kind == SkillCueKind.Audio && cue.PlaybackWindowTicks > 0;
            long endFrame = boundedAudio ? cue.Frame + cue.PlaybackWindowTicks : 0;
            if (boundedAudio && cursor >= endFrame) continue;
            CueBinding binding = FindBinding(cue.Key);
            Transform anchor = ResolveSocket(binding?.Socket);
            ActorCueView owner = this;
            Vector3? hitPosition = null, hitNormal = null;
            if (cue.TargetActorId != 0)
            {
                ActorCueView target = views?.FindCueView(cue.TargetActorId);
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
            CuePlayer.Playback playback = player.Play(binding, cue.Kind, anchor, owner.ResolveSocket, hitPosition, hitNormal,
                cue.Loop, startAudio: !boundedAudio);
            if (playback != null) oneShots.Add(entry.Key, (playback, cue.Frame, endFrame));
        }
        pending.Clear();
        foreach (var record in oneShots.Values)
        {
            if (record.EndFrame == 0) continue;
            if (cursor >= record.EndFrame) record.Playback.Stop();
            else record.Playback.SampleAudioWindow((cursor - record.StartFrame) / (float)RootProc.FixedTickRate);
        }
        ReconcileWindows();
        UpdateSupplyAudio();
        player.Update();
        finishedOneShots.Clear();
        foreach (var entry in oneShots)
            if (entry.Value.Playback.IsFinished) finishedOneShots.Add(entry.Key);
        foreach (SkillCueId id in finishedOneShots) oneShots.Remove(id);
    }

    private void UpdateSupplyAudio()
    {
        var timeline = SupplyTimeline;
        if (views == null || timeline == null || !(Actor.Root is ClientRoot root))
        {
            StopSupplyAudio();
            return;
        }

        var snapshot = root.Client.ConfirmedSnapshot;
        var use = timeline.ActiveSupply;
        CueBinding binding = null;
        if (snapshot != null && use.ItemId != 0 && use.StartFrame > views.ConfirmedBaseline
            && snapshot.Match.Phase != BattleMatchPhase.Finished && snapshot.Match.Phase != BattleMatchPhase.Cancelled)
            binding = views.BattleCueLibrary?.Find(timeline.Current.Data.SupplyKind == SupplyKind.Health ? "supply.meat" : "supply.stamina");
        if (binding == null || (binding.LocalOnly && Actor.Id != Actor.World.LocalActorId))
        {
            StopSupplyAudio();
            return;
        }

        if (supplyIdentity != (use.ItemId, use.StartFrame))
        {
            StopSupplyAudio();
            supplyIdentity = (use.ItemId, use.StartFrame);
            supplyAudio = player.Play(binding, SkillCueKind.Audio, transform, null, null, null, startAudio: false);
        }
        supplyAudio?.SampleAudioWindow((float)((timeline.PlaybackFrame - use.StartFrame) / snapshot.TickRate));
    }

    private void StopSupplyAudio()
    {
        supplyAudio?.Stop();
        supplyAudio = null;
        supplyIdentity = default;
    }

    private void ReconcileWindows()
    {
        Skill current = ReadDisplayedSkill();
        if (current == null || current.ExecutionId != windowExecution || current.StartFrame != windowStart
            || current.Config.Key != windowSkillKey)
        {
            foreach (var window in windows.Values) window.Playback.Stop();
            windows.Clear();
            windowExecution = current?.ExecutionId ?? 0;
            windowStart = current?.StartFrame ?? 0;
            windowSkillKey = current?.Config.Key;
        }
        desiredWindows.Clear();
        if (current != null && library != null)
        {
            int displayTick = current.Config.WaitForGrounded && current.ElapsedTicks == current.Config.DurationTicks
                ? current.ElapsedTicks : Math.Max(0, current.ElapsedTicks - 1);
            for (int i = 0; i < current.Config.Modules.Count; i++)
            {
                if (!(current.Config.Modules[i] is CueModuleConfig cue) || cue.Kind != SkillCueKind.Vfx) continue;
                bool active = current.ElapsedTicks > 0 && displayTick >= cue.StartTick && displayTick < cue.EndTick;
                if (!active || (cue.ConfirmedOnly && current.StartFrame + cue.StartTick > (views?.ConfirmedFrame ?? 0))) continue;
                desiredWindows.Add(i);
                if (!windows.TryGetValue(i, out var window))
                {
                    CueBinding binding = FindBinding(cue.CueKey);
                    // 构造刀光的随机外观不推进游戏与音效使用的随机序列。
                    var random = UnityEngine.Random.state;
                    CuePlayer.Playback playback;
                    try
                    {
                        playback = player.Play(binding, cue.Kind, ResolveSocket(binding?.Socket),
                            ResolveSocket, null, null, cue.Loop);
                    }
                    finally { UnityEngine.Random.state = random; }
                    if (playback == null) continue;
                    window = (playback, binding);
                    windows.Add(i, window);
                }
                SampleVfxWindow(current, cue, window.Binding, window.Playback, displayTick);
            }
        }
        inactiveWindows.Clear();
        foreach (int index in windows.Keys)
            if (!desiredWindows.Contains(index)) inactiveWindows.Add(index);
        foreach (int index in inactiveWindows)
        {
            windows[index].Playback.Stop();
            windows.Remove(index);
        }
    }

    private void SampleVfxWindow(Skill current, CueModuleConfig cue, CueBinding binding,
        CuePlayer.Playback playback, int displayTick)
    {
        int duration = cue.EndTick - cue.StartTick;
        bool ribbon = !string.IsNullOrEmpty(binding.TrailStartSocket) && !string.IsNullOrEmpty(binding.TrailEndSocket);
        int emissionTicks = ribbon ? binding.TrailEmissionTicks(duration) : duration;
        if (ribbon && binding.SwordBlur != null && animationView != null)
        {
            var animation = binding.SwordBlur.Find(animationView.SkillAnimationKey);
            if (animation != null)
            {
                float phase = animationView.SkillAnimationPhase;
                int emissionEnd = cue.StartTick + emissionTicks;
                if (displayTick >= emissionEnd)
                {
                    foreach (ISkillModule module in current.Modules)
                    {
                        if (!(module is AnimationModule track) || track.Config.AnimationKey != animationView.SkillAnimationKey)
                            continue;
                        int localTick = Math.Max(0, emissionEnd - 1 - track.Config.StartTick);
                        if (track.Config.LoopTicks > 0) localTick %= track.Config.LoopTicks;
                        phase = (float)localTick / (track.Config.EndTick - track.Config.StartTick);
                        break;
                    }
                }
                playback.SetWindowTrailAnimation(animation, phase, ResolveSocket(binding.TrailBaseSocket));
            }
        }
        float elapsed = (ribbon ? displayTick - cue.StartTick : current.ElapsedTicks - cue.StartTick) / (float)RootProc.FixedTickRate;
        playback.SampleWindow(elapsed, emissionTicks / (float)RootProc.FixedTickRate);
    }

    private Skill ReadDisplayedSkill() => Timeline != null ? Timeline.ReadSkill(Actor, Timeline.Current)
        : Actor.Id == Actor.World.LocalActorId ? skill?.CurrentSkill : null;

    public void ResetPresentation()
    {
        pending.Clear();
        oneShots.Clear();
        windows.Clear();
        desiredWindows.Clear();
        StopSupplyAudio();
        player.Dispose();
        windowExecution = windowStart = 0;
        windowSkillKey = null;
    }

    public void Dispose()
    {
        ResetPresentation();
        skill = null;
        views = null;
    }

    private void OnDisable() => StopSupplyAudio();
    private void OnDestroy() => Dispose();
}
