using System;
using UnityEngine;
using MagicaCloth2;

/// <summary>将低模布料代理的三角形变形写回原衣骨，保留原服装蒙皮。</summary>
public sealed class ClothProxyDriver : MonoBehaviour
{
    [Serializable]
    public struct BonePose
    {
        public Transform Bone;
        public Vector3 LocalPosition;
        public Quaternion LocalRotation;
    }

    [Serializable]
    public struct Binding
    {
        public Transform Bone;
        public int A, B, C;
        public Matrix4x4 RestFrameToBone;
    }

    [Serializable]
    public sealed class Group
    {
        public MagicaCloth Cloth;
        public int SourceCount;
        public Binding[] Bindings = Array.Empty<Binding>();
        [NonSerialized] public int[] SourceToProxy;
        [NonSerialized] public Vector3[] Positions;
        [NonSerialized] public VirtualMesh SourceMesh;
    }

    public ClothPoseDriver PoseDriver;
    public BonePose[] ClothBones = Array.Empty<BonePose>();
    public Group[] Groups = Array.Empty<Group>();

    private void OnEnable()
    {
        MagicaManager.OnPreSimulation += Prepare;
        MagicaManager.OnPostSimulation += WriteBones;
    }

    private void OnDisable()
    {
        MagicaManager.OnPreSimulation -= Prepare;
        MagicaManager.OnPostSimulation -= WriteBones;
        Restore();
    }

    public void Restore()
    {
        foreach (var rest in ClothBones)
        {
            rest.Bone.localPosition = rest.LocalPosition;
            rest.Bone.localRotation = rest.LocalRotation;
        }
    }

    private void Prepare()
    {
        Restore();
        PoseDriver.ApplyPose();
    }

    private void WriteBones()
    {
        foreach (var group in Groups)
        {
            if (!group.Cloth.IsValid()) continue;
            var process = group.Cloth.Process;
            if (!process.IsRunning()) continue;
            var team = MagicaManager.Team.GetTeamDataRef(process.TeamId);
            if (!team.IsProcess) continue;
            var mesh = process.ProxyMeshContainer.shareVirtualMesh;
            if (!ReferenceEquals(group.SourceMesh, mesh)) BuildMap(group, mesh);

            int first = team.proxyCommonChunk.startIndex;
            for (int i = 0; i < group.SourceCount; i++)
                group.Positions[i] = (Vector3)MagicaManager.VMesh.positions[first + group.SourceToProxy[i]];

            foreach (var binding in group.Bindings)
            {
                var a = group.Positions[binding.A];
                var b = group.Positions[binding.B];
                var c = group.Positions[binding.C];
                if (Vector3.Cross(b - a, c - a).sqrMagnitude < 1e-12f) continue;
                var output = TriangleMatrix(a, b, c) * binding.RestFrameToBone;
                binding.Bone.SetPositionAndRotation(output.GetColumn(3), output.rotation);
            }
        }
    }

    private static void BuildMap(Group group, VirtualMesh mesh)
    {
        var indices = new int[group.SourceCount];
        for (int i = 0; i < indices.Length; i++) indices[i] = -1;
        if (mesh.joinIndices.IsCreated)
        {
            // 插件合并重合顶点后会重排 referenceIndices；joinIndices 才保留完整的来源到粒子映射。
            if (mesh.joinIndices.Length != indices.Length)
                throw new InvalidOperationException("布料代理的来源顶点数量与模拟映射不一致。");
            for (int i = 0; i < indices.Length; i++) indices[i] = mesh.joinIndices[i];
        }
        else
        {
            for (int i = 0; i < mesh.VertexCount; i++)
            {
                int source = mesh.referenceIndices[i];
                if (source < 0 || source >= indices.Length)
                    throw new InvalidOperationException("布料代理包含来源范围之外的顶点。");
                indices[source] = i;
            }
        }
        for (int i = 0; i < indices.Length; i++)
            if (indices[i] < 0 || indices[i] >= mesh.VertexCount)
                throw new InvalidOperationException("布料代理的来源顶点无法映射到模拟网格。");
        group.SourceToProxy = indices;
        group.Positions = new Vector3[group.SourceCount];
        group.SourceMesh = mesh;
    }

    // 原资源 reference pose 与 localBoneTransforms 已验证此三角形坐标系；
    // Unity 提取旋转并保留原骨 scale，不等同于移植 Havok 的完整动态算子。
    public static Matrix4x4 TriangleMatrix(Vector3 a, Vector3 b, Vector3 c)
    {
        var center = (a + b + c) / 3;
        var x = a - center;
        var y = b - center;
        var z = Vector3.Cross(x, y);
        var frame = Matrix4x4.identity;
        frame.SetColumn(0, new Vector4(x.x, x.y, x.z, 0));
        frame.SetColumn(1, new Vector4(y.x, y.y, y.z, 0));
        frame.SetColumn(2, new Vector4(z.x, z.y, z.z, 0));
        frame.SetColumn(3, new Vector4(center.x, center.y, center.z, 1));
        return frame;
    }
}
