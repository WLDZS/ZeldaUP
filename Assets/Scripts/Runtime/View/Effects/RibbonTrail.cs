using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>由两端挂点的世界空间历史生成带状尾迹；采样与求值时间均由调用方提供。</summary>
public sealed class RibbonTrail : IDisposable
{
    private readonly struct SamplePoint
    {
        public readonly float Time;
        public readonly Vector3 Start, End;
        public SamplePoint(float time, Vector3 start, Vector3 end) { Time = time; Start = start; End = end; }
    }

    private readonly List<SamplePoint> samples = new List<SamplePoint>();
    private readonly List<Vector3> vertices = new List<Vector3>();
    private readonly List<Color> colors = new List<Color>();
    private readonly List<Vector2> uvs = new List<Vector2>();
    private readonly List<int> triangles = new List<int>();
    private readonly Mesh mesh;
    private readonly Color color;
    private readonly float lifetime;
    private bool emitting = true;
    public GameObject Instance { get; private set; }
    public bool IsFinished => Instance == null || (!emitting && samples.Count == 0);

    public RibbonTrail(Transform sceneAnchor, Material material, Color color, float lifetime)
    {
        this.color = color;
        this.lifetime = Mathf.Max(0.01f, lifetime);
        Instance = new GameObject("Ribbon Trail") { hideFlags = HideFlags.DontSave };
        // 顶点已经是世界坐标，不能再挂到骨骼下面进行第二次变换。
        SceneManager.MoveGameObjectToScene(Instance, sceneAnchor.gameObject.scene);
        mesh = new Mesh { name = "Ribbon Trail", hideFlags = HideFlags.DontSave };
        mesh.MarkDynamic();
        Instance.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = Instance.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }

    public void Sample(float time, Vector3 start, Vector3 end)
    {
        if (!emitting || Instance == null) return;
        if (samples.Count > 0)
        {
            SamplePoint previous = samples[samples.Count - 1];
            if (time < previous.Time) samples.Clear();
            else if (time == previous.Time)
            {
                samples[samples.Count - 1] = new SamplePoint(time, start, end);
                return;
            }
            else if ((start - previous.Start).sqrMagnitude + (end - previous.End).sqrMagnitude < 0.00000001f)
                return;
        }
        samples.Add(new SamplePoint(time, start, end));
        // 限制极高刷新率下的瞬时存储，时长仍由外部时间决定。
        if (samples.Count > 256) samples.RemoveAt(0);
    }

    public void Finish(float time)
    {
        emitting = false;
        Evaluate(time);
    }

    public void Reset()
    {
        samples.Clear();
        emitting = true;
        mesh.Clear();
    }

    /// <returns>仍在发射或仍有尚未消退的历史。</returns>
    public bool Evaluate(float time)
    {
        if (Instance == null) return false;
        while (samples.Count > 0 && time - samples[0].Time >= lifetime) samples.RemoveAt(0);
        mesh.Clear();
        vertices.Clear(); colors.Clear(); uvs.Clear(); triangles.Clear();
        for (int i = 0; i < samples.Count; i++)
        {
            SamplePoint sample = samples[i];
            Color faded = color;
            faded.a *= Mathf.Clamp01(1f - (time - sample.Time) / lifetime);
            vertices.Add(sample.Start); vertices.Add(sample.End);
            colors.Add(faded); colors.Add(faded);
            float u = samples.Count <= 1 ? 0f : i / (float)(samples.Count - 1);
            uvs.Add(new Vector2(u, 0f)); uvs.Add(new Vector2(u, 1f));
            if (i == 0) continue;
            int previous = (i - 1) * 2;
            triangles.Add(previous); triangles.Add(previous + 1); triangles.Add(previous + 2);
            triangles.Add(previous + 1); triangles.Add(previous + 3); triangles.Add(previous + 2);
        }
        mesh.SetVertices(vertices); mesh.SetColors(colors); mesh.SetUVs(0, uvs); mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        return !IsFinished;
    }

    public void Dispose()
    {
        if (Instance == null) return;
        samples.Clear();
        if (Application.isPlaying)
        { UnityEngine.Object.Destroy(Instance); UnityEngine.Object.Destroy(mesh); }
        else
        { UnityEngine.Object.DestroyImmediate(Instance); UnityEngine.Object.DestroyImmediate(mesh); }
        Instance = null;
    }
}
