using System;
using System.Collections.Generic;
using System.Threading;
using Unity.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using Zelda.Simulation.Configs;

/// <summary>独立的客户端武器落地展示；只读取共享地形，不创建逻辑物品或回写物理结果。</summary>
[ExecuteAlways, DisallowMultipleComponent]
public sealed class GroundWeaponDropDemo : MonoBehaviour
{
    [Serializable]
    public struct MaterialPair
    {
        public PhysicsMaterial First, Second;
        [Min(0f)] public float StaticFriction, DynamicFriction;
        [Range(0f, 1f)] public float Restitution;
    }

    private const float Step = 1f / 64f;
    private const int MaxSubsteps = 8;
    // PhysX适配：自定义重力会刷新唤醒计数，支撑且低能量持续0.5秒后显式休眠；不是原Havok参数。
    private const float QuietSleepSeconds = 0.5f;

    [SerializeField, InspectorName("共享场景碰撞配置")]
    private TextAsset scenePhysics;
    [SerializeField, InspectorName("落地武器预制体")]
    private GameObject[] prefabs = Array.Empty<GameObject>();
    [SerializeField, InspectorName("地面物理材质")]
    private PhysicsMaterial groundMaterial;
    [SerializeField, InspectorName("原版材质接触参数")]
    private MaterialPair[] materialPairs = Array.Empty<MaterialPair>();
    [SerializeField, InspectorName("重力（米／秒平方）")]
    private Vector3 gravity = new Vector3(0f, -29f, 0f);
    [SerializeField, Min(0f), InspectorName("最大线速度（米／秒）")]
    private float maxLinearVelocity = 90f;
    [SerializeField, Min(0f), InspectorName("最大角速度（弧度／秒）")]
    private float maxAngularVelocity = 100f;
    [SerializeField, Min(0f), InspectorName("休眠单位质量动能阈值")]
    private float sleepThreshold = 0.005f;
    [SerializeField, Min(0.1f), InspectorName("排列间距（米）")]
    private float spacing = 3f;
    [SerializeField, Min(0f), InspectorName("掉落高度（米）")]
    private float dropHeight = 2f;
    [SerializeField, InspectorName("初始旋转（度）")]
    private Vector3 initialEuler = new Vector3(28f, 0f, 17f);
    [SerializeField, InspectorName("初始线速度（米／秒）")]
    private Vector3 linearVelocity;
    [SerializeField, InspectorName("初始角速度（弧度／秒）")]
    private Vector3 angularVelocity = new Vector3(1f, 2f, 0.5f);

    private readonly List<Rigidbody> bodies = new List<Rigidbody>();
    private readonly Dictionary<EntityId, EntityId> colliderMaterials = new Dictionary<EntityId, EntityId>();
    private readonly Dictionary<(EntityId First, EntityId Second), MaterialPair> contactMaterials
        = new Dictionary<(EntityId, EntityId), MaterialPair>();
    private readonly Dictionary<EntityId, int> colliderBodies = new Dictionary<EntityId, int>();
    private int[] supported = Array.Empty<int>();
    private float[] quietTimes = Array.Empty<float>();
    private Vector3 supportUp;
    private Scene scene;
    private PhysicsScene physics;
    private float accumulated;
    private long modifiedContactCount;

    public IReadOnlyList<Rigidbody> Bodies => bodies;
    public PhysicsScene PhysicsScene => physics;
    public long ModifiedContactCount => Interlocked.Read(ref modifiedContactCount);
    public Vector3 Gravity => gravity;

    private void OnEnable()
    {
        if (Application.IsPlaying(gameObject)) ResetDrops();
    }

    private void Update()
    {
        if (Application.IsPlaying(gameObject)) Simulate(Time.deltaTime);
    }

