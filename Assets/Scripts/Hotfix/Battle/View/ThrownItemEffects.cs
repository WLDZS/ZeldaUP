using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Zelda.Core;
using Zelda.Simulation.Battle;
using Zelda.Simulation.Configs;
using Zelda.Simulation.Items;
using Zelda.Simulation.Math;
using Zelda.Simulation.Skills;
using Zelda.Simulation.Snapshots;

internal sealed class ThrownItemEffects
{
    // OneShotCreateSmoke的原资源/原指令：中心请求后，按这10个方向做距离6的候选查询。
    private const int SmokeCandidateCount = 10;
    private const float SmokeCandidateDistance = 6f;
    private const float SmokeAngularStep = 3.8832221031188965f;
    private const int ProjectileHandoffTicks = 6;
    private const float ExplosionFlashDuration = .19f;
    private readonly struct ProjectileSample
    {
        public readonly long Frame;
        public readonly Vector3 Position;
        public readonly bool IsSmoke;
        public ProjectileSample(long frame, Vector3 position, bool isSmoke)
        { Frame = frame; Position = position; IsSmoke = isSmoke; }
    }

    private struct SmokeVisual
    {
        public GameObject Cloud;
        public bool BurstPending;
        public long StartFrame, EndFrame;
        public float Age, Radius;
        public ParticleSystem[] Particles;
        public OriginalItemEffectClock[] Clocks;
    }

    private sealed class ProjectileVisual
    {
        public GameObject Root, Model;
        public long ItemId, SourceActorId, SpawnFrame;
        public long ConfirmedEndFrame = long.MaxValue;
        public long LastConfirmedFrame = -1;
        public bool Confirmed => LastConfirmedFrame >= 0;
        public bool ExplodeOnEnd, IsSmoke;
        public (long SourceActorId, long SpawnFrame, double StartFrame, Vector3 Offset) Handoff;
        public bool SuppressHandoff;
        public readonly List<ProjectileSample> Samples = new List<ProjectileSample>();
        public Vector3 Position;
        public SmokeVisual Smoke;
    }

    private readonly ClientRoot root;
    private readonly Transform parent;
    private readonly GameObject smokeCloudPrefab, explosionPrefab;
    private readonly CueLibrary cueLibrary;
    private readonly Dictionary<long, ProjectileVisual> visuals = new();
    private readonly List<long> removed = new();
    private readonly HashSet<long> predictedProjectiles = new();
    private readonly List<(Vector3 Center, float Radius)> activeSmoke = new();
    private readonly List<(GameObject Instance, float Until, Light Flash, float StartedAt, float FlashIntensity)> explosions = new();
    private readonly CuePlayer cuePlayer = new();
    private long confirmedFrame = -1;
    private double finishedAt = -1;

    public IReadOnlyList<(Vector3 Center, float Radius)> ActiveSmoke => activeSmoke;

    public ThrownItemEffects(ClientRoot root, Transform parent, GameObject smokeCloudPrefab, GameObject explosionPrefab, CueLibrary cueLibrary)
    {
        this.root = root;
        this.parent = parent;
        this.smokeCloudPrefab = smokeCloudPrefab;
        this.explosionPrefab = explosionPrefab;
        this.cueLibrary = cueLibrary;
    }

    public void RecordConfirmed(WorldSnapshot snapshot)
    {
        if (snapshot.Frame <= confirmedFrame || root.World == null) return;
        bool finished = snapshot.Match.Phase == BattleMatchPhase.Finished;
        bool cancelled = snapshot.Match.Phase == BattleMatchPhase.Cancelled;
        ThrownItemState[] states = ReadProjectiles(snapshot, root.World.Items);
        try
        {
            if (!finished && !cancelled)
                foreach (ThrownItemState state in states)
                {
                    if (!visuals.TryGetValue(state.Item.Id, out ProjectileVisual visual))
                    {
                        visual = CreateProjectile(state);
                        visual.SuppressHandoff = confirmedFrame < 0;
                        visuals.Add(state.Item.Id, visual);
                    }
                    RecordProjectile(visual, state, snapshot);
                }
        }
        finally
        {
            foreach (ThrownItemState state in states) state.Item.Dispose();
        }
        if (finished && finishedAt < 0)
        {
            finishedAt = Time.unscaledTimeAsDouble;
            if (confirmedFrame >= 0) RecordTerminalImpacts(snapshot.Frame);
        }
        foreach (var visual in visuals.Values)
        {
            if (finished && visual.IsSmoke) visual.ConfirmedEndFrame = visual.Smoke.EndFrame;
            else if (visual.Confirmed && visual.LastConfirmedFrame != snapshot.Frame && visual.ConfirmedEndFrame == long.MaxValue)
                // 无碰撞结果的飞行寿命结束仅消失，不能由“已移除”推断爆炸。
                visual.ConfirmedEndFrame = snapshot.Frame;
        }
        if (cancelled) ClearExplosions();
        confirmedFrame = snapshot.Frame;
    }

