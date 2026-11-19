using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>由原版动画剑光数据或两端挂点历史生成尾迹；采样与求值时间均由调用方提供。</summary>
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
    private readonly List<Vector3> normals = new List<Vector3>();
    private readonly List<int> triangles = new List<int>();
    private readonly List<int>[] nativeTriangles;
    private readonly Mesh mesh;
    private readonly Material[] materials;
    private readonly Color color;
    private readonly float lifetime;
    private readonly int layerCount;
    private SwordBlurData.Animation animation;
    private Matrix4x4 basis;
    private float sourceFrame, currentTime, finishedTime;
    private bool emitting = true;
    public GameObject Instance { get; private set; }
    public bool IsFinished => Instance == null || (!emitting && (animation != null
        ? currentTime - finishedTime >= lifetime : samples.Count == 0));

    public RibbonTrail(Transform sceneAnchor, Material material, Color color, float lifetime)
        : this(sceneAnchor, new[] { material }, color, lifetime) { }

    public RibbonTrail(Transform sceneAnchor, Material[] materials, Color color, float lifetime)
    {
        this.color = color;
        this.lifetime = Mathf.Max(0.01f, lifetime);
        this.materials = materials;
        layerCount = materials.Length;
        nativeTriangles = new List<int>[layerCount];
        for (int layer = 0; layer < layerCount; layer++) nativeTriangles[layer] = new List<int>();
        Instance = new GameObject("Ribbon Trail") { hideFlags = HideFlags.DontSave };
        // 顶点已经是世界坐标，不能再挂到骨骼下面进行第二次变换。
        SceneManager.MoveGameObjectToScene(Instance, sceneAnchor.gameObject.scene);
        mesh = new Mesh { name = "Ribbon Trail", hideFlags = HideFlags.DontSave };
        mesh.MarkDynamic();
        Instance.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = Instance.AddComponent<MeshRenderer>();
        renderer.sharedMaterials = materials;
        var properties = new MaterialPropertyBlock();
        properties.SetVector("_TrailRandom", new Vector4(UnityEngine.Random.value, UnityEngine.Random.value, 0f, 0f));
        renderer.SetPropertyBlock(properties);
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }

    public void Sample(float time, Vector3 start, Vector3 end)
    {
        if (!emitting || Instance == null || animation != null) return;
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

    /// <summary>更新原版动画帧与当前 SwingBaseBone 基底；Finish 后保持最后一次状态。</summary>
    public void SetAnimation(SwordBlurData.Animation data, float sourceFrame, Matrix4x4 basis, float time)
    {
        if (!emitting || Instance == null) return;
        animation = data;
        this.sourceFrame = sourceFrame;
        this.basis = basis;
        currentTime = time;
    }

    public void Finish(float time)
    {
        if (emitting) { emitting = false; finishedTime = time; }
        Evaluate(time);
    }

    public void Reset()
    {
        samples.Clear();
        animation = null;
        basis = Matrix4x4.identity;
        sourceFrame = currentTime = finishedTime = 0f;
        emitting = true;
        mesh.Clear();
    }

    /// <returns>仍在发射或仍有尚未消退的历史。</returns>
    public bool Evaluate(float time)
    {
        if (Instance == null) return false;
        currentTime = time;
        while (samples.Count > 0 && time - samples[0].Time >= lifetime) samples.RemoveAt(0);
        mesh.Clear();
        vertices.Clear(); colors.Clear(); uvs.Clear(); normals.Clear(); triangles.Clear();
        foreach (var indices in nativeTriangles) indices.Clear();
        if (animation != null) BuildNative();
        else for (int i = 0; i < samples.Count; i++)
        {
            SamplePoint sample = samples[i];
            Color faded = color;
            faded.a *= Mathf.Clamp01(1f - (time - sample.Time) / lifetime);
            vertices.Add(sample.Start); vertices.Add(sample.End);
            colors.Add(faded); colors.Add(faded);
            float v = samples.Count <= 1 ? 1f : 1f - i / (float)(samples.Count - 1);
            uvs.Add(new Vector2(0f, v)); uvs.Add(new Vector2(1f, v));
            if (i == 0) continue;
            int previous = (i - 1) * 2;
            triangles.Add(previous); triangles.Add(previous + 1); triangles.Add(previous + 2);
            triangles.Add(previous + 1); triangles.Add(previous + 3); triangles.Add(previous + 2);
        }
        mesh.SetVertices(vertices); mesh.SetColors(colors); mesh.SetUVs(0, uvs);
        mesh.subMeshCount = layerCount;
        for (int layer = 0; layer < layerCount; layer++)
            mesh.SetTriangles(animation != null ? nativeTriangles[layer] : triangles, layer);
        if (animation != null) { mesh.SetUVs(1, uvs); mesh.SetNormals(normals); }
        else mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return !IsFinished;
    }

    private void BuildNative()
    {
        if (IsFinished || sourceFrame < animation.StartFrame || sourceFrame > animation.EndFrame) return;
        int count = animation.WeaponFrames.Length;
        Color faded = color;
        // 原版发射几何没有逐点 age alpha；窗口结束后的全局尾衰是 Unity 生命周期适配。
        if (!emitting) faded.a *= Mathf.Clamp01(1f - (currentTime - finishedTime) / lifetime);
        Vector3 normal = basis.MultiplyVector(Vector3.forward).normalized;
        for (int layer = 0; layer < layerCount; layer++)
        {
            Vector4 parameters = materials[layer].GetVector("_SwordBlurParams");
            int end = Mathf.Min((int)(Mathf.Max(sourceFrame - animation.StartFrame + parameters.z, 0f) * 10f), count - 1);
            int start = Mathf.Max(end - (int)(parameters.y * 10f), 0);
            int length = end - start;
            if (length <= 1) continue;
            int baseIndex = start + Mathf.Clamp(length - (int)(parameters.z * 10f), 0, count - 1);
            baseIndex = Mathf.Clamp(baseIndex, 0, animation.BaseFrames.Length - 1);
            Matrix4x4 space = basis * animation.BaseFrames[baseIndex].inverse;
            int firstVertex = vertices.Count;
            for (int i = 0; i < length; i++)
            {
                Matrix4x4 matrix = space * animation.WeaponFrames[start + i];
                vertices.Add(matrix.MultiplyPoint3x4(Vector3.zero));
                vertices.Add(matrix.MultiplyPoint3x4(Vector3.forward * parameters.x));
                colors.Add(faded); colors.Add(faded);
                normals.Add(normal); normals.Add(normal);
                float v = 1f - i / (float)(length - 1);
                uvs.Add(new Vector2(0f, v)); uvs.Add(new Vector2(1f, v));
                if (i == 0) continue;
                int previous = firstVertex + (i - 1) * 2;
                var indices = nativeTriangles[layer];
                indices.Add(previous); indices.Add(previous + 1); indices.Add(previous + 2);
                indices.Add(previous + 2); indices.Add(previous + 1); indices.Add(previous + 3);
            }
        }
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
