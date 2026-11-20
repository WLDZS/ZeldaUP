using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Zelda.Editor.Catalogs;
using Zelda.Editor.BattleRoyaleUI;
using Zelda.Editor.Physics;
using Zelda.Simulation.Components;
using Zelda.Simulation.Battle;
using Zelda.Simulation.Configs;
using Zelda.Simulation.Math;
using Object = UnityEngine.Object;

namespace Zelda.Editor.BattleRoyale
{
    /// <summary>显式重建独立比赛地图；不保存、卸载或改写用户已打开的场景。</summary>
    public static class BattleRoyaleMapBuilder
    {
        public const string ScenePath = "Assets/GameAsset/Scenes/BattleRoyale01.unity";
        public const string WorldKey = "Worlds/BattleRoyale01.json";
        private const string Template = "Assets/GameAsset/Scenes/sandBox001.unity";
        private const string AssetsPath = "Assets/GameAsset/Environment/BattleRoyale01";
        private const long Scale = Fix64.Scale;

        [MenuItem("Tools/Zelda/大逃杀/生成 BattleRoyale01 地图")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new InvalidOperationException("请在脚本编译完成的编辑模式生成地图。");
            if (Enumerable.Range(0, SceneManager.sceneCount).Any(i => SceneManager.GetSceneAt(i).path == ScenePath))
                throw new InvalidOperationException("请先关闭 BattleRoyale01；生成器不会覆盖已打开的地图及未保存修改。");
            Scene active = SceneManager.GetActiveScene();
            Object[] selection = Selection.objects;
            Scene scene = default;
            Scene source = default;
            try
            {
                SceneItemData[] items = CreateItems();
                foreach (SceneItemData item in items)
                    if (!File.Exists(Path.Combine(ConfigBuildProcessor.ConfigDirectory, item.ActorConfigKey)))
                        throw new FileNotFoundException("先生成比赛道具与配置，再生成地图。", item.ActorConfigKey);
                var hud = AssetDatabase.LoadAssetAtPath<GameObject>(BattleRoyaleUIBuilder.PrefabPath);
                if (hud == null) throw new FileNotFoundException("先执行 C 的 HUD 生成入口。", BattleRoyaleUIBuilder.PrefabPath);
                source = EditorSceneManager.OpenPreviewScene(Template);
                scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                SceneManager.SetActiveScene(scene);
                CloneSystems(source, scene);
                var hudInstance = (GameObject)PrefabUtility.InstantiatePrefab(hud, scene);
                var matchHud = hudInstance.GetComponent<BattleRoyaleHud>();
                var hudFields = new SerializedObject(matchHud);
                hudFields.FindProperty("rootProc").objectReferenceValue = scene.GetRootGameObjects()
                    .SelectMany(g => g.GetComponentsInChildren<RootProcMono>(true)).Single();
                hudFields.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.RecordPrefabInstancePropertyModifications(matchHud);
                var navigation = scene.GetRootGameObjects()
                    .SelectMany(g => g.GetComponentsInChildren<Zelda.Client.BattleNavigationView>(true)).Single();
                var navigationFields = new SerializedObject(navigation);
                navigationFields.FindProperty("matchHud").objectReferenceValue = matchHud;
                navigationFields.ApplyModifiedPropertiesWithoutUndo();
                AddEffects(scene);
                BuildGeometry(scene);
                AddMarkers(scene, items);
                ValidateSceneReferences(scene);
                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = new Color(0.48f, 0.57f, 0.66f);
                RenderSettings.ambientEquatorColor = new Color(0.33f, 0.36f, 0.4f);
                RenderSettings.ambientGroundColor = new Color(0.22f, 0.23f, 0.25f);
                RenderSettings.fog = false;
                if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new IOException("无法保存比赛地图。");
                string path = Path.Combine(ConfigBuildProcessor.ConfigDirectory, WorldKey);
                var config = CreateWorldConfig(items);
                WriteJson(path, config);
                int boxes = ScenePhysicsExporter.Export(scene);
                var final = JsonUtility.FromJson<ScenePhysicsConfig>(File.ReadAllText(path));
                ValidateLayout(scene, final);
                ConfigBuildProcessor.ValidateConfigs();
                PrefabCatalogBuilder.Build();
                EditorBuildSettings.scenes = EditorBuildSettings.scenes.Where(s => s.path != ScenePath)
                    .Concat(new[] { new EditorBuildSettingsScene(ScenePath, true) }).ToArray();
                Debug.Log($"BattleRoyale01 已生成：{boxes} 静态盒、10出生点、{items.Length}物资。编辑态检查通过；未运行游戏。");
            }
            finally
            {
                if (active.IsValid() && active.isLoaded) SceneManager.SetActiveScene(active);
                if (scene.IsValid()) EditorSceneManager.CloseScene(scene, true);
                if (source.IsValid()) EditorSceneManager.ClosePreviewScene(source);
                Selection.objects = selection;
            }
        }

