using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Zelda.Editor.Catalogs;

namespace Zelda.Editor.Physics
{
    /// <summary>显式从原 Body 契约生成独立地面展示资源，不修改装备预制体。</summary>
    public static class GroundWeaponAssetBuilder
    {
        private const string Target = "Assets/GameAsset/Weapons/Ground";
        private static string Workspace => Path.GetFullPath(Path.Combine(Application.dataPath, "../.."));
        private static string Research => Path.Combine(Workspace, "work/research/GroundWeapons20261109");

        [MenuItem("Tools/Zelda/物理/重建原版地面武器展示")]
        public static void Rebuild() => Debug.Log(Build());

        public static string Build()
        {
            var plan = JObject.Parse(File.ReadAllText(Path.Combine(Research, "GroundWeaponImportPlan.json")));
            if ((string)plan["coordinateBasis"] != "MirrorX")
                throw new InvalidDataException("地面武器契约必须使用原始坐标和明确的 MirrorX 转换。");
            var defaults = (JObject)plan["adapterDefaults"];
            var weapons = plan["weapons"].Cast<JObject>().Where(w => (bool)w["includeInGroundDemo"]).ToArray();
            float maxLinearVelocity = (float)weapons[0]["maxLinearVelocity"];
            float maxAngularVelocity = (float)weapons[0]["maxAngularVelocity"];
            float sleepThreshold = Parameter(weapons[0], defaults, "sleepThreshold");
            if (weapons.Any(w => (float)w["maxLinearVelocity"] != maxLinearVelocity
                || (float)w["maxAngularVelocity"] != maxAngularVelocity
                || Parameter(w, defaults, "sleepThreshold") != sleepThreshold))
                throw new InvalidDataException("地面展示的公共Motion参数不同，需要分别配置，不能静默覆盖为首件武器。");
            foreach (string folder in new[] { Target, Target + "/Prefabs", Target + "/Meshes", Target + "/PhysicsMaterials" })
                Folder(folder);
            var materials = new Dictionary<string, PhysicsMaterial>(StringComparer.Ordinal);
            var prefabs = new List<GameObject>();
            var rows = new JArray();
            Scene active = SceneManager.GetActiveScene();
            bool wasDirty = active.isDirty;
            Scene preview = EditorSceneManager.NewPreviewScene();
            try
            {
                foreach (JObject weapon in weapons)
                {
                    if ((string)weapon["sourceMotionType"] != "Dynamic")
                        throw new InvalidDataException("自由落体展示仅接受原 Dynamic Body。");
                    string name = (string)weapon["name"];
                    var visual = AssetDatabase.LoadAssetAtPath<GameObject>((string)weapon["sourcePrefab"]);
                    if (visual == null) throw new InvalidDataException("缺少装备资源：" + weapon["sourcePrefab"]);
                    string path = Target + "/Prefabs/" + name + "Ground.prefab";
                    bool existing = AssetDatabase.LoadAssetAtPath<GameObject>(path) != null;
                    GameObject root = existing ? PrefabUtility.LoadPrefabContents(path) : new GameObject(name + "Ground");
                    if (!existing) SceneManager.MoveGameObjectToScene(root, preview);
                    try
                    {
                        root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                        root.transform.localScale = Vector3.one;
                        for (int i = root.transform.childCount - 1; i >= 0; i--)
                            UnityEngine.Object.DestroyImmediate(root.transform.GetChild(i).gameObject);
                        var copy = (GameObject)PrefabUtility.InstantiatePrefab(visual, root.scene);
                        copy.transform.SetParent(root.transform, false);
                        copy.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                        copy.transform.localScale = Vector3.one;
                        foreach (Animator animator in copy.GetComponentsInChildren<Animator>(true))
                        {
                            animator.enabled = false;
                            PrefabUtility.RecordPrefabInstancePropertyModifications(animator);
                        }
                        var shapes = new JArray();
                        int index = 0;
                        foreach (JObject polytope in weapon["polytopes"])
                        {
                            var points = polytope["vertices"].Select(v => Mirror(Vector(v))).ToArray();
                            Mesh generated = Hull(name + "_Body_" + index, points);
                            string meshPath = Target + "/Meshes/" + generated.name + ".asset";
                            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
                            if (mesh == null) { mesh = generated; AssetDatabase.CreateAsset(mesh, meshPath); }
                            else
                            {
                                mesh.Clear(); mesh.vertices = generated.vertices; mesh.triangles = generated.triangles;
                                mesh.RecalculateNormals(); mesh.RecalculateBounds();
                                UnityEngine.Object.DestroyImmediate(generated);
                                EditorUtility.SetDirty(mesh); AssetDatabase.SaveAssetIfDirty(mesh);
                            }
                            var node = ColliderNode(root.transform, "Body " + index++, polytope);
                            var collider = node.AddComponent<MeshCollider>();
                            collider.sharedMesh = mesh;
                            collider.convex = true;
                            collider.hasModifiableContacts = true;
                            collider.sharedMaterial = Material(weapon, defaults, polytope, materials);
                            shapes.Add(new JObject { ["mesh"] = meshPath, ["vertices"] = mesh.vertexCount,
                                ["triangles"] = mesh.triangles.Length / 3, ["sourceMaterials"] = polytope["materialPresets"].DeepClone() });
                        }
                        foreach (JObject capsule in weapon["capsules"])
                        {
                            var node = ColliderNode(root.transform, "Body " + index++, capsule);
                            Vector3 a = Mirror(Vector(capsule["centerA"])), b = Mirror(Vector(capsule["centerB"]));
                            var shape = new GameObject("Capsule"); shape.transform.SetParent(node.transform, false);
                            shape.transform.SetLocalPositionAndRotation((a + b) * .5f, Quaternion.FromToRotation(Vector3.up, b - a));
                            var collider = shape.AddComponent<CapsuleCollider>();
                            collider.hasModifiableContacts = true;
                            collider.direction = 1; collider.radius = (float)capsule["radius"];
                            collider.height = Vector3.Distance(a, b) + collider.radius * 2;
                            collider.sharedMaterial = Material(weapon, defaults, capsule, materials);
                        }
                        var body = root.GetComponent<Rigidbody>();
                        if (body == null) body = root.AddComponent<Rigidbody>();
                        body.isKinematic = false;
                        body.mass = (float)weapon["mass"];
                        body.centerOfMass = Mirror(Vector(weapon["centerOfMass"]));
                        body.linearDamping = Parameter(weapon, defaults, "linearDamping");
                        body.angularDamping = Parameter(weapon, defaults, "angularDamping");
                        body.sleepThreshold = Parameter(weapon, defaults, "sleepThreshold");
                        body.maxLinearVelocity = (float)weapon["maxLinearVelocity"];
                        body.maxAngularVelocity = (float)weapon["maxAngularVelocity"];
                        if (!Mathf.Approximately(Parameter(weapon, defaults, "gravityScale"), 1f))
                            throw new InvalidDataException("当前展示仅支持默认重力倍率1，不静默修改全局重力。");
                        // The isolated demo applies the recovered world gravity
                        // explicitly; never change Unity's project-wide gravity.
                        body.useGravity = false;
                        // Presentation adapter: PhysX CCD avoids tunnelling for thin moving hulls.
                        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                        body.interpolation = RigidbodyInterpolation.None;
                        body.ResetInertiaTensor();
                        Vector3 automaticInertia = body.inertiaTensor;
                        if (weapon["inertiaTensor"].Type != JTokenType.Null)
                        {
                            body.inertiaTensor = Vector(weapon["inertiaTensor"]);
                            var q = weapon["inertiaRotation"];
                            body.inertiaTensorRotation = Mirror(new Quaternion((float)q[0], (float)q[1], (float)q[2], (float)q[3]));
                        }
                        else body.inertiaTensor = Vector3.Scale(automaticInertia, Vector(weapon["sourceInertiaTensorScale"]));
                        PrefabUtility.SaveAsPrefabAsset(root, path);
                        prefabs.Add(AssetDatabase.LoadAssetAtPath<GameObject>(path));
                        rows.Add(new JObject { ["name"] = name, ["actor"] = weapon["actor"].DeepClone(), ["prefab"] = path,
                            ["mass"] = body.mass, ["centerOfMass"] = Array(body.centerOfMass),
                            ["physxBaseInertia"] = Array(automaticInertia), ["adaptedInertia"] = Array(body.inertiaTensor), ["shapes"] = shapes });
                    }
                    finally
                    {
                        if (existing) PrefabUtility.UnloadPrefabContents(root);
                        else UnityEngine.Object.DestroyImmediate(root);
                    }
                }
                var sceneConfig = AssetDatabase.LoadAssetAtPath<TextAsset>(ConfigBuildProcessor.AssetDirectory + "/Worlds/sandBox001.json");
                if (sceneConfig == null) throw new InvalidDataException("缺少 sandBox001 共享地形配置。");
                foreach (string materialName in plan["materialPairs"].SelectMany(p => new[] { (string)p["a"], (string)p["b"] }).Distinct())
                    if (!materials.ContainsKey(materialName)) materials.Add(materialName, MaterialAsset(materialName));
                string demoPath = Target + "/GroundWeaponDemo.prefab";
                bool existingDemo = AssetDatabase.LoadAssetAtPath<GameObject>(demoPath) != null;
                GameObject demo = existingDemo ? PrefabUtility.LoadPrefabContents(demoPath) : new GameObject("GroundWeaponDemo");
                if (!existingDemo) SceneManager.MoveGameObjectToScene(demo, preview);
                try
                {
                    var component = demo.GetComponent<GroundWeaponDropDemo>();
                    if (component == null) component = demo.AddComponent<GroundWeaponDropDemo>();
                    var serialized = new SerializedObject(component);
                    serialized.FindProperty("scenePhysics").objectReferenceValue = sceneConfig;
                    serialized.FindProperty("groundMaterial").objectReferenceValue = materials["Stone"];
                    serialized.FindProperty("gravity").vector3Value = Mirror(Vector(plan["sourceWorldGravity"]));
                    // These Rigidbody properties are not persisted by the
                    // current prefab serializer; the demo applies them on spawn.
                    serialized.FindProperty("maxLinearVelocity").floatValue = maxLinearVelocity;
                    serialized.FindProperty("maxAngularVelocity").floatValue = maxAngularVelocity;
                    serialized.FindProperty("sleepThreshold").floatValue = sleepThreshold;
                    var entries = serialized.FindProperty("prefabs"); entries.arraySize = prefabs.Count;
                    for (int i = 0; i < prefabs.Count; i++) entries.GetArrayElementAtIndex(i).objectReferenceValue = prefabs[i];
                    var pairs = serialized.FindProperty("materialPairs");
                    pairs.arraySize = plan["materialPairs"].Count();
                    for (int i = 0; i < pairs.arraySize; i++)
                    {
                        var source = plan["materialPairs"][i]; var pair = pairs.GetArrayElementAtIndex(i);
                        pair.FindPropertyRelative("First").objectReferenceValue = materials[(string)source["a"]];
                        pair.FindPropertyRelative("Second").objectReferenceValue = materials[(string)source["b"]];
                        pair.FindPropertyRelative("StaticFriction").floatValue = (float)source["staticFriction"];
                        pair.FindPropertyRelative("DynamicFriction").floatValue = (float)source["dynamicFriction"];
                        pair.FindPropertyRelative("Restitution").floatValue = (float)source["restitution"];
                    }
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                    PrefabUtility.SaveAsPrefabAsset(demo, demoPath);
                }
                finally
                {
                    if (existingDemo) PrefabUtility.UnloadPrefabContents(demo);
                    else UnityEngine.Object.DestroyImmediate(demo);
                }
                var report = new JObject { ["weapons"] = rows, ["demo"] = demoPath,
                    ["materialPairs"] = plan["materialPairs"].DeepClone(),
                    ["demoMotion"] = new JObject { ["maxLinearVelocity"] = maxLinearVelocity,
                        ["maxAngularVelocity"] = maxAngularVelocity, ["sleepThreshold"] = sleepThreshold },
                    ["adaptation"] = "Source Body hulls, mass, COM and resolved MotionProperty retained, MirrorX once. Demo contact modification applies source material pairs; individual material scalar values are Stone-reference fallback only. Unresolved sleep uses plan adapterDefaults. Inertia uses PhysX hull estimate times original axis multipliers, not original Havok tensor. ContinuousDynamic is a PhysX presentation choice. No pickup/authority or equipped-prefab changes." };
                File.WriteAllText(Path.Combine(Research, "UnityAssetBuild.json"), report.ToString());
                return new JObject { ["weapons"] = prefabs.Count, ["demo"] = demoPath,
                    ["report"] = Path.Combine(Research, "UnityAssetBuild.json") }.ToString();
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(preview);
                if (!wasDirty && active.isDirty)
                    typeof(EditorSceneManager).GetMethod("ClearSceneDirtiness", System.Reflection.BindingFlags.Static
                        | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic,
                        null, new[] { typeof(Scene) }, null).Invoke(null, new object[] { active });
            }
        }