    private static ThrownItemState[] ReadProjectiles(WorldSnapshot snapshot, ItemLibrary library)
    {
        if (snapshot.ItemActions.Length == 0) return Array.Empty<ThrownItemState>();
        using (var stream = new MemoryStream(snapshot.ItemActions, false))
        using (var reader = new BinaryReader(stream))
        {
            ThrownItemState[] states = ItemActionSystem.ReadProjectiles(reader, library);
            if (stream.Position == stream.Length) return states;
            foreach (ThrownItemState state in states) state.Item.Dispose();
            throw new InvalidDataException("确认投掷物快照长度不匹配。");
        }
    }

    private ProjectileVisual CreateProjectile(ThrownItemState state)
    {
        ProjectileVisual visual = CreateVisual(state.Item.Id, state.SourceActorId, state.SpawnFrame);
        try
        {
            if (!string.IsNullOrEmpty(state.Config.PrefabKey))
            {
                visual.Model = UnityEngine.Object.Instantiate(root.Prefabs.Get(state.Config.PrefabKey), visual.Root.transform);
                visual.Model.SetActive(false);
            }
            return visual;
        }
        catch
        {
            DestroyObject(visual.Root);
            throw;
        }
    }

    private ProjectileVisual CreateVisual(long itemId, long sourceActorId, long spawnFrame)
    {
        var go = new GameObject("Thrown Item " + itemId);
        go.transform.SetParent(parent, false);
        return new ProjectileVisual { Root = go, ItemId = itemId, SourceActorId = sourceActorId, SpawnFrame = spawnFrame };
    }

    private void RecordTerminalImpacts(long frame)
    {
        var cues = root.Client.GetPresentationCues(frame);
        if (cues == null) return;
        // 终局会清空投掷物。这里消费确认帧的撞击提示，沿用原有表现对象及清理逻辑。
        foreach (SkillCue cue in cues)
        {
            if (cue.Kind != SkillCueKind.ProjectileImpact) continue;
            if (!visuals.TryGetValue(cue.ExecutionId, out var visual))
            {
                visual = CreateVisual(cue.ExecutionId, cue.SourceActorId, cue.StartFrame);
                visuals.Add(cue.ExecutionId, visual);
            }
            visual.LastConfirmedFrame = frame;
            visual.Position = ToVector(cue.WorldPoint);
            if (cue.Key == "bomb.explosion")
            {
                visual.ConfirmedEndFrame = frame;
                visual.ExplodeOnEnd = true;
            }
            else
            {
                visual.IsSmoke = visual.Smoke.BurstPending = true;
                visual.Smoke.StartFrame = frame;
                visual.Smoke.EndFrame = frame + cue.PlaybackWindowTicks;
            }
        }
    }

    private void RecordProjectile(ProjectileVisual visual, ThrownItemState state, WorldSnapshot snapshot)
    {
        visual.LastConfirmedFrame = snapshot.Frame;
        bool resolvedBomb = state.Config.Kind == ThrowableKind.Bomb && state.ResolveFrame > 0;
        visual.ConfirmedEndFrame = resolvedBomb ? state.ResolveFrame : long.MaxValue;
        // 只有确认快照保留的实际碰撞帧允许爆炸；首份基准/重同步不补播旧事件。
        visual.ExplodeOnEnd |= resolvedBomb && state.ResolveFrame == snapshot.Frame && confirmedFrame >= 0;
        visual.SourceActorId = state.SourceActorId;
        visual.SpawnFrame = state.SpawnFrame;
        visual.Position = ToVector(state.Position);
        visual.Samples.Add(new ProjectileSample(snapshot.Frame, visual.Position, state.IsSmoke));
        if (visual.Samples.Count > RootProc.FixedTickRate) visual.Samples.RemoveAt(0);
        // 只登记确认的烟状态；远端到达同一碰撞游标后才创建云和播放爆音。
        if (state.IsSmoke && !visual.IsSmoke && confirmedFrame >= 0) visual.Smoke.BurstPending = true;
        visual.IsSmoke = state.IsSmoke;
        if (state.IsSmoke)
        {
            visual.Smoke.StartFrame = state.ResolveFrame;
            visual.Smoke.EndFrame = state.EffectEndFrame;
            visual.Smoke.Radius = state.Config.Radius.ToFloat();
        }
    }