        private static void CloneSystems(Scene source, Scene destination)
        {
            // 一次克隆整组，Unity 自动重映射 CameraRig、输入、HUD 到新 Root/GameClient 的序列化引用。
            string[] names = { "Sun", "Main Camera", "Cinemachine Follow Camera", "RootProcMono", "GameClient",
                "MobileControls", "EventSystem", "BattleNavigation", "Original Rendering" };
            var group = new GameObject("Battle Systems");
            SceneManager.MoveGameObjectToScene(group, source);
            foreach (string name in names)
                source.GetRootGameObjects().Single(g => g.name == name).transform.SetParent(group.transform, true);
            GameObject copy = Object.Instantiate(group);
            copy.name = group.name;
            SceneManager.MoveGameObjectToScene(copy, destination);
            // 保留原棋盘/角色所需光照与色调绑定，小场地关闭远景大气雾。
            var lighting = copy.GetComponentInChildren<Zelda.OriginalPreview.OriginalIslandFogBindings>();
            lighting.Parameters = null;
        }

        private static void BuildGeometry(Scene scene)
        {
            Folder(AssetsPath + "/Materials");
            string checkerPath = AssetsPath + "/Materials/CheckerGrid.mat";
            var checker = AssetDatabase.LoadAssetAtPath<Material>(checkerPath);
            if (checker == null)
            {
                checker = new Material(AssetDatabase.LoadAssetAtPath<Material>(
                    "Assets/GameAsset/Environment/OriginalRendering/Sandbox001/Materials/CheckerGrid.mat"));
                AssetDatabase.CreateAsset(checker, checkerPath);
            }
            checker.SetTextureScale("_BaseMap", new Vector2(25, 25));
            EditorUtility.SetDirty(checker);
            AssetDatabase.SaveAssetIfDirty(checker);
            Material wall = Material("Boundary", new Color(0.29f, 0.35f, 0.39f));
            Material cover = Material("Cover", new Color(0.56f, 0.59f, 0.55f));
            var root = new GameObject("Environment");
            SceneManager.MoveGameObjectToScene(root, scene);
            Box(root.transform, "Ground", new Vector3(0, -0.25f, 0), new Vector3(50, 0.5f, 50), 0, checker);
            Box(root.transform, "Boundary_N", new Vector3(0, 1.5f, 25.5f), new Vector3(52, 3, 1), 0, wall);
            Box(root.transform, "Boundary_S", new Vector3(0, 1.5f, -25.5f), new Vector3(52, 3, 1), 0, wall);
            Box(root.transform, "Boundary_E", new Vector3(25.5f, 1.5f, 0), new Vector3(1, 3, 50), 0, wall);
            Box(root.transform, "Boundary_W", new Vector3(-25.5f, 1.5f, 0), new Vector3(1, 3, 50), 0, wall);
            for (int i = 0; i < 6; i++)
            {
                float angle = i * 60f;
                Vector3 radial = Ring(14, angle);
                Vector3 tangent = Quaternion.Euler(0, angle, 0) * Vector3.right;
                Box(root.transform, $"Cover_{i + 1:00}_Wall", radial + Vector3.up * 0.9f,
                    new Vector3(4, 1.8f, 0.8f), angle, cover);
                Box(root.transform, $"Cover_{i + 1:00}_Block", radial + tangent * 4.5f + Vector3.up * 0.65f,
                    new Vector3(1.5f, 1.3f, 1.5f), angle, cover);
            }
        }