        private static GameObject ColliderNode(Transform parent, string name, JObject shape)
        {
            var node = new GameObject(name); node.transform.SetParent(parent, false);
            Vector3 euler = Vector(shape["offsetRotationRadians"]) * Mathf.Rad2Deg;
            Quaternion rotation = Quaternion.AngleAxis(euler.z, Vector3.forward)
                * Quaternion.AngleAxis(euler.y, Vector3.up) * Quaternion.AngleAxis(euler.x, Vector3.right);
            node.transform.SetLocalPositionAndRotation(Mirror(Vector(shape["offsetTranslation"])), Mirror(rotation));
            return node;
        }

        private static PhysicsMaterial Material(JObject weapon, JObject defaults, JObject shape, Dictionary<string, PhysicsMaterial> cache)
        {
            string name = string.Join("_", shape["materialPresets"].Select(v => ((string)v).Replace("Material_", "")));
            if (cache.TryGetValue(name, out var material)) return material;
            material = MaterialAsset(name);
            material.dynamicFriction = Parameter(weapon, defaults, "friction");
            material.staticFriction = Parameter(weapon, defaults, "staticFriction");
            material.bounciness = Parameter(weapon, defaults, "restitution");
            EditorUtility.SetDirty(material); AssetDatabase.SaveAssetIfDirty(material);
            cache.Add(name, material); return material;
        }

