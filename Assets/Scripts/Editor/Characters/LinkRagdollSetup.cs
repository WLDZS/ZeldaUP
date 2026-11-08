using System.Linq;
using MagicaCloth2;
using UnityEditor;
using UnityEngine;

/// <summary>从 Link 的现有模型和布料配置生成独立死亡表现，不向活体骨骼添加刚体。</summary>
public static class LinkRagdollSetup
{
    public const string PlayerPath = "Assets/GameAsset/Characters/Link/Prefabs/LinkPlayer.prefab";
    public const string CorpsePath = "Assets/GameAsset/Characters/Link/Prefabs/LinkRagdoll.prefab";
    private const string ClothCachePath = "Assets/GameAsset/Characters/Link/Cloth/LinkRagdollCloth.asset";

    [MenuItem("Tools/Zelda/角色/配置 Link 死亡布娃娃")]
    public static void Apply()
    {
        var root = PrefabUtility.LoadPrefabContents(PlayerPath);
        try
        {
            root.SetActive(false);
            // PlayerView 先于其必需的 PositionView 移除。
            foreach (var view in root.GetComponentsInChildren<ActorView>(true)) Object.DestroyImmediate(view);
            foreach (var animator in root.GetComponentsInChildren<Animator>(true)) Object.DestroyImmediate(animator);
            foreach (var renderer in root.GetComponentsInChildren<SkinnedMeshRenderer>(true)) renderer.updateWhenOffscreen = true;
            Object.DestroyImmediate(root.transform.Find("CameraTarget").gameObject);

            var bones = root.transform.Find("Link/Link_Rig/Root/Skl_Root").GetComponentsInChildren<Transform>(true);
            Transform Bone(string name) => bones.Single(bone => bone.name == name);
            var pelvis = Body(Bone("Skl_Root"), 12f);
            Box(pelvis.transform, pelvis.transform.position + Vector3.down * 0.045f, new Vector3(0.27f, 0.19f, 0.18f));
            var chest = Body(Bone("Spine_2"), 16f);
            Box(chest.transform, (chest.transform.position + Bone("Neck").position) * 0.5f, new Vector3(0.27f, 0.25f, 0.18f));
            Joint(chest, pelvis, Vector3.up, Vector3.right, -25f, 25f, 30f, 20f);
            var head = Body(Bone("Head"), 4f);
            var headCollider = ColliderObject(head.transform, head.transform.position + Vector3.up * 0.035f, Quaternion.identity)
                .AddComponent<SphereCollider>();
            headCollider.radius = 0.115f;
            Joint(head, chest, Vector3.up, Vector3.right, -50f, 50f, 40f, 30f);

            foreach (string side in new[] { "L", "R" })
            {
                var arm = Limb(Bone("Arm_1_" + side), Bone("Arm_2_" + side), 3f, 0.055f);
                var forearm = Limb(Bone("Arm_2_" + side), Bone("Wrist_" + side), 2f, 0.045f);
                Joint(arm, chest, (forearm.transform.position - arm.transform.position).normalized, Vector3.forward, -55f, 55f, 75f, 65f);
                Joint(forearm, arm, side == "L" ? Vector3.up : Vector3.down, Vector3.forward, -5f, 135f, 10f, 10f);
                var thigh = Limb(Bone("Leg_1_" + side), Bone("Leg_2_" + side), 7f, 0.075f);
                var shin = Limb(Bone("Leg_2_" + side), Bone("Ankle_" + side), 4f, 0.06f);
                Joint(thigh, pelvis, Vector3.down, Vector3.right, -35f, 35f, 55f, 45f);
                Joint(shin, thigh, Vector3.right, Vector3.forward, -5f, 135f, 10f, 10f);
            }
            var cache = AssetDatabase.LoadAssetAtPath<PreBuildScriptableObject>(ClothCachePath);
            if (cache == null)
            {
                cache = ScriptableObject.CreateInstance<PreBuildScriptableObject>();
                AssetDatabase.CreateAsset(cache, ClothCachePath);
            }
            foreach (var cloth in root.GetComponentsInChildren<MagicaCloth>(true))
            {
                // 在绑定姿态构建拓扑；死亡姿态可能让绘制选择区域裁掉袖子代理的来源顶点。
                var data = cloth.GetSerializeData2().preBuildData;
                data.preBuildScriptableObject = cache;
                data.buildId = Hash128.Compute(AnimationUtility.CalculateTransformPath(cloth.transform, root.transform)).ToString();
                var result = PreBuildDataCreation.CreatePreBuildData(cloth, false);
                if (result.IsFaild()) throw new System.InvalidOperationException(result.GetResultString());
                data.enabled = true;
            }
            AssetDatabase.SaveAssetIfDirty(cache);
            root.name = "LinkRagdoll";
            PrefabUtility.SaveAsPrefabAsset(root, CorpsePath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }

        root = PrefabUtility.LoadPrefabContents(PlayerPath);
        try
        {
            var view = root.GetComponent<RagdollView>();
            if (view == null) view = root.AddComponent<RagdollView>();
            var serialized = new SerializedObject(view);
            serialized.FindProperty("corpsePrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(CorpsePath);
            serialized.FindProperty("visualRoot").objectReferenceValue = root.transform.Find("Link");
            serialized.FindProperty("lifetime").floatValue = 10f;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, PlayerPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        Debug.Log("Link 死亡布娃娃已配置：11 个身体刚体，客户端显示 10 秒后清理。");
    }

    private static Rigidbody Body(Transform bone, float mass)
    {
        var body = bone.gameObject.AddComponent<Rigidbody>();
        body.mass = mass;
        body.linearDamping = 0.15f;
        body.angularDamping = 0.6f;
        body.maxAngularVelocity = 12f;
        body.solverIterations = 12;
        body.solverVelocityIterations = 6;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        return body;
    }

    private static Rigidbody Limb(Transform start, Transform end, float mass, float radius)
    {
        var body = Body(start, mass);
        Vector3 delta = end.position - start.position;
        var collider = ColliderObject(start, (start.position + end.position) * 0.5f,
            Quaternion.FromToRotation(Vector3.up, delta.normalized)).AddComponent<CapsuleCollider>();
        collider.direction = 1;
        collider.radius = radius;
        collider.height = delta.magnitude + radius * 2f;
        return body;
    }

    private static void Box(Transform bone, Vector3 center, Vector3 size)
        => ColliderObject(bone, center, Quaternion.identity).AddComponent<BoxCollider>().size = size;

    private static GameObject ColliderObject(Transform bone, Vector3 position, Quaternion rotation)
    {
        var instance = new GameObject("RagdollCollider");
        instance.transform.SetParent(bone, false);
        instance.transform.SetPositionAndRotation(position, rotation);
        return instance;
    }

    private static void Joint(Rigidbody body, Rigidbody parent, Vector3 axis, Vector3 swing,
        float low, float high, float swing1, float swing2)
    {
        var joint = body.gameObject.AddComponent<CharacterJoint>();
        joint.connectedBody = parent;
        joint.autoConfigureConnectedAnchor = false;
        joint.anchor = Vector3.zero;
        joint.connectedAnchor = parent.transform.InverseTransformPoint(body.transform.position);
        joint.axis = body.transform.InverseTransformDirection(axis);
        joint.swingAxis = body.transform.InverseTransformDirection(swing);
        joint.lowTwistLimit = new SoftJointLimit { limit = low };
        joint.highTwistLimit = new SoftJointLimit { limit = high };
        joint.swing1Limit = new SoftJointLimit { limit = swing1 };
        joint.swing2Limit = new SoftJointLimit { limit = swing2 };
        joint.enableProjection = true;
        joint.projectionDistance = 0.03f;
        joint.projectionAngle = 10f;
        joint.enablePreprocessing = false;
        joint.enableCollision = false;
    }
}