    /// <summary>重新生成展示地形和全部武器；编辑器验证也可显式调用，不进入 Play。</summary>
    [ContextMenu("重新掉落全部武器")]
    public void ResetDrops()
    {
        if (scenePhysics == null) throw new InvalidOperationException("武器落地展示需要共享场景碰撞配置。");
        var ground = JsonUtility.FromJson<ScenePhysicsConfig>(scenePhysics.text);
        if (ground == null) throw new InvalidOperationException("共享场景碰撞配置为空。");
        ground.Validate();
        foreach (GameObject prefab in prefabs)
            if (prefab == null || prefab.GetComponent<Rigidbody>() == null)
                throw new InvalidOperationException("落地武器预制体的根节点必须包含 Rigidbody。");

        ClearDrops();
        supported = new int[prefabs.Length];
        quietTimes = new float[prefabs.Length];
        supportUp = gravity.sqrMagnitude > 0f ? -gravity.normalized : Vector3.up;
        foreach (MaterialPair pair in materialPairs)
        {
            if (pair.First == null || pair.Second == null)
                throw new InvalidOperationException("接触参数需要两份物理材质引用。");
            var first = pair.First.GetEntityId();
            var second = pair.Second.GetEntityId();
            contactMaterials.Add((first, second), pair);
            if (!first.Equals(second)) contactMaterials.Add((second, first), pair);
        }
#if UNITY_EDITOR
        if (!Application.isPlaying) scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
        else
#endif
            scene = SceneManager.CreateScene("Ground Weapon Drops " + Guid.NewGuid().ToString("N"),
                new CreateSceneParameters(LocalPhysicsMode.Physics3D));
        physics = scene.GetPhysicsScene();
        foreach (BoxColliderConfig box in ground.Boxes)
        {
            if (!box.Enabled) continue;
            var shape = box.CreateShape(Zelda.Simulation.Math.FixVector3.Zero);
            var obstacle = new GameObject("Weapon Ground");
            SceneManager.MoveGameObjectToScene(obstacle, scene);
            obstacle.transform.SetPositionAndRotation(PhysicsGizmos.Vector(shape.Center), PhysicsGizmos.Rotation(shape.Rotation));
            var collider = obstacle.AddComponent<BoxCollider>();
            collider.size = PhysicsGizmos.Vector(shape.HalfExtents) * 2f;
            collider.sharedMaterial = groundMaterial;
            CacheCollider(collider);
        }

        int columns = Mathf.CeilToInt(Mathf.Sqrt(prefabs.Length));
        int rows = columns == 0 ? 0 : Mathf.CeilToInt(prefabs.Length / (float)columns);
        Quaternion rotation = transform.rotation * Quaternion.Euler(initialEuler);
        for (int i = 0; i < prefabs.Length; i++)
        {
            var offset = new Vector3((i % columns - (columns - 1) * 0.5f) * spacing, 0f,
                (i / columns - (rows - 1) * 0.5f) * spacing);
            Vector3 position = transform.position + transform.rotation * offset + Vector3.up * dropHeight;
            GameObject weapon = Instantiate(prefabs[i], position, rotation);
            SceneManager.MoveGameObjectToScene(weapon, scene);
            var body = weapon.GetComponent<Rigidbody>();
            // Unity7不将这些Rigidbody参数写入prefab，由持久化的展示配置在实例边界应用。
            body.maxLinearVelocity = maxLinearVelocity;
            body.maxAngularVelocity = maxAngularVelocity;
            body.sleepThreshold = sleepThreshold;
            body.linearVelocity = linearVelocity;
            body.angularVelocity = angularVelocity;
            body.WakeUp();
            bodies.Add(body);
            foreach (Collider collider in weapon.GetComponentsInChildren<Collider>(true)) CacheCollider(collider, i);
        }
        Physics.SyncTransforms();
        Physics.ContactModifyEvent += ModifyContacts;
        Physics.ContactModifyEventCCD += ModifyContacts;
    }

    private void CacheCollider(Collider collider, int bodyIndex = -1)
    {
        collider.hasModifiableContacts = true;
        colliderMaterials.Add(collider.GetEntityId(), collider.sharedMaterial == null ? default : collider.sharedMaterial.GetEntityId());
        if (bodyIndex >= 0) colliderBodies.Add(collider.GetEntityId(), bodyIndex);
    }