    private void UpdateProjectileModels(WorldSnapshot snapshot)
    {
        if (root.World == null || snapshot == null) return;
        bool finished = snapshot.Match.Phase == BattleMatchPhase.Finished;
        bool cancelled = snapshot.Match.Phase == BattleMatchPhase.Cancelled;
        predictedProjectiles.Clear();
        // 本地身体直接显示预测头，离手模型使用同一份只读状态；不持有/改写预测 Item。
        if (!finished && !cancelled)
            foreach (ThrownItemState state in root.World.ItemActions.Projectiles)
            {
                if (state.SourceActorId != root.World.LocalActorId) continue;
                long id = state.Item.Id;
                if (state.Config.Kind == ThrowableKind.Bomb && state.ResolveFrame > 0)
                {
                    // 本地预测碰撞只藏飞行模型；确认到达后才登记爆炸。
                    if (visuals.TryGetValue(id, out ProjectileVisual impacted))
                        ShowProjectileFlight(impacted, default, root.World.Frame, false);
                    continue;
                }
                predictedProjectiles.Add(id);
                if (!visuals.TryGetValue(id, out ProjectileVisual visual))
                {
                    visual = CreateProjectile(state);
                    visuals.Add(id, visual);
                }
                if (!visual.Confirmed)
                {
                    visual.SourceActorId = state.SourceActorId;
                    visual.SpawnFrame = state.SpawnFrame;
                }
                bool visible = root.World.Frame >= state.SpawnFrame && !state.IsSmoke;
                ShowProjectileFlight(visual, ToVector(state.Position), root.World.Frame, visible);
            }
        removed.Clear();
        foreach (var entry in visuals)
        {
            ProjectileVisual visual = entry.Value;
            bool local = visual.SourceActorId == root.World.LocalActorId;
            // 终局不再等待远端的两帧插值缓冲，已确认效果继续用最后确认帧起算寿命。
            double cursor = finished ? snapshot.Match.EndFrame + (Time.unscaledTimeAsDouble - finishedAt) * snapshot.TickRate
                : !local && root.Views.TryGetView(visual.SourceActorId, out ActorView view) && view.Timeline != null
                    ? view.Timeline.PlaybackFrame : snapshot.Frame;
            if (cancelled || (!visual.Confirmed && !predictedProjectiles.Contains(entry.Key)) || cursor >= visual.ConfirmedEndFrame)
            {
                if (!cancelled && visual.ExplodeOnEnd) ShowExplosion(visual);
                removed.Add(entry.Key);
                continue;
            }
            bool showSmoke = visual.Confirmed && visual.IsSmoke && cursor >= visual.Smoke.StartFrame;
            if (local || finished)
            {
                if (showSmoke || !predictedProjectiles.Contains(entry.Key)) ShowProjectileFlight(visual, default, cursor, false);
            }
            else
            {
                bool sampled = TrySample(visual.Samples, visual.SpawnFrame, cursor, out Vector3 position, out bool smoke);
                bool visible = sampled && !smoke && !showSmoke;
                ShowProjectileFlight(visual, position, cursor, visible);
            }
            ShowSmokeCloud(visual, showSmoke, cursor, snapshot.TickRate);
            if (showSmoke && visual.LastConfirmedFrame == snapshot.Frame && visual.Smoke.Cloud != null)
                activeSmoke.Add((visual.Position, visual.Smoke.Radius));
        }
        foreach (long id in removed)
        {
            ProjectileVisual visual = visuals[id];
            DestroyObject(visual.Root);
            visuals.Remove(id);
        }
    }

    private void ShowProjectileFlight(ProjectileVisual visual, Vector3 position, double cursor, bool visible)
    {
        if (visible)
        {
            double end = visual.SpawnFrame + ProjectileHandoffTicks;
            if (!visual.SuppressHandoff && visual.Model != null && cursor >= visual.SpawnFrame && cursor < end)
            {
                // 同一播放游标交接手持与飞行模型，短暂偏移只作用于飞行外观。
                if (!visual.Model.activeSelf && root.Views.TryGetView(visual.SourceActorId, out ActorView view)
                    && view.TryGetComponent(out PlayerAnimView animation)
                    && animation.TryGetThrowableReleaseHand(visual.ItemId, visual.SpawnFrame, out Vector3 hand))
                    visual.Handoff = (visual.SourceActorId, visual.SpawnFrame, cursor, hand - position);
                if (visual.Handoff.SourceActorId == visual.SourceActorId && visual.Handoff.SpawnFrame == visual.SpawnFrame
                    && cursor >= visual.Handoff.StartFrame)
                    position += visual.Handoff.Offset * (float)((end - cursor) / (end - visual.Handoff.StartFrame));
            }
            visual.Root.transform.position = position;
        }
        else visual.Handoff = default;
        if (visual.Model != null) visual.Model.SetActive(visible);
    }

