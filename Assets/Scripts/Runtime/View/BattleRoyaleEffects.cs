using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Zelda.Simulation.Battle;
using Zelda.Simulation.Configs;
using Zelda.Simulation.Components;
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
    private PrefabCatalog prefabs;
    private Camera worldCamera;
    private LineRenderer currentCircle, nextCircle;
    private long confirmedFrame = -1;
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
        prefabs = Resources.Load<PrefabCatalog>(PrefabCatalog.ResourceName);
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
        prefabs = null;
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
            bool terminal = snapshot.Match.Phase == BattleMatchPhase.Finished
                || snapshot.Match.Phase == BattleMatchPhase.Cancelled;
            seen.Clear();
            if (!terminal)
                foreach (ThrownItemState state in projectiles)
                {
                    long id = state.Item.Id;
                    seen.Add(id);
                    if (!visuals.TryGetValue(id, out ProjectileVisual visual))
                    {
                        visual = CreateProjectile(state);
                        visuals.Add(id, visual);
                    }
                    RecordProjectile(visual, state, snapshot);
                }
            foreach (var entry in visuals)
                if (!seen.Contains(entry.Key))
                {
                    ProjectileVisual visual = entry.Value;
                    if (terminal) visual.ConfirmedEndFrame = snapshot.Frame;
                    else if (visual.Confirmed && visual.ConfirmedEndFrame == long.MaxValue)
                        // 无碰撞结果的飞行寿命结束仅消失，不能由“已移除”推断爆炸。
                        visual.ConfirmedEndFrame = snapshot.Frame;
                }
            RecordSupplies(snapshot);
            if (terminal)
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
                foreach (CompSnapshot component in actor.Components)
                {
                    if (component.Type != nameof(InventoryComp)) continue;
                    using (var stream = new MemoryStream(component.Data, false))
                    using (var reader = new BinaryReader(stream))
                    {
                        var items = InventoryComp.ReadItems(reader, root.World.Items, out _, out _, out _, out ItemUseState use);
                        try
                        {
                            if (stream.Position != stream.Length) throw new InvalidDataException("确认补给快照长度不匹配。");
                            if (use.ItemId == 0) break;
                            IItem item = items[use.ItemId];
                            SupplyItemModuleConfig config = item.GetModule<SupplyItemModule>().Config;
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
                                    Key = config.Kind == SupplyKind.Health ? "supply.meat" : "supply.stamina",
                                    Suppress = confirmedFrame < 0
                                });
                        }
                        finally { foreach (IItem item in items.Values) item.Dispose(); }
                    }
                    break;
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
        var go = new GameObject("Thrown Item " + state.Item.Id);
        go.transform.SetParent(transform, false);
        try
        {
            GameObject model = string.IsNullOrEmpty(state.Config.PrefabKey) ? null
                : Instantiate(prefabs.Get(state.Config.PrefabKey), go.transform);
            if (model != null) model.SetActive(false);
            return new ProjectileVisual { Root = go, Model = model,
                SourceActorId = state.SourceActorId, SpawnFrame = state.SpawnFrame };
        }
        catch
        {
            DestroyObject(go);
            throw;
        }
    }

    private void RecordProjectile(ProjectileVisual visual, ThrownItemState state, WorldSnapshot snapshot)
    {
        visual.Confirmed = true;
        bool resolvedBomb = state.Config.Kind == ThrowableKind.Bomb && state.ResolveFrame > 0;
        visual.ConfirmedEndFrame = resolvedBomb ? state.ResolveFrame : long.MaxValue;
        // 只有确认快照保留的实际碰撞帧允许爆炸；首份基准/重同步不补播旧事件。
        visual.ExplodeOnEnd = resolvedBomb && confirmedFrame >= 0;
        visual.SourceActorId = state.SourceActorId;
        visual.SpawnFrame = state.SpawnFrame;
        visual.Position = ToVector(state.Position);
        visual.Samples.Add(new ProjectileSample(snapshot.Frame, visual.Position, state.IsSmoke));
        if (visual.Samples.Count > 64) visual.Samples.RemoveAt(0);
        // 只登记确认的烟状态；远端到达同一碰撞游标后才创建云和播放爆音。
        if (state.IsSmoke && !visual.IsSmoke && confirmedFrame >= 0) visual.SmokeBurstPending = true;
        visual.IsSmoke = state.IsSmoke;
    }

    private void UpdateProjectileModels(WorldSnapshot snapshot)
    {
        if (root.World == null || snapshot == null) return;
        bool terminal = snapshot.Match.Phase == BattleMatchPhase.Finished || snapshot.Match.Phase == BattleMatchPhase.Cancelled;
        seen.Clear();
        // 本地身体直接显示预测头，离手模型使用同一份只读状态；不持有/改写预测 Item。
        if (!terminal)
            foreach (ThrownItemState state in root.World.ItemActions.Projectiles)
            {
                if (state.SourceActorId != root.World.LocalActorId) continue;
                long id = state.Item.Id;
                if (state.Config.Kind == ThrowableKind.Bomb && state.ResolveFrame > 0)
                {
                    // 本地预测碰撞只藏飞行模型；确认到达后才登记爆炸。
                    if (visuals.TryGetValue(id, out ProjectileVisual impacted) && impacted.Model != null)
                        impacted.Model.SetActive(false);
                    continue;
                }
                seen.Add(id);
                if (!visuals.TryGetValue(id, out ProjectileVisual visual))
                {
                    visual = CreateProjectile(state);
                    visuals.Add(id, visual);
                }
                visual.Root.transform.position = ToVector(state.Position);
                bool visible = root.World.Frame >= state.SpawnFrame && !state.IsSmoke;
                if (visual.Model != null) visual.Model.SetActive(visible);
            }
        removed.Clear();
        foreach (var entry in visuals)
        {
            ProjectileVisual visual = entry.Value;
            bool local = visual.SourceActorId == root.World.LocalActorId;
            double cursor = root.Views.TryGetView(visual.SourceActorId, out ActorView view) && view.Timeline != null
                ? view.Timeline.PlaybackFrame : snapshot.Frame;
            if (terminal || (!visual.Confirmed && !seen.Contains(entry.Key))
                || (visual.ConfirmedEndFrame != long.MaxValue && (local || cursor >= visual.ConfirmedEndFrame)))
            {
                if (!terminal && visual.ExplodeOnEnd) ShowExplosion(visual);
                removed.Add(entry.Key);
                continue;
            }
            bool showSmoke = local && visual.Confirmed && visual.IsSmoke;
            if (local)
            {
                if (!seen.Contains(entry.Key) && visual.Model != null) visual.Model.SetActive(false);
            }
            else
            {
                bool sampled = TrySample(visual.Samples, visual.SpawnFrame, cursor, out Vector3 position, out bool smoke);
                bool visible = sampled && !smoke;
                if (visible) visual.Root.transform.position = position;
                if (visual.Model != null) visual.Model.SetActive(visible);
                showSmoke = visual.Confirmed && visual.IsSmoke && sampled && smoke;
            }
            ShowSmokeCloud(visual, showSmoke);
        }
        foreach (long id in removed)
        {
            ProjectileVisual visual = visuals[id];
            DestroyObject(visual.Root);
            visuals.Remove(id);
        }
    }

    private void ShowSmokeCloud(ProjectileVisual visual, bool visible)
    {
        if (visible && visual.Cloud == null && smokeCloudPrefab != null)
        {
            visual.Cloud = Instantiate(smokeCloudPrefab, visual.Root.transform);
            // 源实体 ELink 比例已导入；BR 玩法半径只决定遮挡范围。
            visual.Cloud.transform.localScale = Vector3.one;
        }
        if (visual.Cloud != null)
        {
            visual.Cloud.SetActive(visible);
            visual.Cloud.transform.position = visual.Position;
        }
        if (!visible || !visual.SmokeBurstPending) return;
        visual.SmokeBurstPending = false;
        cuePlayer.Play(cueLibrary != null ? cueLibrary.Find("smoke.burst") : null,
            SkillCueKind.Audio, visual.Root.transform, null, visual.Position, null);
    }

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
                    if (state.IsSmoke && SegmentIntersectsSmoke(worldCamera.transform.position,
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