    private void ModifyContacts(PhysicsScene contactScene, NativeArray<ModifiableContactPair> pairs)
    {
        if (!contactScene.Equals(physics)) return;
        foreach (ModifiableContactPair pair in pairs)
        {
            EntityId colliderId = pair.colliderInstanceID;
            EntityId otherColliderId = pair.otherColliderInstanceID;
            for (int i = 0; i < pair.contactCount; i++)
            {
                Vector3 normal = pair.GetNormal(i); // 接触法线指向first。
                if (Vector3.Dot(normal, supportUp) > 0.5f && colliderBodies.TryGetValue(colliderId, out int firstBody))
                    Interlocked.Exchange(ref supported[firstBody], 1);
                if (Vector3.Dot(-normal, supportUp) > 0.5f && colliderBodies.TryGetValue(otherColliderId, out int secondBody))
                    Interlocked.Exchange(ref supported[secondBody], 1);
            }
            if (!colliderMaterials.TryGetValue(colliderId, out EntityId first)
                || !colliderMaterials.TryGetValue(otherColliderId, out EntityId second)
                || !contactMaterials.TryGetValue((first, second), out MaterialPair material)) continue;
            for (int i = 0; i < pair.contactCount; i++)
            {
                pair.SetStaticFriction(i, material.StaticFriction);
                pair.SetDynamicFriction(i, material.DynamicFriction);
                pair.SetBounciness(i, material.Restitution);
            }
            Interlocked.Add(ref modifiedContactCount, pair.contactCount);
        }
    }

    /// <summary>以64Hz推进独立物理场景；每次最多追算8步，不改变全局物理时钟。</summary>
    public void Simulate(float deltaTime)
    {
        if (deltaTime < 0f || float.IsNaN(deltaTime) || float.IsInfinity(deltaTime))
            throw new ArgumentOutOfRangeException(nameof(deltaTime));
        if (!scene.IsValid() || !scene.isLoaded) return;
        accumulated = Mathf.Min(accumulated + deltaTime, Step * MaxSubsteps);
        while (accumulated >= Step)
        {
            for (int i = 0; i < bodies.Count; i++)
            {
                Rigidbody body = bodies[i];
                Interlocked.Exchange(ref supported[i], 0);
                if (!body.isKinematic && !body.IsSleeping()) body.AddForce(gravity, ForceMode.Acceleration);
            }
            physics.Simulate(Step);
            for (int i = 0; i < bodies.Count; i++)
            {
                Rigidbody body = bodies[i];
                Vector3 angular = Quaternion.Inverse(body.rotation * body.inertiaTensorRotation) * body.angularVelocity;
                Vector3 inertia = body.inertiaTensor;
                float energy = 0.5f * (body.linearVelocity.sqrMagnitude
                    + Vector3.Dot(Vector3.Scale(inertia, angular), angular) / body.mass);
                quietTimes[i] = !body.isKinematic && !body.IsSleeping() && Volatile.Read(ref supported[i]) != 0
                    && energy < body.sleepThreshold ? quietTimes[i] + Step : 0f;
                if (quietTimes[i] >= QuietSleepSeconds) { body.Sleep(); quietTimes[i] = 0f; }
            }
            accumulated -= Step;
        }
    }

    private void OnDisable() => ClearDrops();
    private void OnDestroy() => ClearDrops();

    private void ClearDrops()
    {
        Physics.ContactModifyEvent -= ModifyContacts;
        Physics.ContactModifyEventCCD -= ModifyContacts;
        colliderMaterials.Clear();
        contactMaterials.Clear();
        colliderBodies.Clear();
        supported = Array.Empty<int>();
        quietTimes = Array.Empty<float>();
        Interlocked.Exchange(ref modifiedContactCount, 0);
        bodies.Clear();
        accumulated = 0f;
        if (scene.IsValid() && scene.isLoaded)
        {
            foreach (GameObject value in scene.GetRootGameObjects()) value.SetActive(false);
#if UNITY_EDITOR
            if (!Application.isPlaying) UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
            else
#endif
                SceneManager.UnloadSceneAsync(scene);
        }
        scene = default;
        physics = default;
    }
}
