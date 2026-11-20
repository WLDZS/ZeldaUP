using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Zelda.Simulation.Battle;
using Zelda.Simulation.Configs;
using Zelda.Simulation.Items;
using Zelda.Simulation.Math;
using Zelda.Simulation.Snapshots;
using Zelda.Simulation.Skills;
using Zelda.Simulation.World;

/// <summary>确认帧驱动圈线、投掷和烟雾遮挡；Unity 只显示，不推进飞行、伤害或比赛时间。</summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(150)]
public sealed class BattleRoyaleEffects : MonoBehaviour
{
    // OneShotCreateSmoke的原资源/原指令：中心请求后，按这10个方向做距离6的候选查询。
    private const int SmokeCandidateCount = 10;
    private const float SmokeCandidateDistance = 6f;
    private const float SmokeAngularStep = 3.8832221031188965f;
    private const int ProjectileHandoffTicks = 6;
    [SerializeField] private RootProcMono rootProc;
    [SerializeField] private Material circleMaterial;
    [SerializeField] private GameObject smokeCloudPrefab;
    [SerializeField] private GameObject explosionPrefab;
    [SerializeField] private CueLibrary cueLibrary;
    [SerializeField, Min(.01f)] private float circleWidth = .09f;
    [SerializeField, Min(.1f)] private float smokeHeight = 3f;

    private readonly struct ProjectileSample
    {
        public readonly long Frame;
        public readonly Vector3 Position;
        public readonly bool IsSmoke;
        public ProjectileSample(long frame, Vector3 position, bool isSmoke)
        { Frame = frame; Position = position; IsSmoke = isSmoke; }
    }

    private sealed class ProjectileVisual
    {
        public GameObject Root, Model, Cloud;
        public long SourceActorId, SpawnFrame;
        public long ConfirmedEndFrame = long.MaxValue;
        public bool Confirmed, ExplodeOnEnd, SmokeBurstPending;
        public long ItemId, SmokeStartFrame, SmokeEndFrame;
        public (long SourceActorId, long SpawnFrame, double StartFrame, Vector3 Offset) Handoff;
        public bool SuppressHandoff;
        public float SmokeAge;
        public ParticleSystem[] SmokeParticles;
        public OriginalItemEffectClock[] SmokeClocks;
        public readonly List<ProjectileSample> Samples = new List<ProjectileSample>();
        public Vector3 Position;
        public bool IsSmoke;
    }

    private sealed class SupplySound
    {
        public long ItemId, StartFrame;
        public string Key;
        public bool Suppress;
        public CuePlayer.Playback Audio;
    }

    private readonly Dictionary<long, ProjectileVisual> visuals = new Dictionary<long, ProjectileVisual>();
    private readonly List<long> removed = new List<long>();
    private readonly HashSet<long> seen = new HashSet<long>();
    private readonly HashSet<long> obscured = new HashSet<long>();
    private readonly List<(GameObject Instance, float Until)> explosions = new List<(GameObject, float)>();
    private readonly CuePlayer cuePlayer = new CuePlayer();
    private readonly Dictionary<long, SupplySound> supplies = new Dictionary<long, SupplySound>();
    private ThrownItemState[] projectiles = Array.Empty<ThrownItemState>();
    private ClientRoot root;
    private Camera worldCamera;
    private LineRenderer currentCircle, nextCircle;
    private long confirmedFrame = -1;
    private double finishedAt = -1;
    private bool subscribed;

    private void Start() => Bind(rootProc.Root);

    public void Bind(ClientRoot value)
    {
        if (!ReferenceEquals(root, value))
        {
            Unbind();
            root = value;
        }
        if (root != null && isActiveAndEnabled) Connect();
    }

    private void OnEnable()
    {
        if (root != null) Connect();
    }

    private void Connect()
    {
        if (subscribed) return;
        currentCircle = CreateRing("SafeCircle", new Color(.56f, .95f, .86f, .95f));
        nextCircle = CreateRing("NextCircle", new Color(.92f, .98f, .95f, .4f));
        root.Client.StateConfirmed += RecordConfirmed;
        root.Client.SnapshotRestoring += Clear;
        root.WorldChanged += WorldChanged;
        subscribed = true;
        if (root.Client.ConfirmedSnapshot != null) RecordConfirmed(root.Client.ConfirmedSnapshot);
    }

    public void Unbind()
    {
        Disconnect();
        root = null;
    }