        private static PhysicsMaterial MaterialAsset(string name)
        {
            string path = Target + "/PhysicsMaterials/Material_" + name + ".physicMaterial";
            var material = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(path);
            if (material == null) { material = new PhysicsMaterial("Material_" + name); AssetDatabase.CreateAsset(material, path); }
            return material;
        }

        private static float Parameter(JObject source, JObject defaults, string key)
            => (float)(source[key].Type == JTokenType.Null ? defaults[key] : source[key]);
        private static Vector3 Vector(JToken v) => new Vector3((float)v[0], (float)v[1], (float)v[2]);
        private static Vector3 Mirror(Vector3 p) => new Vector3(-p.x, p.y, p.z);
        private static Quaternion Mirror(Quaternion q) => new Quaternion(q.x, -q.y, -q.z, q.w);
        private static JArray Array(Vector3 v) => new JArray(v.x, v.y, v.z);

        private static void Folder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/'); Folder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        // The source Body hulls have 10–14 vertices. Enumerating supporting
        // planes keeps this editor-only conversion small and dependency-free.
        private static Mesh Hull(string name, Vector3[] points)
        {
            const float epsilon = .00001f;
            var planes = new List<(Vector3 Normal, float Distance)>();
            for (int a = 0; a < points.Length - 2; a++)
                for (int b = a + 1; b < points.Length - 1; b++)
                    for (int c = b + 1; c < points.Length; c++)
                    {
                        Vector3 normal = Vector3.Cross(points[b] - points[a], points[c] - points[a]);
                        if (normal.sqrMagnitude < 1e-12f) continue;
                        normal.Normalize(); float distance = Vector3.Dot(normal, points[a]);
                        float minimum = float.PositiveInfinity, maximum = float.NegativeInfinity;
                        foreach (Vector3 p in points)
                        { float side = Vector3.Dot(normal, p) - distance; minimum = Mathf.Min(minimum, side); maximum = Mathf.Max(maximum, side); }
                        if (minimum < -epsilon && maximum > epsilon) continue;
                        if (maximum > epsilon) { normal = -normal; distance = -distance; }
                        if (!planes.Any(p => Vector3.Dot(p.Normal, normal) > .99999f && Mathf.Abs(p.Distance - distance) < epsilon))
                            planes.Add((normal, distance));
                    }
            var triangles = new List<int>();
            foreach (var plane in planes)
            {
                Vector3 u = Vector3.Cross(Mathf.Abs(plane.Normal.x) < .9f ? Vector3.right : Vector3.up, plane.Normal).normalized;
                Vector3 v = Vector3.Cross(plane.Normal, u);
                var face = Enumerable.Range(0, points.Length)
                    .Where(i => Mathf.Abs(Vector3.Dot(plane.Normal, points[i]) - plane.Distance) < epsilon)
                    .OrderBy(i => Vector3.Dot(points[i], u)).ThenBy(i => Vector3.Dot(points[i], v)).ToArray();
                float Cross(int a, int b, int c)
                {
                    Vector3 ab = points[b] - points[a], ac = points[c] - points[a];
                    return Vector3.Dot(ab, u) * Vector3.Dot(ac, v) - Vector3.Dot(ab, v) * Vector3.Dot(ac, u);
                }
                var loop = new List<int>();
                foreach (int i in face)
                {
                    while (loop.Count >= 2 && Cross(loop[loop.Count - 2], loop[loop.Count - 1], i) <= 1e-9f) loop.RemoveAt(loop.Count - 1);
                    loop.Add(i);
                }
                int lower = loop.Count;
                for (int i = face.Length - 2; i >= 0; i--)
                {
                    while (loop.Count > lower && Cross(loop[loop.Count - 2], loop[loop.Count - 1], face[i]) <= 1e-9f) loop.RemoveAt(loop.Count - 1);
                    loop.Add(face[i]);
                }
                if (loop.Count > 0) loop.RemoveAt(loop.Count - 1);
                for (int i = 1; i < loop.Count - 1; i++) triangles.AddRange(new[] { loop[0], loop[i], loop[i + 1] });
            }
            if (triangles.Count < 12) throw new InvalidDataException("原 Body 顶点不能构成三维凸体：" + name);
            var mesh = new Mesh { name = name, vertices = points, triangles = triangles.ToArray() };
            mesh.RecalculateNormals(); mesh.RecalculateBounds(); return mesh;
        }
    }
}
