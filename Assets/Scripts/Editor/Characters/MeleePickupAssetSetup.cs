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

namespace Zelda.Editor.Characters
{
    /// <summary>显式生成可拾取近战武器与角色装备；落地仅在编辑器独立场景烘焙。</summary>
    public static class MeleePickupAssetSetup
    {
        private const string PlayerPrefab = "Assets/GameAsset/Characters/Link/Prefabs/LinkPlayer.prefab";
        private const string RagdollPrefab = "Assets/GameAsset/Characters/Link/Prefabs/LinkRagdoll.prefab";
        private const long Scale = 4294967296L;
        private static string Research => Path.GetFullPath(Path.Combine(Application.dataPath,
            "../../work/research/MeleePickup20261109/Pickup"));

        [MenuItem("Tools/Zelda/角色/接入近战武器拾取")]
        public static void Rebuild() => Debug.Log(Build());

        public static string Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("近战武器接入须在停止 Play 后执行。");
            var plan = JObject.Parse(File.ReadAllText(Path.Combine(Research, "EquipmentAssetPlan.json")));
            if ((string)plan["coordinateBasis"] != "MirrorX" || (string)plan["rotationOrder"] != "Rz*Ry*Rx")
                throw new InvalidDataException("装备契约的坐标或旋转顺序不受支持。");
            var weapons = plan["weapons"].Cast<JObject>().ToArray();
            if (weapons.Length != 6 || weapons.Select(w => (string)w["key"]).Distinct().Count() != 6)
                throw new InvalidDataException("本次接入需要六种唯一的近战武器。");
            foreach (var row in weapons)
            {
                Source(row, "sourcePrefab", "sourceGuid");
                Source(row, "sourceSheathPrefab", "sourceSheathGuid");
                LoadPrefab((string)row["sourceGroundPrefab"]);
            }

            Scene active = SceneManager.GetActiveScene();
            bool wasDirty = active.isDirty;
            // 先完成可失败的物理烘焙，稳定后才修改正式资源/共享配置。
            JObject bake = Bake(plan, weapons);
            Scene preview = EditorSceneManager.NewPreviewScene();
            try
            {
                foreach (var row in weapons) BuildWorldPrefab(row, preview);
                ConfigureCharacter(PlayerPrefab, weapons, (string)plan["initialWeapon"]);
                ConfigureCharacter(RagdollPrefab, weapons, (string)plan["initialWeapon"]);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(preview);
                // 隔离 prefab 作者对象造成的无关 active-scene dirtiness。
                if (!wasDirty && active.isDirty)
                    typeof(EditorSceneManager).GetMethod("ClearSceneDirtiness",
                        System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public
                        | System.Reflection.BindingFlags.NonPublic, null, new[] { typeof(Scene) }, null)
                        ?.Invoke(null, new object[] { active });
            }

            WriteConfigs(weapons, (string)plan["initialWeapon"]);
            ConfigureOrdinarySlash();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            PrefabCatalogBuilder.Build();
            plan["bake"] = bake;
            plan["sceneDemo"] = DisableLoadedDemo((string)plan["scene"]);
            plan["generatedAtUtc"] = DateTime.UtcNow.ToString("O");
            plan["playerPrefab"] = PlayerPrefab;
            plan["ragdollPrefab"] = RagdollPrefab;
            plan["ordinarySlashCue"] = "weapon.sword.slash.normal";
            File.WriteAllText(Path.Combine(Research, "AssetPlan.json"), plan.ToString() + Environment.NewLine);
            return new JObject { ["weapons"] = weapons.Length, ["ticks"] = bake["ticks"],
                ["sceneDemo"] = plan["sceneDemo"].DeepClone(), ["plan"] = Path.Combine(Research, "AssetPlan.json") }.ToString();
        }