    private void ShowSmokeCloud(ProjectileVisual visual, bool visible, double cursor, int tickRate)
    {
        ref SmokeVisual smoke = ref visual.Smoke;
        if (visible && smoke.Cloud == null && smokeCloudPrefab != null)
        {
            smoke.Cloud = new GameObject("Smoke Cloud");
            smoke.Cloud.transform.SetParent(visual.Root.transform, false);
            smoke.Cloud.transform.position = visual.Position;
            UnityEngine.Object.Instantiate(smokeCloudPrefab, visual.Position, Quaternion.identity, smoke.Cloud.transform);
            for (int i = 0; i < SmokeCandidateCount; i++)
            {
                Vector3 direction = SmokeDirection(i);
                FixVector3 displacement = ToFixed(direction * SmokeCandidateDistance);
                // 项目目前用非传感器盒体近似原位置查询；不将表现查询结果写回模拟。
                float distance = root.World.Physics.SweepSphere(ToFixed(visual.Position), Fix64.FromRatio(1, 100),
                    displacement, uint.MaxValue, visual.SourceActorId, out var hit)
                    ? SmokeCandidateDistance * hit.Fraction.ToFloat() : SmokeCandidateDistance;
                if (distance < 1f) continue;
                Vector3 position = visual.Position + direction * Mathf.Max(0f, distance - .5f);
                UnityEngine.Object.Instantiate(smokeCloudPrefab, position, Quaternion.identity, smoke.Cloud.transform);
            }
            // 一个源实体的ELink比例留在prefab中，不叠乘BR遮挡半径。
            // 这里复用prefab表示成功请求；不模拟原化学世界的实体池准入或另建逻辑Actor。
            smoke.Particles = smoke.Cloud.GetComponentsInChildren<ParticleSystem>(true);
            smoke.Clocks = smoke.Cloud.GetComponentsInChildren<OriginalItemEffectClock>(true);
            for (int i = 0; i < smoke.Particles.Length; i++)
            {
                ParticleSystem particles = smoke.Particles[i];
                particles.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                particles.useAutoRandomSeed = false;
                particles.randomSeed = unchecked((uint)visual.ItemId * 747796405u + (uint)(i + 1) * 2891336453u);
                particles.Pause(false);
            }
            smoke.Age = -1f;
        }
        if (smoke.Cloud != null)
        {
            bool reactivated = visible && !smoke.Cloud.activeSelf;
            smoke.Cloud.SetActive(visible);
            smoke.Cloud.transform.position = visual.Position;
            if (visible)
            {
                float seconds = Mathf.Max(0f, (float)((cursor - smoke.StartFrame) / tickRate));
                bool restart = reactivated || smoke.Age < 0f || seconds < smoke.Age;
                float delta = restart ? seconds : seconds - smoke.Age;
                foreach (ParticleSystem particles in smoke.Particles)
                {
                    particles.Simulate(delta, false, restart, false);
                    particles.Pause(false);
                }
                // BR保留自己的持续时间；使用已证密度→ELink Alpha路径淡出，不声称原AI时长已复刻。
                float density = Mathf.Clamp01((float)((smoke.EndFrame - cursor)
                    / Math.Max(1.0, smoke.EndFrame - smoke.StartFrame)));
                float alpha = SmokeAlpha(density);
                foreach (OriginalItemEffectClock clock in smoke.Clocks) clock.Sample(seconds, density, alpha);
                smoke.Age = seconds;
            }
        }
        if (!visible || !smoke.BurstPending) return;
        smoke.BurstPending = false;
        cuePlayer.Play(cueLibrary != null ? cueLibrary.Find("smoke.burst") : null,
            SkillCueKind.Audio, visual.Root.transform, null, visual.Position, null);
    }

    internal static Vector3 SmokeDirection(int index)
    {
        float y = 1f - (2f * index + 1f) / SmokeCandidateCount;
        float horizontal = Mathf.Sqrt(Mathf.Max(0f, 1f - y * y));
        float angle = index * SmokeAngularStep;
        return new Vector3(Mathf.Cos(angle) * horizontal, y, Mathf.Sin(angle) * horizontal);
    }