    private void Disconnect()
    {
        if (subscribed)
        {
            root.Client.StateConfirmed -= RecordConfirmed;
            root.Client.SnapshotRestoring -= Clear;
            root.WorldChanged -= WorldChanged;
            subscribed = false;
        }
        Clear();
        if (currentCircle != null) DestroyObject(currentCircle.gameObject);
        if (nextCircle != null) DestroyObject(nextCircle.gameObject);
        currentCircle = nextCircle = null;
    }

    private void OnDisable() => Disconnect();
    private void WorldChanged(SimulationWorld value) => Clear();

    private void RecordConfirmed(WorldSnapshot snapshot)
    {
        if (snapshot.Frame <= confirmedFrame || root.World == null) return;
        try
        {
            ThrownItemState[] next = ReadProjectiles(snapshot, root.World.Items);
            foreach (ThrownItemState state in projectiles) state.Item.Dispose();
            projectiles = next;
            bool finished = snapshot.Match.Phase == BattleMatchPhase.Finished;
            bool cancelled = snapshot.Match.Phase == BattleMatchPhase.Cancelled;
            seen.Clear();
            if (!finished && !cancelled)
                foreach (ThrownItemState state in projectiles)
                {
                    long id = state.Item.Id;
                    seen.Add(id);
                    if (!visuals.TryGetValue(id, out ProjectileVisual visual))
                    {
                        visual = CreateProjectile(state);
                        visual.SuppressHandoff = confirmedFrame < 0;
                        visuals.Add(id, visual);
                    }
                    RecordProjectile(visual, state, snapshot);
                }
            if (finished && finishedAt < 0)
            {
                finishedAt = Time.unscaledTimeAsDouble;
                if (confirmedFrame >= 0) RecordTerminalImpacts(snapshot.Frame);
            }
            foreach (var entry in visuals)
                if (!seen.Contains(entry.Key))
                {
                    ProjectileVisual visual = entry.Value;
                    if (finished && visual.IsSmoke) visual.ConfirmedEndFrame = visual.SmokeEndFrame;
                    else if (visual.Confirmed && visual.ConfirmedEndFrame == long.MaxValue)
                        // 无碰撞结果的飞行寿命结束仅消失，不能由“已移除”推断爆炸。
                        visual.ConfirmedEndFrame = snapshot.Frame;
                }
            RecordSupplies(snapshot);
            if (cancelled)
            {
                cuePlayer.Dispose();
                foreach (var effect in explosions)
                    if (effect.Instance != null) DestroyObject(effect.Instance);
                explosions.Clear();
            }
            confirmedFrame = snapshot.Frame;
        }
        catch (Exception error)
        {
            // 表现资源失败不能向 ClientProc 的确认回调传播并断开战斗连接。
            Debug.LogException(error, this);
            Clear();
        }
    }