        private static JObject Bake(JObject plan, JObject[] weapons)
        {
            Scene scene = EditorSceneManager.OpenPreviewScene((string)plan["scene"]);
            GameObject clone = null;
            try
            {
                var original = scene.GetRootGameObjects().SelectMany(root =>
                    root.GetComponentsInChildren<GroundWeaponDropDemo>(true)).Single();
                clone = (GameObject)PrefabUtility.InstantiatePrefab(LoadPrefab((string)plan["demoPrefab"]), scene);
                clone.transform.SetPositionAndRotation(original.transform.position, original.transform.rotation);
                var demo = clone.GetComponent<GroundWeaponDropDemo>();
                var serialized = new SerializedObject(demo);
                var prefabs = serialized.FindProperty("prefabs");
                prefabs.arraySize = weapons.Length;
                for (int i = 0; i < weapons.Length; i++)
                    prefabs.GetArrayElementAtIndex(i).objectReferenceValue = LoadPrefab((string)weapons[i]["sourceGroundPrefab"]);
                serialized.ApplyModifiedPropertiesWithoutUndo();
                demo.ResetDrops();
                int ticks;
                for (ticks = 0; ticks < 64 * 30; ticks++)
                {
                    demo.Simulate(1f / 64f);
                    if (ticks >= 64 && demo.Bodies.All(body => body.IsSleeping())) break;
                }
                if (demo.Bodies.Count != weapons.Length || demo.Bodies.Any(body => !body.IsSleeping()))
                    throw new InvalidOperationException("六把武器在30秒内没有全部稳定，未写入共享物品姿态。");
                var poses = new JArray();
                for (int i = 0; i < weapons.Length; i++)
                {
                    Rigidbody body = demo.Bodies[i];
                    Quaternion rotation = body.rotation.normalized;
                    if (rotation.w < 0f) rotation = new Quaternion(-rotation.x, -rotation.y, -rotation.z, -rotation.w);
                    Vector3 p = body.position;
                    if (!Finite(p.x) || !Finite(p.y) || !Finite(p.z) || p.y < -50f)
                        throw new InvalidOperationException("武器烘焙落点无效：" + weapons[i]["key"]);
                    var pose = new JObject { ["ActorConfigKey"] = "Actors/WorldWeapon_" + weapons[i]["key"] + ".json",
                        ["PositionXRaw"] = Raw(p.x), ["PositionYRaw"] = Raw(p.y), ["PositionZRaw"] = Raw(p.z),
                        ["RotationXRaw"] = Raw(rotation.x), ["RotationYRaw"] = Raw(rotation.y),
                        ["RotationZRaw"] = Raw(rotation.z), ["RotationWRaw"] = Raw(rotation.w) };
                    weapons[i]["pose"] = pose;
                    poses.Add(pose.DeepClone());
                }
                return new JObject { ["ticks"] = ticks + 1, ["step"] = "1/64",
                    ["modifiedContactCount"] = demo.ModifiedContactCount,
                    ["origin"] = Array(clone.transform.position), ["items"] = poses,
                    ["adaptation"] = "Editor-authored PhysX resting poses, quantized once; no runtime physics result enters shared simulation." };
            }
            finally
            {
                if (clone != null) UnityEngine.Object.DestroyImmediate(clone);
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        private static void BuildWorldPrefab(JObject row, Scene preview)
        {
            string path = (string)row["worldPrefab"];
            Folder(Path.GetDirectoryName(path).Replace('\\', '/'));
            bool existing = AssetDatabase.LoadAssetAtPath<GameObject>(path) != null;
            GameObject root = existing ? PrefabUtility.LoadPrefabContents(path) : new GameObject((string)row["key"] + "Pickup");
            if (!existing) SceneManager.MoveGameObjectToScene(root, preview);
            try
            {
                for (int i = root.transform.childCount - 1; i >= 0; i--)
                    UnityEngine.Object.DestroyImmediate(root.transform.GetChild(i).gameObject);
                root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                root.transform.localScale = Vector3.one;
                if (root.GetComponent<WorldWeaponView>() == null) root.AddComponent<WorldWeaponView>();
                var visual = InstantiateVisual((string)row["sourcePrefab"], root.transform, (string)row["key"]);
                if (root.GetComponentsInChildren<Collider>(true).Length != 0
                    || root.GetComponentsInChildren<Rigidbody>(true).Length != 0)
                    throw new InvalidDataException("可拾取逻辑武器不能包含 Unity 物理组件：" + row["key"]);
                PrefabUtility.SaveAsPrefabAsset(root, path);
                row["worldGuid"] = AssetDatabase.AssetPathToGUID(path);
                row["visualNestedPrefab"] = PrefabUtility.GetCorrespondingObjectFromSource(visual) != null;
            }
            finally
            {
                if (existing) PrefabUtility.UnloadPrefabContents(root);
                else UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void ConfigureCharacter(string path, JObject[] weapons, string initial)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                Transform hand = Unique(root.transform, "Weapon_R");
                Transform pod = Unique(root.transform, "Pod_A");
                var view = root.GetComponent<PlayerAnimView>();
                SerializedObject serialized = view == null ? null : new SerializedObject(view);
                SerializedProperty bindings = serialized?.FindProperty("weapons");
                if (bindings != null) bindings.arraySize = weapons.Length;
                Transform initialWeapon = null, initialSocket = null;
                for (int i = 0; i < weapons.Length; i++)
                {
                    JObject row = weapons[i];
                    string key = (string)row["key"];
                    string socketName = key == initial ? "SwordSheathSocket" : "WeaponStored_" + key;
                    Transform socket = root.GetComponentsInChildren<Transform>(true).SingleOrDefault(t => t.name == socketName);
                    if (socket == null)
                    {
                        socket = new GameObject(socketName).transform;
                        SceneManager.MoveGameObjectToScene(socket.gameObject, root.scene);
                    }
                    socket.SetParent(pod, false);
                    Vector3 position = Vector(row["sourceTranslation"]);
                    Vector3 degrees = Vector(row["sourceRotationDegrees"]);
                    Quaternion sourceRotation = Quaternion.AngleAxis(degrees.z, Vector3.forward)
                        * Quaternion.AngleAxis(degrees.y, Vector3.up) * Quaternion.AngleAxis(degrees.x, Vector3.right);
                    Quaternion localRotation = new Quaternion(sourceRotation.x, -sourceRotation.y, -sourceRotation.z, sourceRotation.w);
                    socket.SetLocalPositionAndRotation(new Vector3(-position.x, position.y, position.z), localRotation);
                    socket.localScale = Vector3.one;
                    for (int child = socket.childCount - 1; child >= 0; child--)
                        UnityEngine.Object.DestroyImmediate(socket.GetChild(child).gameObject);
                    var weapon = InstantiateVisual((string)row["sourcePrefab"], socket, key);
                    var sheath = InstantiateVisual((string)row["sourceSheathPrefab"], socket, "Sheath_" + key);
                    weapon.SetActive(key == initial);
                    sheath.SetActive(key == initial);
                    if (bindings != null)
                    {
                        var binding = bindings.GetArrayElementAtIndex(i);
                        binding.FindPropertyRelative("Key").stringValue = key;
                        binding.FindPropertyRelative("Weapon").objectReferenceValue = weapon.transform;
                        binding.FindPropertyRelative("StoredSocket").objectReferenceValue = socket;
                        binding.FindPropertyRelative("Sheath").objectReferenceValue = sheath;
                    }
                    if (key == initial) { initialWeapon = weapon.transform; initialSocket = socket; }
                    row["unityStoredTranslation"] = Array(socket.localPosition);
                    row["unityStoredRotation"] = new JArray(localRotation.x, localRotation.y, localRotation.z, localRotation.w);
                    row["storedSocketName"] = socketName;
                }
                if (serialized != null)
                {
                    serialized.FindProperty("weapon").objectReferenceValue = initialWeapon;
                    serialized.FindProperty("handSocket").objectReferenceValue = hand;
                    serialized.FindProperty("sheathSocket").objectReferenceValue = initialSocket;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static void WriteConfigs(JObject[] weapons, string initial)
        {
            string directory = ConfigBuildProcessor.ConfigDirectory;
            foreach (var row in weapons)
            {
                var actor = new JObject { ["ClassName"] = "GameActor", ["Components"] = new JArray(
                    new JObject { ["Type"] = "TransformComp" },
                    new JObject { ["Type"] = "PrefabComp", ["Prefab"] = new JObject { ["PrefabKey"] = row["worldGuid"].DeepClone() } },
                    new JObject { ["Type"] = "WeaponPickupComp", ["WeaponPickup"] = Definition(row) }) };
                Write(Path.Combine(directory, "Actors/WorldWeapon_" + row["key"] + ".json"), actor);
            }
            string playerPath = Path.Combine(directory, "Actors/Player.json");
            var player = JObject.Parse(File.ReadAllText(playerPath));
            var components = (JArray)player["Components"];
            var weapon = components.Cast<JObject>().SingleOrDefault(c => (string)c["Type"] == "WeaponComp");
            if (weapon == null) { weapon = new JObject { ["Type"] = "WeaponComp" }; components.Add(weapon); }
            var settings = weapon["Weapon"] as JObject ?? new JObject();
            settings["InitialWeapon"] = Definition(weapons.Single(w => (string)w["key"] == initial));
            if (settings["ReachRaw"] == null) settings["ReachRaw"] = Scale * 5 / 2;
            if (settings["VerticalReachRaw"] == null) settings["VerticalReachRaw"] = Scale * 3 / 2;
            weapon["Weapon"] = settings;
            Write(playerPath, player);

            string worldPath = Path.Combine(directory, "Worlds/sandBox001.json");
            var world = JObject.Parse(File.ReadAllText(worldPath));
            var oldItems = (world["Items"] as JArray ?? new JArray()).Where(item =>
                !weapons.Any(w => (string)item["ActorConfigKey"] == "Actors/WorldWeapon_" + w["key"] + ".json"));
            var items = new JArray(oldItems.Select(item => item.DeepClone()));
            foreach (var row in weapons) items.Add(row["pose"].DeepClone());
            world["Items"] = items;
            Write(worldPath, world);
        }

        private static JObject DisableLoadedDemo(string path)
        {
            Scene scene = SceneManager.GetSceneByPath(path);
            if (!scene.IsValid() || !scene.isLoaded)
                return new JObject { ["saved"] = false, ["pending"] = "sandBox001未加载，需停用旧GroundWeaponDropDemo场景实例。" };
            if (scene.isDirty)
                return new JObject { ["saved"] = false, ["pending"] = "场景已有未保存修改；未自动覆盖，请手动停用旧GroundWeaponDropDemo并保存。" };
            var demos = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<GroundWeaponDropDemo>(true)).ToArray();
            foreach (var demo in demos)
            {
                Undo.RecordObject(demo.gameObject, "Disable old ground weapon demo");
                demo.gameObject.SetActive(false);
                PrefabUtility.RecordPrefabInstancePropertyModifications(demo.gameObject);
            }
            if (demos.Length > 0)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("无法保存停用旧武器展示的sandBox001场景。");
            }
            return new JObject { ["saved"] = true, ["disabledInstances"] = demos.Length };
        }

        private static void ConfigureOrdinarySlash()
        {
            var library = AssetDatabase.LoadAssetAtPath<CueLibrary>("Assets/GameAsset/Effects/Link/LinkCueLibrary.asset");
            var source = library.Find("weapon.sword.slash");
            if (source == null) throw new InvalidDataException("缺少原单手剑刀光绑定。");
            var ordinary = new CueBinding();
            foreach (var field in typeof(CueBinding).GetFields(System.Reflection.BindingFlags.Instance
                | System.Reflection.BindingFlags.Public)) field.SetValue(ordinary, field.GetValue(source));
            ordinary.Key = "weapon.sword.slash.normal";
            ordinary.Prefab = LoadPrefab("Assets/GameAsset/Effects/Link/Prefabs/Attack/MasterSwordSlash.prefab");
            var entries = library.Entries.ToList();
            int index = entries.FindIndex(entry => entry.Key == ordinary.Key);
            if (index < 0) entries.Add(ordinary); else entries[index] = ordinary;
            Undo.RecordObject(library, "Configure ordinary one-handed slash");
            library.Entries = entries.ToArray();
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssetIfDirty(library);
        }

        private static GameObject InstantiateVisual(string path, Transform parent, string name)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(LoadPrefab(path), parent.gameObject.scene);
            instance.name = name;
            instance.transform.SetParent(parent, false);
            instance.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            instance.transform.localScale = Vector3.one;
            foreach (Animator animator in instance.GetComponentsInChildren<Animator>(true))
            {
                animator.enabled = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(animator);
            }
            return instance;
        }

        private static JObject Definition(JObject row) => new JObject { ["Key"] = row["key"].DeepClone(),
            ["Kind"] = row["kind"].DeepClone(), ["PrefabKey"] = row["sourceGuid"].DeepClone() };
        private static Transform Unique(Transform root, string name) =>
            root.GetComponentsInChildren<Transform>(true).Single(t => t.name == name);
        private static GameObject Source(JObject row, string pathKey, string guidKey)
        {
            string path = (string)row[pathKey];
            if (AssetDatabase.AssetPathToGUID(path) != (string)row[guidKey])
                throw new InvalidDataException("源预制体GUID与装备契约不一致：" + path);
            return LoadPrefab(path);
        }
        private static GameObject LoadPrefab(string path) =>
            AssetDatabase.LoadAssetAtPath<GameObject>(path) ?? throw new FileNotFoundException("缺少装备预制体", path);
        private static void Write(string path, JObject value) => File.WriteAllText(path, value.ToString() + Environment.NewLine);
        private static Vector3 Vector(JToken values) => new Vector3((float)values[0], (float)values[1], (float)values[2]);
        private static JArray Array(Vector3 values) => new JArray(values.x, values.y, values.z);
        private static long Raw(float value) => checked((long)Math.Round((double)value * Scale, MidpointRounding.AwayFromZero));
        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        private static void Folder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            Folder(Path.GetDirectoryName(path).Replace('\\', '/'));
            AssetDatabase.CreateFolder(Path.GetDirectoryName(path).Replace('\\', '/'), Path.GetFileName(path));
        }
    }
}