    private static readonly Vector2[] SmokeAlphaPoints = {
        new Vector2(0f, 0f), new Vector2(.05f, .32f), new Vector2(.11f, .54f), new Vector2(.2f, .72f),
        new Vector2(.3f, .84f), new Vector2(.38f, .9f), new Vector2(.5f, .94f), new Vector2(1f, 1f)
    };

    internal static float SmokeAlpha(float density)
    {
        for (int i = 1; i < SmokeAlphaPoints.Length; i++)
        {
            Vector2 right = SmokeAlphaPoints[i], left = SmokeAlphaPoints[i - 1];
            if (density <= right.x) return Mathf.Lerp(left.y, right.y, Mathf.InverseLerp(left.x, right.x, density));
        }
        return 1f;
    }

    private static FixVector3 ToFixed(Vector3 value) => new FixVector3(
        Fix64.FromFloat(value.x), Fix64.FromFloat(value.y), Fix64.FromFloat(value.z));

    private static bool TrySample(List<ProjectileSample> samples, long spawnFrame, double frame, out Vector3 position, out bool smoke)
    {
        position = default;
        smoke = false;
        if (frame < spawnFrame || samples.Count == 0) return false;
        ProjectileSample before = samples[0];
        for (int i = 1; i < samples.Count; i++)
        {
            ProjectileSample after = samples[i];
            if (frame < after.Frame)
            {
                float t = Mathf.Clamp01((float)((frame - before.Frame) / (after.Frame - before.Frame)));
                position = Vector3.Lerp(before.Position, after.Position, t);
                smoke = before.IsSmoke;
                return true;
            }
            before = after;
        }
        position = before.Position;
        smoke = before.IsSmoke;
        return true;
    }

    public void Update(WorldSnapshot snapshot)
    {
        activeSmoke.Clear();
        UpdateProjectileModels(snapshot);

        cuePlayer.Update();
        float now = Time.unscaledTime;
        for (int i = explosions.Count - 1; i >= 0; i--)
        {
            var effect = explosions[i];
            if (effect.Instance == null || now >= effect.Until)
            {
                if (effect.Instance != null) DestroyObject(effect.Instance);
                explosions.RemoveAt(i);
                continue;
            }
            if (effect.Flash == null || !effect.Flash.enabled) continue;
            float remaining = 1f - (now - effect.StartedAt) / ExplosionFlashDuration;
            if (remaining <= 0f) effect.Flash.enabled = false;
            else effect.Flash.intensity = effect.FlashIntensity * remaining * remaining;
        }
    }

    private void ShowExplosion(ProjectileVisual visual)
    {
        GameObject instance = explosionPrefab != null
            ? UnityEngine.Object.Instantiate(explosionPrefab, visual.Position, Quaternion.identity, parent) : new GameObject("Bomb Explosion");
        instance.transform.SetParent(parent, false);
        instance.transform.position = visual.Position;
        instance.transform.localScale = Vector3.one;
        cuePlayer.Play(cueLibrary != null ? cueLibrary.Find("bomb.explosion") : null,
            SkillCueKind.Audio, instance.transform);
        float duration = 0f;
        foreach (ParticleSystem particles in instance.GetComponentsInChildren<ParticleSystem>(true))
            duration = Mathf.Max(duration, particles.main.startDelay.constantMax + particles.main.startLifetime.constantMax);
        Light flash = instance.GetComponentInChildren<Light>();
        float now = Time.unscaledTime;
        if (flash != null) duration = Mathf.Max(duration, ExplosionFlashDuration);
        explosions.Add((instance, now + duration, flash, now, flash != null ? flash.intensity : 0f));
    }

    private void ClearExplosions()
    {
        cuePlayer.Dispose();
        foreach (var effect in explosions)
            if (effect.Instance != null) DestroyObject(effect.Instance);
        explosions.Clear();
    }

    public void Clear()
    {
        foreach (ProjectileVisual visual in visuals.Values)
            if (visual.Root != null) DestroyObject(visual.Root);
        visuals.Clear();
        ClearExplosions();
        activeSmoke.Clear();
        predictedProjectiles.Clear();
        removed.Clear();
        confirmedFrame = -1;
        finishedAt = -1;
    }

    private static Vector3 ToVector(FixVector3 value) => new Vector3(value.X.ToFloat(), value.Y.ToFloat(), value.Z.ToFloat());
    internal static void DestroyObject(GameObject value)
    {
        if (Application.isPlaying) UnityEngine.Object.Destroy(value);
        else UnityEngine.Object.DestroyImmediate(value);
    }
}
