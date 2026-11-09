using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using Zelda.Simulation.Components;
using Zelda.Simulation.Math;
using Zelda.Simulation.World;

/// <summary>独立的客户端尸体物理场景；只读取共享地形，不把结果写回模拟。</summary>
public sealed class RagdollWorld : IDisposable
{
    private const float Step = 1f / 64f;
    private readonly SimulationWorld world;
    private readonly List<(GameObject Body, float Remaining)> bodies = new List<(GameObject, float)>();
    private readonly Dictionary<long, GameObject> obstacles = new Dictionary<long, GameObject>();
    private Scene scene;
    private PhysicsScene physics;
    private float accumulated;

    public RagdollWorld(SimulationWorld world) => this.world = world;

    public GameObject Spawn(GameObject prefab, Transform source, float lifetime, Vector3 velocity, Transform weapon = null)
    {
        if (!scene.IsValid())
        {
            scene = SceneManager.CreateScene("Ragdolls " + Guid.NewGuid().ToString("N"),
                new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            physics = scene.GetPhysicsScene();
        }
        RefreshObstacles();

        GameObject corpse = UnityEngine.Object.Instantiate(prefab);
        corpse.name = source.name + " Corpse";
        SceneManager.MoveGameObjectToScene(corpse, scene);
        corpse.transform.SetPositionAndRotation(source.position, source.rotation);
        corpse.transform.localScale = source.lossyScale;
        if (weapon != null)
        {
            // 活体拔剑后武器已经换到手部，先恢复同一挂点，再按相同层级复制姿态。
            Transform copy = corpse.GetComponentsInChildren<Transform>(true).First(bone => bone.name == weapon.name);
            var path = new Stack<string>();
            for (Transform parent = weapon.parent; parent != source; parent = parent.parent) path.Push(parent.name);
            copy.SetParent(corpse.transform.Find(string.Join("/", path)), false);
        }
        CopyPose(source, corpse.transform);
        // 动画会改变脊柱等中间骨姿态，连接点以这次死亡姿态为准，避免激活时被拉回绑定姿态。
        foreach (CharacterJoint joint in corpse.GetComponentsInChildren<CharacterJoint>(true))
            joint.connectedAnchor = joint.connectedBody.transform.InverseTransformPoint(joint.transform.TransformPoint(joint.anchor));
        corpse.SetActive(true);
        foreach (Rigidbody body in corpse.GetComponentsInChildren<Rigidbody>())
        {
            body.isKinematic = false;
            body.linearVelocity = velocity;
            body.WakeUp();
        }
        Physics.SyncTransforms();
        bodies.Add((corpse, lifetime));
        return corpse;
    }

    public void Update(float deltaTime)
    {
        for (int i = bodies.Count - 1; i >= 0; i--)
        {
            var entry = bodies[i];
            entry.Remaining -= deltaTime;
            if (entry.Body == null || entry.Remaining <= 0f)
            {
                Release(entry.Body);
                bodies.RemoveAt(i);
            }
            else bodies[i] = entry;
        }
        if (bodies.Count == 0)
        {
            accumulated = 0f;
            return;
        }
        // 卡顿后不追算无限物理步；尸体的十秒寿命仍按实际显示时间计算。
        accumulated = Mathf.Min(accumulated + deltaTime, Step * 8);
        while (accumulated >= Step)
        {
            physics.Simulate(Step);
            accumulated -= Step;
        }
    }

    private void RefreshObstacles()
    {
        var present = new HashSet<long>();
        foreach (var actor in world.Actors)
        {
            BoxColliderComp box = actor.Components.Get<BoxColliderComp>();
            if (box == null || !box.Enabled) continue;
            present.Add(actor.Id);
            if (!obstacles.TryGetValue(actor.Id, out GameObject obstacle))
            {
                obstacle = new GameObject("Corpse Ground " + actor.Id);
                SceneManager.MoveGameObjectToScene(obstacle, scene);
                obstacle.AddComponent<BoxCollider>();
                obstacles.Add(actor.Id, obstacle);
            }
            var shape = box.Shape;
            FixQuaternion rotation = shape.Rotation;
            obstacle.transform.SetPositionAndRotation(ToVector(shape.Center),
                new Quaternion(rotation.X.ToFloat(), rotation.Y.ToFloat(), rotation.Z.ToFloat(), rotation.W.ToFloat()));
            obstacle.GetComponent<BoxCollider>().size = ToVector(shape.HalfExtents) * 2f;
        }
        var removed = new List<long>();
        foreach (var entry in obstacles)
            if (!present.Contains(entry.Key))
            {
                Release(entry.Value);
                removed.Add(entry.Key);
            }
        foreach (long id in removed) obstacles.Remove(id);
    }

    private static void CopyPose(Transform source, Transform target)
    {
        // 两个预制体共用模型层级；缺少的节点是尸体中移除的相机等非模型节点。
        foreach (Transform child in target)
        {
            Transform original = source.Find(child.name);
            if (original == null) continue;
            child.gameObject.SetActive(original.gameObject.activeSelf);
            child.SetLocalPositionAndRotation(original.localPosition, original.localRotation);
            child.localScale = original.localScale;
            CopyPose(original, child);
        }
    }

    public void Dispose()
    {
        foreach (var entry in bodies) Release(entry.Body);
        bodies.Clear();
        foreach (GameObject obstacle in obstacles.Values) Release(obstacle);
        obstacles.Clear();
        accumulated = 0f;
        if (!scene.IsValid()) return;
#if UNITY_EDITOR
        if (!Application.isPlaying) UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene, true);
        else
#endif
            SceneManager.UnloadSceneAsync(scene);
        scene = default;
    }

    private static Vector3 ToVector(FixVector3 value) =>
        new Vector3(value.X.ToFloat(), value.Y.ToFloat(), value.Z.ToFloat());

    private static void Release(GameObject value)
    {
        if (value == null) return;
        value.SetActive(false);
        if (Application.isPlaying) UnityEngine.Object.Destroy(value);
        else UnityEngine.Object.DestroyImmediate(value);
    }
}