        private static void AddEffects(Scene scene)
        {
            var go = new GameObject("BattleRoyaleEffects");
            SceneManager.MoveGameObjectToScene(go, scene);
            var view = go.AddComponent<BattleRoyaleEffects>();
            var fields = new SerializedObject(view);
            fields.FindProperty("rootProc").objectReferenceValue = scene.GetRootGameObjects()
                .SelectMany(g => g.GetComponentsInChildren<RootProcMono>(true)).Single();
            fields.FindProperty("circleMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>(BattleRoyaleCueImporter.CircleMaterialPath);
            fields.FindProperty("smokeCloudPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(BattleRoyaleCueImporter.SmokePrefabPath);
            fields.FindProperty("explosionPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(BattleRoyaleCueImporter.ExplosionPrefabPath);
            fields.FindProperty("cueLibrary").objectReferenceValue = AssetDatabase.LoadAssetAtPath<CueLibrary>(BattleRoyaleCueImporter.CueLibraryPath);
            foreach (string field in new[] { "rootProc", "circleMaterial", "smokeCloudPrefab", "explosionPrefab", "cueLibrary" })
                if (fields.FindProperty(field).objectReferenceValue == null)
                    throw new InvalidDataException("请先生成圈/烟雾/爆炸和声音资源，缺少Effects绑定：" + field);
            fields.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Box(Transform parent, string name, Vector3 position, Vector3 size, float yaw, Material material)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = position;
            var preview = root.AddComponent<PhysicsPreview>();
            Quaternion rotation = Quaternion.Euler(0, yaw, 0);
            preview.SetConfiguration(new ActorConfig { Components = new List<CompConfig>
            {
                new CompConfig { Type = nameof(TransformComp) },
                new CompConfig { Type = nameof(BoxColliderComp), BoxCollider = new BoxColliderConfig
                {
                    SizeXRaw = Raw(size.x), SizeYRaw = Raw(size.y), SizeZRaw = Raw(size.z),
                    RotationXRaw = Raw(rotation.x), RotationYRaw = Raw(rotation.y),
                    RotationZRaw = Raw(rotation.z), RotationWRaw = Raw(rotation.w)
                } }
            } });
            GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
            visual.name = "Visual";
            visual.transform.SetParent(root.transform, false);
            Object.DestroyImmediate(visual.GetComponent<Collider>());
            visual.GetComponent<Renderer>().sharedMaterial = material;
            preview.SetVisual(visual.transform);
            preview.RefreshVisual();
            preview.ClearPending();
        }

        private static SceneItemData[] CreateItems()
        {
            var source = JsonUtility.FromJson<ScenePhysicsConfig>(File.ReadAllText(
                Path.Combine(ConfigBuildProcessor.ConfigDirectory, "Worlds/sandBox001.json")));
            BoxColliderConfig ground = source.Boxes.Single(b => b.SizeXRaw >= 30 * Scale && b.SizeZRaw >= 30 * Scale && b.CenterYRaw < 0);
            long sourceGroundTop = ground.CenterYRaw + ground.SizeYRaw / 2;
            var items = new List<SceneItemData>();

            // 出生点各有一把基础剑，按出生点顺序记录其可拾取位置。
            foreach (var (x, z) in new (float, float)[]
            {
                (-2.2f, 17.8f), (8.6f, 17.6f), (17.8f, 9f), (16.5f, -8.4f), (14.8f, -14.6f),
                (2.8f, -17.3f), (-10.4f, -12.6f), (-18f, -3.2f), (-16f, 7.1f), (-14.9f, 15.4f)
            }) AddWeapon("MasterSwordIntact", x, z);

            // 替换武器沿中央通路分散，食物和投掷物分布到掩体周围及通路两侧。
            AddWeapon("MasterSwordIntact", 2.7f, 10.7f);
            AddWeapon("BoulderBreaker", 8.1f, 3.2f);
            AddWeapon("LightscaleTrident", 5.9f, -7.1f);
            AddWeapon("BoulderBreaker", 2.1f, -9.8f);
            AddWeapon("MasterSwordIntact", -6.1f, -9.3f);
            AddWeapon("LightscaleTrident", -8.5f, -1.1f);
            AddWeapon("BoulderBreaker", -10.5f, 3.2f);
            AddWeapon("LightscaleTrident", -4.3f, 7.7f);

            AddItem("RoastedMeat", 4f, 16.6f);
            AddItem("StaminaFood", 14.6f, 10.9f);
            AddItem("RoastedMeat", 19.1f, -2.3f);
            AddItem("RoastedMeat", 9.3f, -13.8f);
            AddItem("StaminaFood", -3.1f, -12f);
            AddItem("RoastedMeat", -15.1f, -8.7f);
            AddItem("StaminaFood", -14.5f, 3f);
            AddItem("RoastedMeat", -8.4f, 16.8f);
            AddItem("SmokeFruit", 8.9f, 8.2f);
            AddItem("BombFlower", 12.9f, -0.7f);
            AddItem("SmokeFruit", 11.5f, -12.9f);
            AddItem("BombFlower", 3.6f, -12.9f);
            AddItem("SmokeFruit", -7.2f, -15.7f);
            AddItem("BombFlower", -10.7f, -4.4f);
            AddItem("SmokeFruit", -8f, 8.7f);
            AddItem("BombFlower", -2f, 12f);
            return items.ToArray();

            void AddWeapon(string key, float x, float z)
            {
                string actorKey = "Actors/WorldWeapon_" + key + ".json";
                var pose = source.Items.Single(i => i.ActorConfigKey == actorKey);
                items.Add(new SceneItemData { ActorConfigKey = actorKey, PositionXRaw = Raw(x),
                    PositionYRaw = pose.PositionYRaw - sourceGroundTop, PositionZRaw = Raw(z),
                    RotationXRaw = pose.RotationXRaw, RotationYRaw = pose.RotationYRaw,
                    RotationZRaw = pose.RotationZRaw, RotationWRaw = pose.RotationWRaw });
            }
            void AddItem(string key, float x, float z) => items.Add(new SceneItemData
            {
                ActorConfigKey = "Actors/WorldItem_" + key + ".json", PositionXRaw = Raw(x),
                PositionYRaw = Raw(0.02f), PositionZRaw = Raw(z)
            });
        }

        private static ScenePhysicsConfig CreateWorldConfig(SceneItemData[] items)
            => new ScenePhysicsConfig
            {
                Items = items,
                BattleRoyale = new BattleRoyaleConfig
                {
                    SpawnPoints = Enumerable.Range(0, 10).Select(i =>
                    {
                        Vector3 position = Ring(20, i * 36);
                        return new BattleSpawnPoint { PositionXRaw = Raw(position.x), PositionYRaw = Raw(0.02f),
                            PositionZRaw = Raw(position.z), YawDegreesRaw = Raw(i * 36 + 180) };
                    }).ToArray()
                }
            };

        private static void AddMarkers(Scene scene, SceneItemData[] items)
        {
            var markers = new GameObject("Authoring Points");
            SceneManager.MoveGameObjectToScene(markers, scene);
            for (int i = 0; i < 10; i++) Marker("Spawn_" + (i + 1).ToString("00"), Ring(20, i * 36));
            for (int i = 0; i < items.Length; i++) Marker($"Item_{i + 1:00}_{Path.GetFileNameWithoutExtension(items[i].ActorConfigKey)}",
                new Vector3((float)((double)items[i].PositionXRaw / Scale), 0, (float)((double)items[i].PositionZRaw / Scale)));
            void Marker(string name, Vector3 position)
            {
                var marker = new GameObject(name);
                marker.transform.SetParent(markers.transform, false);
                marker.transform.position = position;
            }
        }

        private static void ValidateLayout(Scene scene, ScenePhysicsConfig config)
        {
            config.Validate();
            if (config.Items.Length != 34 || config.Boxes.Length != 17)
                throw new InvalidDataException("地图应包含34物资和17静态盒。");
            if (config.BattleRoyale == null || config.BattleRoyale.SpawnPoints.Length != 10
                || config.Boxes[0].SizeXRaw != 50 * Scale || config.Boxes[0].SizeZRaw != 50 * Scale
                || config.Boxes[0].CenterYRaw + config.Boxes[0].SizeYRaw / 2 != 0)
                throw new InvalidDataException("地图需要10出生点，首盒为50米平地且地表高度为零。");
            // 0.5m体积网格验证所有物资/出生点能从中央到达，包含角色水平余量。
            const float cell = 0.5f, margin = 0.45f;
            var reached = new HashSet<Vector2Int>();
            var pending = new Queue<Vector2Int>();
            pending.Enqueue(Vector2Int.zero); reached.Add(Vector2Int.zero);
            Vector2Int[] steps = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
            while (pending.Count != 0)
            {
                Vector2Int current = pending.Dequeue();
                foreach (Vector2Int step in steps)
                {
                    Vector2Int next = current + step;
                    if (reached.Contains(next) || !Walkable(next.x * cell, next.y * cell)) continue;
                    reached.Add(next); pending.Enqueue(next);
                }
            }
            foreach (Transform marker in scene.GetRootGameObjects().Single(g => g.name == "Authoring Points").transform)
            {
                Vector3 p = marker.position;
                if (!Walkable(p.x, p.z) || !reached.Contains(new Vector2Int(Mathf.RoundToInt(p.x / cell), Mathf.RoundToInt(p.z / cell))))
                    throw new InvalidDataException("出生/物资不可达或太贴近碰撞：" + marker.name);
            }
            for (int x = -16; x <= 16; x++) for (int z = -16; z <= 16; z++)
                if (x * x + z * z <= 256 && !Walkable(x * cell, z * cell))
                    throw new InvalidDataException("中央8米交战区存在障碍。");
            string report = Path.GetFullPath(Path.Combine(Application.dataPath, "../../work/validation/battle_royale_v1/B-map-validation.json"));
            Directory.CreateDirectory(Path.GetDirectoryName(report));
            File.WriteAllText(report, JsonUtility.ToJson(new LayoutReport { scene = ScenePath, world = WorldKey,
                boxes = config.Boxes.Length, items = config.Items.Length, reachableCells = reached.Count }, true) + "\n");

            bool Walkable(float x, float z)
            {
                if (Mathf.Abs(x) > 25 - margin || Mathf.Abs(z) > 25 - margin) return false;
                foreach (BoxColliderConfig box in config.Boxes.Skip(1))
                {
                    var center = new Vector3(Float(box.CenterXRaw), Float(box.CenterYRaw), Float(box.CenterZRaw));
                    var rotation = new Quaternion(Float(box.RotationXRaw), Float(box.RotationYRaw), Float(box.RotationZRaw), Float(box.RotationWRaw));
                    Vector3 p = Quaternion.Inverse(rotation) * (new Vector3(x, center.y, z) - center);
                    if (Mathf.Abs(p.x) < Float(box.SizeXRaw) / 2 + margin && Mathf.Abs(p.z) < Float(box.SizeZRaw) / 2 + margin) return false;
                }
                return true;
            }
        }

        private static void ValidateSceneReferences(Scene scene)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Component component in root.GetComponentsInChildren<Component>(true))
            {
                if (component == null) throw new InvalidDataException("新地图存在丢失脚本。");
                var serialized = new SerializedObject(component);
                SerializedProperty property = serialized.GetIterator();
                while (property.Next(true))
                {
                    if (property.propertyType != SerializedPropertyType.ObjectReference) continue;
                    Object value = property.objectReferenceValue;
                    if (value == null || EditorUtility.IsPersistent(value)) continue;
                    GameObject target = value is GameObject gameObject ? gameObject : (value as Component)?.gameObject;
                    if (target != null && target.scene != scene)
                        throw new InvalidDataException($"地图引用越过场景边界：{component.name}.{property.propertyPath} -> {target.name}");
                }
            }
        }

        [Serializable] private sealed class LayoutReport
        {
            public string scene, world;
            public int boxes, items, reachableCells;
            public int spawns = 10, weapons = 18, supplies = 8, throwables = 8;
            public float arenaSize = 50, centerClearRadius = 8, navigationCell = 0.5f, clearance = 0.45f;
            public bool editModeOnly = true;
        }

        private static Vector3 Ring(float radius, float degrees)
            => Quaternion.Euler(0, degrees, 0) * Vector3.forward * radius;
        private static long Raw(float value) => checked((long)Math.Round((double)value * Scale, MidpointRounding.AwayFromZero));
        private static float Float(long value) => (float)((double)value / Scale);
        private static void WriteJson(string path, object value)
        {
            File.WriteAllText(path, JsonUtility.ToJson(value, true) + "\n");
            AssetDatabase.ImportAsset(FileUtil.GetLogicalPath(path));
        }
        private static Material Material(string name, Color color)
        {
            string path = AssetsPath + "/Materials/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", 0.15f);
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssetIfDirty(material);
            return material;
        }
        private static void Folder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            Folder(parent); AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
