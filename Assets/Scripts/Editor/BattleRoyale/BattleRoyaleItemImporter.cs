using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Zelda.Editor.Catalogs;
using Zelda.Simulation.Configs;
using Zelda.Simulation.Math;
using Object = UnityEngine.Object;

namespace Zelda.Editor.BattleRoyale
{
    /// <summary>只导入四种比赛道具，不调用会覆盖全部 Items 的旧武器生成器。</summary>
    public static class BattleRoyaleItemImporter
    {
        public const string Target = "Assets/GameAsset/Items/BattleRoyale";
        private static string Source => Path.GetFullPath(Path.Combine(Application.dataPath, "../../output/BattleRoyaleItems"));
        private static readonly string[] Keys = { "RoastedMeat", "StaminaFood", "SmokeFruit", "BombFlower" };

        [MenuItem("Tools/Zelda/大逃杀/导入四种王泪道具")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new InvalidOperationException("请在脚本编译完成的编辑模式导入道具。");
            var metadata = JObject.Parse(File.ReadAllText(Source + "/SourceMetadata.json"));
            var models = (JArray)JObject.Parse(File.ReadAllText(Source + "/ModelInfo.json"))["models"];
            var bindings = (JArray)JObject.Parse(File.ReadAllText(Source + "/Bindings.json"))["bindings"];
            if (!models.Select(m => (string)m["name"]).OrderBy(k => k).SequenceEqual(Keys.OrderBy(k => k)))
                throw new InvalidDataException("道具离线产物必须正好包含四个既定资源键。");
            foreach (string folder in new[] { "Models", "Textures", "Materials", "Prefabs", "Metadata" }) Folder(Target + "/" + folder);
            foreach (JObject texture in (JArray)metadata["textures"])
                ImportTexture((string)texture["png"], false, (bool?)texture["srgb"] ?? false);
            foreach (JObject texture in (JArray)metadata["texture_adaptations"])
                ImportTexture((string)texture["png"], true, false);
            foreach (JObject binding in bindings) ImportMaterial(binding);
            ImportIcons();
            Scene active = SceneManager.GetActiveScene();
            Object[] selection = Selection.objects;
            Scene stage = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(stage);
            var reports = new List<object>();
            try
            {
                foreach (JObject model in models)
                {
                    string key = (string)model["name"];
                    string path = Target + "/Models/" + key + ".fbx";
                    Copy((string)model["fbx"], path);
                    var importer = (ModelImporter)AssetImporter.GetAtPath(path);
                    importer.globalScale = 1;
                    importer.importAnimation = false;
                    importer.animationType = ModelImporterAnimationType.None;
                    importer.importCameras = importer.importLights = importer.addCollider = false;
                    importer.importBlendShapes = false;
                    importer.isReadable = true;
                    importer.importNormals = ModelImporterNormals.Import;
                    importer.importTangents = ModelImporterTangents.CalculateMikk;
                    importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                    foreach (JObject binding in bindings.Where(b => (string)b["model"] == (string)model["source_model"]))
                        importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), (string)binding["material"]),
                            AssetDatabase.LoadAssetAtPath<Material>(Target + "/Materials/" + (string)binding["material"] + ".mat"));
                    importer.SaveAndReimport();
                    reports.Add(BuildPrefabs(key, path, stage));
                }
                WriteConfigs();
                foreach (string name in new[] { "SourceMetadata.json", "SourceMaterials.json", "Bindings.json", "ModelInfo.json",
                    "UnityImportPlan.json", "FBXValidation.json", "README.txt" })
                    if (File.Exists(Source + "/" + name)) Copy(name, Target + "/Metadata/" + name);
                PrefabCatalogBuilder.Build();
                var report = new { passed = true, editModeOnly = true, prefabs = reports,
                    materialScope = "原模型与纹理，URP/Lit材质适配；未还原原版专用shader。音效/特效接入状态见来源清单。" };
                string json = JsonConvert.SerializeObject(report, Formatting.Indented) + "\n";
                File.WriteAllText(Source + "/UnityValidation.json", json);
                Copy("UnityValidation.json", Target + "/Metadata/UnityValidation.json");
                Debug.Log("已导入四种王泪道具及唯一共享物品配置；未运行游戏。");
            }
            finally
            {
                if (active.IsValid() && active.isLoaded) SceneManager.SetActiveScene(active);
                EditorSceneManager.CloseScene(stage, true);
                Selection.objects = selection;
            }
        }

        private static object BuildPrefabs(string key, string modelPath, Scene stage)
        {
            var visual = new GameObject(key + "Visual");
            SceneManager.MoveGameObjectToScene(visual, stage);
            try
            {
                var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(modelPath), stage);
                model.transform.SetParent(visual.transform, false);
                Renderer[] renderers = model.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length == 0) throw new InvalidDataException("道具模型没有可见网格：" + key);
                Bounds bounds = renderers[0].bounds;
                foreach (Renderer renderer in renderers)
                {
                    if (renderer.sharedMaterials.Any(m => m == null || m.shader == null || m.shader.name == "Hidden/InternalErrorShader"))
                        throw new InvalidDataException("道具材质缺失或shader错误：" + key);
                    bounds.Encapsulate(renderer.bounds);
                }
                if (bounds.size.magnitude < 0.02f || bounds.size.magnitude > 5)
                    throw new InvalidDataException("道具模型单位或包围盒异常：" + key);
                model.transform.position -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
                PrefabUtility.RecordPrefabInstancePropertyModifications(model.transform);
                if (visual.GetComponentsInChildren<Collider>(true).Length != 0 || visual.GetComponentsInChildren<Rigidbody>(true).Length != 0)
                    throw new InvalidDataException("道具表现不能携带Unity自由物理：" + key);
                string visualPath = Target + "/Prefabs/" + key + "Visual.prefab";
                PrefabUtility.SaveAsPrefabAsset(visual, visualPath);
                var pickup = new GameObject(key + "Pickup");
                SceneManager.MoveGameObjectToScene(pickup, stage);
                try
                {
                    pickup.AddComponent<WorldWeaponView>();
                    var nested = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(visualPath), stage);
                    nested.transform.SetParent(pickup.transform, false);
                    string pickupPath = Target + "/Prefabs/" + key + "Pickup.prefab";
                    PrefabUtility.SaveAsPrefabAsset(pickup, pickupPath);
                    return new { key, sourceModel = modelPath, visual = visualPath, pickup = pickupPath,
                        visualGuid = AssetDatabase.AssetPathToGUID(visualPath), pickupGuid = AssetDatabase.AssetPathToGUID(pickupPath),
                        bounds = new[] { bounds.size.x, bounds.size.y, bounds.size.z } };
                }
                finally { Object.DestroyImmediate(pickup); }
            }
            finally { Object.DestroyImmediate(visual); }
        }

        private static void WriteConfigs()
        {
            string root = ConfigBuildProcessor.ConfigDirectory;
            for (int i = 0; i < Keys.Length; i++)
            {
                string key = Keys[i];
                string actorKey = "Actors/WorldItem_" + key + ".json";
                var modules = new JArray(new JObject { ["Type"] = "Pickup", ["AudioKey"] = "item.pickup" });
                if (i < 2) modules.Add(new JObject { ["Type"] = "Supply", ["Supply"] = new JObject
                {
                    ["Kind"] = (int)(i == 0 ? SupplyKind.Health : SupplyKind.Stamina),
                    ["UseTicks"] = i == 0 ? 160 : 64,
                    ["RestoreRatioRaw"] = i == 0 ? Fix64.FromRatio(3, 10).RawValue : Fix64.Half.RawValue
                } });
                else modules.Add(new JObject { ["Type"] = "Throwable", ["Throwable"] = new JObject
                {
                    ["Kind"] = (int)(i == 2 ? ThrowableKind.Smoke : ThrowableKind.Bomb),
                    ["MaxFlightTicks"] = 1024, ["DurationTicks"] = 256, ["RadiusRaw"] = Fix64.FromInt(3).RawValue,
                    ["DamageRaw"] = i == 2 ? 0 : Fix64.FromInt(25).RawValue,
                    ["SpeedRaw"] = Fix64.FromInt(10).RawValue, ["UpwardSpeedRaw"] = Fix64.FromInt(5).RawValue,
                    ["GravityRaw"] = Fix64.FromInt(10).RawValue,
                    ["PrefabKey"] = AssetDatabase.AssetPathToGUID(Target + "/Prefabs/" + key + "Visual.prefab")
                } });
                string[] names = { "烤肉", "精力食物", "烟雾蘑菇", "炸弹花" };
                var item = new JObject { ["DisplayName"] = names[i], ["GroundActorConfigKey"] = actorKey, ["Modules"] = modules };
                JsonUtility.FromJson<ItemConfigData>(item.ToString()).ToConfig(key);
                Write(Path.Combine(root, "Items/" + key + ".json"), item);
                Write(Path.Combine(root, actorKey), new JObject { ["ClassName"] = "GameActor", ["Components"] = new JArray
                {
                    new JObject { ["Type"] = "TransformComp" },
                    new JObject { ["Type"] = "PrefabComp", ["Prefab"] = new JObject
                        { ["PrefabKey"] = AssetDatabase.AssetPathToGUID(Target + "/Prefabs/" + key + "Pickup.prefab") } },
                    new JObject { ["Type"] = "ItemComp", ["Item"] = new JObject { ["ItemKey"] = key } }
                } });
            }
            foreach (string key in new[] { "MasterSwordIntact", "BoulderBreaker", "LightscaleTrident" })
            {
                string path = Path.Combine(root, "Items/" + key + ".json");
                var item = JObject.Parse(File.ReadAllText(path));
                item["GroundActorConfigKey"] = "Actors/WorldWeapon_" + key + ".json";
                Write(path, item);
            }
        }

        private static void ImportTexture(string relative, bool normal, bool srgb)
        {
            string path = Target + "/" + relative;
            Copy(relative, path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = srgb;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 4096;
            importer.mipmapEnabled = true;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.SaveAndReimport();
        }
        private static void ImportIcons()
        {
            var catalog = JObject.Parse(File.ReadAllText(Source + "/Metadata/IconSources.json"));
            foreach (JObject row in (JArray)catalog["icons"])
            {
                string path = Target + "/" + (string)row["png"];
                Copy((string)row["png"], path);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 100;
                importer.sRGBTexture = true;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.maxTextureSize = 256;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
                Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sprite == null || sprite.rect.width != 256 || sprite.rect.height != 256)
                    throw new InvalidDataException("原版道具图标导入尺寸变化：" + row["itemKey"]);
            }
            Copy("Metadata/IconSources.json", Target + "/Metadata/IconSources.json");
        }
        private static void ImportMaterial(JObject row)
        {
            string path = Target + "/Materials/" + (string)row["material"] + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (material == null) { material = new Material(shader); AssetDatabase.CreateAsset(material, path); }
            material.shader = shader;
            material.SetTexture("_BaseMap", Texture((string)row["baseColor"]));
            JToken tint = row["tint"];
            material.SetColor("_BaseColor", new Color((float)tint[0], (float)tint[1], (float)tint[2], (float)tint[3]));
            bool normal = !string.IsNullOrEmpty((string)row["normalMap"]) && (int?)row["normalUv"] == 0;
            material.SetTexture("_BumpMap", normal ? Texture((string)row["normalMap"]) : null);
            if (normal) material.EnableKeyword("_NORMALMAP"); else material.DisableKeyword("_NORMALMAP");
            material.SetFloat("_Metallic", (float?)row["previewFallback"]?["metallic"] ?? 0);
            material.SetFloat("_Smoothness", (float?)row["previewFallback"]?["smoothness"] ?? 0.25f);
            bool clip = (bool?)row["alphaClip"] ?? false;
            material.SetFloat("_AlphaClip", clip ? 1 : 0);
            material.SetFloat("_Cutoff", (float?)row["cutoff"] ?? 0.5f);
            if (clip) material.EnableKeyword("_ALPHATEST_ON"); else material.DisableKeyword("_ALPHATEST_ON");
            material.SetFloat("_Cull", (float)CullMode.Off);
            material.SetFloat("_Surface", 0);
            material.SetFloat("_ZWrite", 1);
            material.renderQueue = clip ? (int)RenderQueue.AlphaTest : (int)RenderQueue.Geometry;
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssetIfDirty(material);
        }
        private static Texture2D Texture(string path) => string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(Target + "/" + path);
        private static void Write(string path, JObject value)
        {
            File.WriteAllText(path, value.ToString() + "\n");
            AssetDatabase.ImportAsset(FileUtil.GetLogicalPath(path));
        }
        private static void Copy(string relative, string target)
        {
            Folder(Path.GetDirectoryName(target).Replace('\\', '/'));
            File.Copy(Path.Combine(Source, relative), target, true);
            AssetDatabase.ImportAsset(target, ImportAssetOptions.ForceSynchronousImport);
        }
        private static void Folder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            Folder(parent); AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
