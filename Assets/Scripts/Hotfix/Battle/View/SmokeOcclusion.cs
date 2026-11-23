using System.Collections.Generic;
using UnityEngine;
using Zelda.Simulation.Battle;
using Zelda.Simulation.Snapshots;

internal sealed class SmokeOcclusion
{
    private readonly ActorViews views;
    private readonly float height;
    private Camera camera;
    private HashSet<long> obscured = new();
    private HashSet<long> nextObscured = new();

    public SmokeOcclusion(ActorViews views, float height)
    {
        this.views = views;
        this.height = height;
    }

    public void Update(WorldSnapshot snapshot, IReadOnlyList<(Vector3 Center, float Radius)> smoke)
    {
        if (camera == null || !camera.isActiveAndEnabled) camera = Camera.main;
        nextObscured.Clear();
        if (snapshot != null && camera != null && snapshot.Match.Phase != BattleMatchPhase.Finished
            && snapshot.Match.Phase != BattleMatchPhase.Cancelled && smoke.Count != 0)
        {
            Vector3 from = camera.transform.position;
            foreach (ActorSnapshot actor in snapshot.Actors)
            {
                if (!views.TryGetView(actor.ActorId, out ActorView view)
                    || !view.TryGetComponent<PlayerView>(out _)) continue;
                Vector3 to = view.transform.position + Vector3.up;
                foreach (var column in smoke)
                {
                    if (!SegmentIntersectsSmoke(from, to, column.Center, column.Radius, height)) continue;
                    views.SetObscured(actor.ActorId, true);
                    nextObscured.Add(actor.ActorId);
                    break;
                }
            }
        }
        foreach (long id in obscured)
            if (!nextObscured.Contains(id)) views.SetObscured(id, false);
        (obscured, nextObscured) = (nextObscured, obscured);
    }

    public void Clear()
    {
        foreach (long id in obscured) views.SetObscured(id, false);
        obscured.Clear();
        nextObscured.Clear();
        camera = null;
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
}
