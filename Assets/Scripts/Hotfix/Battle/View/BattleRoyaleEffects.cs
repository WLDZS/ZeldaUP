using System;
using UnityEngine;
using Zelda.Simulation.Snapshots;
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

    private ClientRoot root;
    private SafeCircleView circles;
    private ThrownItemEffects thrownItems;
    private SmokeOcclusion smoke;

    private void Start() => Bind(rootProc.Root);

    public void Bind(ClientRoot value)
    {
        if (!ReferenceEquals(root, value))
        {
            Unbind();
            root = value;
        }
        if (isActiveAndEnabled) Connect();
    }

    private void OnEnable() => Connect();

    private void Connect()
    {
        if (root == null || thrownItems != null) return;
        circles = new SafeCircleView(transform, circleMaterial, circleWidth);
        thrownItems = new ThrownItemEffects(root, transform, smokeCloudPrefab, explosionPrefab, cueLibrary);
        smoke = new SmokeOcclusion(root.Views, smokeHeight);
        root.Views.BattleCueLibrary = cueLibrary;
        root.Client.StateConfirmed += RecordConfirmed;
        root.Client.SnapshotRestoring += Clear;
        root.WorldChanged += WorldChanged;
        if (root.Client.ConfirmedSnapshot != null) RecordConfirmed(root.Client.ConfirmedSnapshot);
    }

    public void Unbind()
    {
        Disconnect();
        root = null;
    }

    private void Disconnect()
    {
        if (thrownItems == null) return;
        root.Client.StateConfirmed -= RecordConfirmed;
        root.Client.SnapshotRestoring -= Clear;
        root.WorldChanged -= WorldChanged;
        root.Views.BattleCueLibrary = null;
        Clear();
        circles.Dispose();
        circles = null;
        thrownItems = null;
        smoke = null;
    }

    private void OnDisable() => Disconnect();
    private void WorldChanged(SimulationWorld value) => Clear();

    private void RecordConfirmed(WorldSnapshot snapshot)
    {
        try { thrownItems.RecordConfirmed(snapshot); }
        catch (Exception error)
        {
            // 表现资源异常不应中断战斗连接的确认回调。
            Debug.LogException(error, this);
            Clear();
        }
    }

    private void LateUpdate()
    {
        if (thrownItems == null) return;
        WorldSnapshot snapshot = root.Client.ConfirmedSnapshot;
        circles.Update(snapshot, root.Battle.Circle);
        thrownItems.Update(snapshot);
        smoke.Update(snapshot, thrownItems.ActiveSmoke);
    }

    private void Clear()
    {
        smoke.Clear();
        thrownItems.Clear();
        circles.Hide();
    }

    internal static Vector3 SmokeDirection(int index) => ThrownItemEffects.SmokeDirection(index);
    internal static float SmokeAlpha(float density) => ThrownItemEffects.SmokeAlpha(density);
    internal static bool SegmentIntersectsSmoke(Vector3 from, Vector3 to, Vector3 center, float radius, float height) =>
        SmokeOcclusion.SegmentIntersectsSmoke(from, to, center, radius, height);
}