    private void RecordSupplies(WorldSnapshot snapshot)
    {
        seen.Clear();
        if (snapshot.Match.Phase != BattleMatchPhase.Finished && snapshot.Match.Phase != BattleMatchPhase.Cancelled)
            foreach (ActorSnapshot actor in snapshot.Actors)
            {
                ConfirmedInventory inventory = root.Views.GetConfirmedInventory(snapshot, actor.ActorId);
                ItemUseState use = inventory.Use;
                if (use.ItemId == 0) continue;
                seen.Add(actor.ActorId);
                if (supplies.TryGetValue(actor.ActorId, out SupplySound sound)
                    && (sound.ItemId != use.ItemId || sound.StartFrame != use.StartFrame))
                {
                    sound.Audio?.Stop();
                    supplies.Remove(actor.ActorId);
                    sound = null;
                }
                if (sound == null)
                    supplies.Add(actor.ActorId, new SupplySound {
                        ItemId = use.ItemId, StartFrame = use.StartFrame,
                        Key = inventory.Supply.Kind == SupplyKind.Health ? "supply.meat" : "supply.stamina",
                        Suppress = confirmedFrame < 0
                    });
            }
        removed.Clear();
        foreach (var entry in supplies)
            if (!seen.Contains(entry.Key)) removed.Add(entry.Key);
        foreach (long id in removed)
        {
            supplies[id].Audio?.Stop();
            supplies.Remove(id);
        }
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
                visual.Model = Instantiate(root.Prefabs.Get(state.Config.PrefabKey), visual.Root.transform);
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
        go.transform.SetParent(transform, false);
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
            visual.Confirmed = true;
            visual.Position = ToVector(cue.WorldPoint);
            if (cue.Key == "bomb.explosion")
            {
                visual.ConfirmedEndFrame = frame;
                visual.ExplodeOnEnd = true;
            }
            else
            {
                visual.IsSmoke = visual.SmokeBurstPending = true;
                visual.SmokeStartFrame = frame;
                visual.SmokeEndFrame = frame + cue.PlaybackWindowTicks;
            }
        }
    }

    private void RecordProjectile(ProjectileVisual visual, ThrownItemState state, WorldSnapshot snapshot)
    {
        visual.Confirmed = true;
        bool resolvedBomb = state.Config.Kind == ThrowableKind.Bomb && state.ResolveFrame > 0;
        visual.ConfirmedEndFrame = resolvedBomb ? state.ResolveFrame : long.MaxValue;
        // 只有确认快照保留的实际碰撞帧允许爆炸；首份基准/重同步不补播旧事件。
        visual.ExplodeOnEnd |= resolvedBomb && state.ResolveFrame == snapshot.Frame && confirmedFrame >= 0;
        visual.SourceActorId = state.SourceActorId;
        visual.SpawnFrame = state.SpawnFrame;
        visual.Position = ToVector(state.Position);
        visual.Samples.Add(new ProjectileSample(snapshot.Frame, visual.Position, state.IsSmoke));
        if (visual.Samples.Count > 64) visual.Samples.RemoveAt(0);
        // 只登记确认的烟状态；远端到达同一碰撞游标后才创建云和播放爆音。
        if (state.IsSmoke && !visual.IsSmoke && confirmedFrame >= 0) visual.SmokeBurstPending = true;
        visual.IsSmoke = state.IsSmoke;
        if (state.IsSmoke)
        {
            visual.SmokeStartFrame = state.ResolveFrame;
            visual.SmokeEndFrame = state.EffectEndFrame;
        }
    }

    private void UpdateProjectileModels(WorldSnapshot snapshot)
    {
        if (root.World == null || snapshot == null) return;
        bool finished = snapshot.Match.Phase == BattleMatchPhase.Finished;
        bool cancelled = snapshot.Match.Phase == BattleMatchPhase.Cancelled;
        seen.Clear();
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
                seen.Add(id);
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
            if (cancelled || (!visual.Confirmed && !seen.Contains(entry.Key)) || cursor >= visual.ConfirmedEndFrame)
            {
                if (!cancelled && visual.ExplodeOnEnd) ShowExplosion(visual);
                removed.Add(entry.Key);
                continue;
            }
            bool showSmoke = visual.Confirmed && visual.IsSmoke && cursor >= visual.SmokeStartFrame;
            if (local || finished)
            {
                if (showSmoke || !seen.Contains(entry.Key)) ShowProjectileFlight(visual, default, cursor, false);
            }
            else
            {
                bool sampled = TrySample(visual.Samples, visual.SpawnFrame, cursor, out Vector3 position, out bool smoke);
                bool visible = sampled && !smoke && !showSmoke;
                ShowProjectileFlight(visual, position, cursor, visible);
            }
            ShowSmokeCloud(visual, showSmoke, cursor);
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

    private void ShowSmokeCloud(ProjectileVisual visual, bool visible, double cursor)
    {
        if (visible && visual.Cloud == null && smokeCloudPrefab != null)
        {
            visual.Cloud = new GameObject("Smoke Cloud");
            visual.Cloud.transform.SetParent(visual.Root.transform, false);
            visual.Cloud.transform.position = visual.Position;
            Instantiate(smokeCloudPrefab, visual.Position, Quaternion.identity, visual.Cloud.transform);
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
                Instantiate(smokeCloudPrefab, position, Quaternion.identity, visual.Cloud.transform);
            }
            // 一个源实体的ELink比例留在prefab中，不叠乘BR遮挡半径。
            // 这里复用prefab表示成功请求；不模拟原化学世界的实体池准入或另建逻辑Actor。
            visual.SmokeParticles = visual.Cloud.GetComponentsInChildren<ParticleSystem>(true);
            visual.SmokeClocks = visual.Cloud.GetComponentsInChildren<OriginalItemEffectClock>(true);
            for (int i = 0; i < visual.SmokeParticles.Length; i++)
            {
                ParticleSystem particles = visual.SmokeParticles[i];
                particles.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                particles.useAutoRandomSeed = false;
                particles.randomSeed = unchecked((uint)visual.ItemId * 747796405u + (uint)(i + 1) * 2891336453u);
                particles.Pause(false);
            }
            visual.SmokeAge = -1f;
        }
        if (visual.Cloud != null)
        {
            bool reactivated = visible && !visual.Cloud.activeSelf;
            visual.Cloud.SetActive(visible);
            visual.Cloud.transform.position = visual.Position;
            if (visible)
            {
                float seconds = Mathf.Max(0f, (float)((cursor - visual.SmokeStartFrame) / 64.0));
                bool restart = reactivated || visual.SmokeAge < 0f || seconds < visual.SmokeAge;
                float delta = restart ? seconds : seconds - visual.SmokeAge;
                foreach (ParticleSystem particles in visual.SmokeParticles)
                {
                    particles.Simulate(delta, false, restart, false);
                    particles.Pause(false);
                }
                // BR保留自己的持续时间；使用已证密度→ELink Alpha路径淡出，不声称原AI时长已复刻。
                float density = Mathf.Clamp01((float)((visual.SmokeEndFrame - cursor)
                    / Math.Max(1.0, visual.SmokeEndFrame - visual.SmokeStartFrame)));
                float alpha = SmokeAlpha(density);
                foreach (OriginalItemEffectClock clock in visual.SmokeClocks) clock.Sample(seconds, density, alpha);
                visual.SmokeAge = seconds;
            }
        }
        if (!visible || !visual.SmokeBurstPending) return;
        visual.SmokeBurstPending = false;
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

    private void LateUpdate()
    {
        if (root == null) return;
        WorldSnapshot snapshot = root.Client.ConfirmedSnapshot;
        bool showCircle = snapshot != null && (snapshot.Match.Phase == BattleMatchPhase.Countdown
            || snapshot.Match.Phase == BattleMatchPhase.Active);
        if (showCircle)
        {
            BattleCircleState circle = root.Battle.Circle;
            var center = new Vector3(Fix64.FromRaw(snapshot.Match.Config.CenterXRaw).ToFloat(), .04f,
                Fix64.FromRaw(snapshot.Match.Config.CenterZRaw).ToFloat());
            SetRing(currentCircle, center, circle.Radius.ToFloat(), !circle.IsVanished);
            SetRing(nextCircle, center + Vector3.up * .005f, circle.NextRadius.ToFloat(),
                !circle.IsVanished && circle.NextRadius < circle.Radius);
        }
        else
        {
            if (currentCircle != null) currentCircle.enabled = false;
            if (nextCircle != null) nextCircle.enabled = false;
        }
        UpdateProjectileModels(snapshot);
        UpdateSmokeVisibility(snapshot);
        if (snapshot != null)
            foreach (var entry in supplies)
            {
                SupplySound sound = entry.Value;
                if (sound.Suppress) continue;
                CueBinding binding = cueLibrary != null ? cueLibrary.Find(sound.Key) : null;
                if (binding != null && binding.LocalOnly && entry.Key != root.World.LocalActorId)
                {
                    sound.Audio?.Stop();
                    sound.Audio = null;
                    continue;
                }
                if (sound.Audio == null && binding != null && root.Views.TryGetView(entry.Key, out ActorView view))
                    sound.Audio = cuePlayer.Play(binding, SkillCueKind.Audio,
                        view.transform, null, null, null, startAudio: false);
                sound.Audio?.SampleAudioWindow((snapshot.Frame - sound.StartFrame) / (float)snapshot.TickRate);
            }
        cuePlayer.Update();
        for (int i = explosions.Count - 1; i >= 0; i--)
            if (explosions[i].Instance == null || Time.unscaledTime >= explosions[i].Until)
            {
                if (explosions[i].Instance != null) DestroyObject(explosions[i].Instance);
                explosions.RemoveAt(i);
            }
    }

    private void UpdateSmokeVisibility(WorldSnapshot snapshot)
    {
        if (worldCamera == null || !worldCamera.isActiveAndEnabled) worldCamera = Camera.main;
        seen.Clear();
        if (snapshot != null && worldCamera != null && snapshot.Match.Phase != BattleMatchPhase.Finished
            && snapshot.Match.Phase != BattleMatchPhase.Cancelled)
            foreach (ActorSnapshot actor in snapshot.Actors)
            {
                if (!root.Views.TryGetView(actor.ActorId, out ActorView view)
                    || view.GetComponent<PlayerView>() == null) continue;
                seen.Add(actor.ActorId);
                bool hidden = false;
                foreach (ThrownItemState state in projectiles)
                    if (state.IsSmoke && visuals.TryGetValue(state.Item.Id, out var visual)
                        && visual.Cloud != null && visual.Cloud.activeSelf && SegmentIntersectsSmoke(worldCamera.transform.position,
                        view.transform.position + Vector3.up, ToVector(state.Position),
                        state.Config.Radius.ToFloat(), smokeHeight))
                    {
                        hidden = true;
                        break;
                    }
                root.Views.SetObscured(actor.ActorId, hidden);
                if (hidden) obscured.Add(actor.ActorId);
                else obscured.Remove(actor.ActorId);
            }
        removed.Clear();
        foreach (long id in obscured)
            if (!seen.Contains(id)) removed.Add(id);
        foreach (long id in removed)
        {
            root.Views.SetObscured(id, false);
            obscured.Remove(id);
        }
    }

    /// <summary>只读的显示遮挡：线段在烟柱高度内时，水平距离落入半径即可遮挡。</summary>
    internal static bool SegmentIntersectsSmoke(Vector3 from, Vector3 to, Vector3 center, float radius, float height)
    {
        Vector3 direction = to - from;
        float lower = 0f, upper = 1f;
        if (Mathf.Abs(direction.y) < .00001f)
        {
            if (from.y < center.y || from.y > center.y + height) return false;
        }
        else
        {
            float a = (center.y - from.y) / direction.y;
            float b = (center.y + height - from.y) / direction.y;
            lower = Mathf.Max(lower, Mathf.Min(a, b));
            upper = Mathf.Min(upper, Mathf.Max(a, b));
            if (lower > upper) return false;
        }
        float x = from.x - center.x, z = from.z - center.z;
        float length = direction.x * direction.x + direction.z * direction.z;
        float t = length > .0000001f
            ? Mathf.Clamp(-(x * direction.x + z * direction.z) / length, lower, upper) : lower;
        x += direction.x * t;
        z += direction.z * t;
        return x * x + z * z <= radius * radius;
    }

    private LineRenderer CreateRing(string name, Color color, Transform parent = null)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent != null ? parent : transform, false);
        var line = go.AddComponent<LineRenderer>();
        line.sharedMaterial = circleMaterial;
        line.useWorldSpace = true;
        line.loop = true;
        line.positionCount = 96;
        line.widthMultiplier = circleWidth;
        line.startColor = line.endColor = color;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.enabled = false;
        return line;
    }

    private static void SetRing(LineRenderer line, Vector3 center, float radius, bool visible)
    {
        if (line == null) return;
        line.enabled = visible && radius > 0f;
        if (!line.enabled) return;
        for (int i = 0; i < line.positionCount; i++)
        {
            float angle = i * (Mathf.PI * 2f / line.positionCount);
            line.SetPosition(i, center + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius));
        }
    }

    private void ShowExplosion(ProjectileVisual visual)
    {
        GameObject instance = explosionPrefab != null
            ? Instantiate(explosionPrefab, visual.Position, Quaternion.identity, transform) : new GameObject("Bomb Explosion");
        instance.transform.SetParent(transform, false);
        instance.transform.position = visual.Position;
        instance.transform.localScale = Vector3.one;
        cuePlayer.Play(cueLibrary != null ? cueLibrary.Find("bomb.explosion") : null,
            SkillCueKind.Audio, instance.transform);
        float duration = 0f;
        foreach (ParticleSystem particles in instance.GetComponentsInChildren<ParticleSystem>(true))
            duration = Mathf.Max(duration, particles.main.startDelay.constantMax + particles.main.startLifetime.constantMax);
        explosions.Add((instance, Time.unscaledTime + duration));
    }

    private void Clear()
    {
        if (root != null)
            foreach (long id in obscured) root.Views.SetObscured(id, false);
        obscured.Clear();
        foreach (ProjectileVisual visual in visuals.Values)
            if (visual.Root != null) DestroyObject(visual.Root);
        visuals.Clear();
        foreach (var effect in explosions)
            if (effect.Instance != null) DestroyObject(effect.Instance);
        explosions.Clear();
        cuePlayer.Dispose();
        supplies.Clear();
        foreach (ThrownItemState state in projectiles) state.Item.Dispose();
        projectiles = Array.Empty<ThrownItemState>();
        seen.Clear();
        removed.Clear();
        confirmedFrame = -1;
        finishedAt = -1;
        worldCamera = null;
        if (currentCircle != null) currentCircle.enabled = false;
        if (nextCircle != null) nextCircle.enabled = false;
    }

    private static Vector3 ToVector(FixVector3 value) => new Vector3(value.X.ToFloat(), value.Y.ToFloat(), value.Z.ToFloat());
    private static void DestroyObject(GameObject value)
    {
        if (Application.isPlaying) Destroy(value);
        else DestroyImmediate(value);
    }
}
