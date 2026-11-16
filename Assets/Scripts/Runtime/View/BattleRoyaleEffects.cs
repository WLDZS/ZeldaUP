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
    [SerializeField, Min(.1f)] private float explosionVisibleSeconds = 1f;

    private sealed class ProjectileVisual
    {
        public GameObject Root, Model, Cloud;
        public LineRenderer Warning;
        public ThrowableKind Kind;
        public long ResolveFrame;
        public Vector3 Position;
        public float Radius;
        public bool IsSmoke;
        public CuePlayer.Playback WarningAudio;
        public CuePlayer.Playback WarningEffect;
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
                    UpdateProjectile(visual, state, snapshot);
                }
            removed.Clear();
            foreach (var entry in visuals)
                if (!seen.Contains(entry.Key))
                {
                    ProjectileVisual visual = entry.Value;
                    // 只在确认的到期移除时显示爆炸；重同步和终局清理不会补播旧爆炸。
                    if (!terminal && confirmedFrame >= 0 && visual.Kind == ThrowableKind.Bomb
                        && snapshot.Frame >= visual.ResolveFrame)
                        ShowExplosion(visual);
                    removed.Add(entry.Key);
                }
            foreach (long id in removed)
            {
                visuals[id].WarningAudio?.Stop();
                visuals[id].WarningEffect?.Stop();
                DestroyObject(visuals[id].Root);
                visuals.Remove(id);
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
            LineRenderer warning = state.Config.Kind == ThrowableKind.Bomb
                ? CreateRing("BombWarning", new Color(1f, .44f, .22f, .85f), go.transform) : null;
            return new ProjectileVisual { Root = go, Model = model, Warning = warning };
        }
        catch
        {
            DestroyObject(go);
            throw;
        }
    }

    private void UpdateProjectile(ProjectileVisual visual, ThrownItemState state, WorldSnapshot snapshot)
    {
        visual.Kind = state.Config.Kind;
        visual.ResolveFrame = state.ResolveFrame;
        visual.Position = ToVector(state.Position);
        visual.Radius = state.Config.Radius.ToFloat();
        visual.Root.transform.position = visual.Position;
        if (visual.Model != null) visual.Model.SetActive(!state.IsSmoke);
        if (state.IsSmoke && !visual.IsSmoke && confirmedFrame >= 0)
            cuePlayer.Play(cueLibrary != null ? cueLibrary.Find("smoke.burst") : null,
                SkillCueKind.Audio, visual.Root.transform);
        visual.IsSmoke = state.IsSmoke;
        if (state.IsSmoke && visual.Cloud == null && smokeCloudPrefab != null)
        {
            visual.Cloud = Instantiate(smokeCloudPrefab, visual.Root.transform);
            visual.Cloud.transform.localPosition = Vector3.zero;
            // 资源以水平半径一米、约三米高制作；半径缩放不能把高度再次放大。
            visual.Cloud.transform.localScale = new Vector3(visual.Radius, 1f, visual.Radius);
        }
        if (visual.Warning != null)
        {
            SetRing(visual.Warning, visual.Position, visual.Radius, true);
            if (visual.WarningAudio == null && cueLibrary != null)
                visual.WarningAudio = cuePlayer.Play(cueLibrary.Find("bomb.warning"), SkillCueKind.Audio,
                    visual.Root.transform, null, null, null, loop: true, startAudio: false);
            visual.WarningAudio?.SampleAudioWindow((snapshot.Frame - state.SpawnFrame) / (float)snapshot.TickRate);
            if (visual.WarningEffect == null && cueLibrary != null)
                visual.WarningEffect = cuePlayer.Play(cueLibrary.Find("bomb.warning"), SkillCueKind.Vfx,
                    visual.Root.transform, loop: true);
            visual.WarningEffect?.SampleWindow((snapshot.Frame - state.SpawnFrame) / (float)snapshot.TickRate,
                state.Config.FuseTicks / (float)snapshot.TickRate);
        }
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
        UpdateSmokeVisibility(snapshot);
        if (snapshot != null)
            foreach (var entry in supplies)
            {
                SupplySound sound = entry.Value;
                if (sound.Suppress) continue;
                if (sound.Audio == null && cueLibrary != null && root.Views.TryGetView(entry.Key, out ActorView view))
                    sound.Audio = cuePlayer.Play(cueLibrary.Find(sound.Key), SkillCueKind.Audio,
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
        instance.transform.localScale = Vector3.one * visual.Radius;
        cuePlayer.Play(cueLibrary != null ? cueLibrary.Find("bomb.explosion") : null,
            SkillCueKind.Audio, instance.transform);
        explosions.Add((instance, Time.unscaledTime + explosionVisibleSeconds));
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
