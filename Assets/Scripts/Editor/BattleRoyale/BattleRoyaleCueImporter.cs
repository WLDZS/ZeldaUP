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
using Object = UnityEngine.Object;

namespace Zelda.Editor.BattleRoyale
{
    /// <summary>显式导入原录音、原图与参数；ParticleSystem的体积、时长和着色为本项目适配。</summary>
    public static class BattleRoyaleCueImporter
    {
        public const string Target = "Assets/GameAsset/Items/BattleRoyale";
        public const string CueLibraryPath = Target + "/BattleRoyaleCueLibrary.asset";
        public const string SmokePrefabPath = Target + "/Effects/Prefabs/SmokeCloud.prefab";
        public const string ExplosionPrefabPath = Target + "/Effects/Prefabs/BombExplosion.prefab";
        public const string WarningPrefabPath = Target + "/Effects/Prefabs/BombWarning.prefab";
        public const string CircleMaterialPath = Target + "/Effects/Materials/Circle.mat";
        private static string Source => Path.GetFullPath(Path.Combine(Application.dataPath, "../../output/BattleRoyaleItems/Cues"));

        [MenuItem("Tools/Zelda/大逃杀/导入道具音效与特效")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new InvalidOperationException("请在脚本编译完成的编辑模式导入道具表现。");
            var audio = (JArray)JObject.Parse(File.ReadAllText(Source + "/AudioCatalog.json"))["clips"];
            var effects = (JArray)JObject.Parse(File.ReadAllText(Source + "/EffectCatalog.json"))["effects"];
            string[] expectedKeys = { "supply.meat", "supply.stamina", "smoke.burst", "bomb.warning", "bomb.explosion" };
            if (!audio.Select(a => (string)a["key"]).OrderBy(k => k).SequenceEqual(expectedKeys.OrderBy(k => k)))
                throw new InvalidDataException("道具音效清单必须正好包含五个既定Key。");
            foreach (string folder in new[] { "Audio", "Effects/Textures/Original", "Effects/Textures/Masks", "Effects/Materials", "Effects/Prefabs", "Metadata/Cues" })
                Folder(Target + "/" + folder);
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) throw new InvalidDataException("缺少URP无光照粒子shader。");
            var textures = new Dictionary<string, Texture2D>(StringComparer.Ordinal);
            foreach (JObject row in effects.SelectMany(e => e["textures"]).GroupBy(t => (string)t["name"]).Select(g => g.First()))
            {
                string name = (string)row["name"];
                string path = Target + "/Effects/Textures/Original/" + name + ".png";
                Copy((string)row["png"], path);
                ImportTexture(path, true);
                textures.Add(name, AssetDatabase.LoadAssetAtPath<Texture2D>(path));
            }
            Texture2D smokeMask = Mask(textures["HugeSmokeTexA_Alb"], "HugeSmokeTexA_Alb_Alpha");
            Texture2D explosionMask = Mask(textures["ExplosionSmoke_Fca"], "ExplosionSmoke_Fca_Alpha");
            Texture2D glowMask = Mask(textures["Bsc_Glow_02_Fi"], "Bsc_Glow_02_Fi_Alpha");
            Texture2D warningMask = Mask(textures["Glow06"], "Glow06_Alpha");
            Texture2D sparkMask = Mask(textures["LineSpark"], "LineSpark_Alpha");
            var smokeMaterial = Material("SmokeCloud", shader, smokeMask);
            var explosionMaterial = Material("ExplosionSmoke", shader, explosionMask);
            var glowMaterial = Material("ExplosionGlow", shader, glowMask);
            var warningMaterial = Material("BombWarning", shader, warningMask);
            var sparkMaterial = Material("BombWarningSpark", shader, sparkMask);
            Material("Circle", shader, null);
            Scene active = SceneManager.GetActiveScene();
            Object[] selection = Selection.objects;
            Scene stage = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(stage);
            try
            {
                JObject smokeSource = JObject.Parse(File.ReadAllText(Source + "/Metadata/Emitters/SmokeFruit/Obj_SmokeFruit_Smoke/001_Smoke.json"));
                GameObject smoke = BuildSmoke(stage, smokeMaterial, SourceTint(smokeSource));
                GameObject explosion = BuildExplosion(stage, explosionMaterial, glowMaterial);
                GameObject warning = BuildWarning(stage, warningMaterial, sparkMaterial);
                var entries = new List<CueBinding>();
                var audioReports = new List<object>();
                foreach (JObject row in audio)
                {
                    string key = (string)row["key"];
                    string path = Target + "/Audio/" + Path.GetFileName((string)row["wav"]);
                    Copy((string)row["wav"], path);
                    var importer = (AudioImporter)AssetImporter.GetAtPath(path);
                    importer.forceToMono = false;
                    importer.loadInBackground = false;
                    var settings = importer.defaultSampleSettings;
                    settings.preloadAudioData = true;
                    settings.compressionFormat = AudioCompressionFormat.PCM;
                    settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
                    settings.loadType = AudioClipLoadType.DecompressOnLoad;
                    importer.defaultSampleSettings = settings;
                    importer.SaveAndReimport();
                    var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                    if (clip == null || clip.samples != (int)row["samples"] || clip.frequency != (int)row["sampleRate"] || clip.channels != (int)row["channels"])
                        throw new InvalidDataException("原录音采样信息导入后不一致：" + key);
                    bool supply = key.StartsWith("supply.", StringComparison.Ordinal);
                    entries.Add(new CueBinding { Key = key, Prefab = key == "bomb.warning" ? warning : null,
                        AudioClips = new[] { clip }, AudioChannel = supply ? "item.supply" : "", SpatialBlend = supply ? 0f : 1f, LocalOnly = supply,
                        Socket = "Root", PositionSource = CuePositionSource.HitPoint, RotationSource = CueRotationSource.World,
                        Follow = key == "bomb.warning", LocalParticles = true, LocalScale = Vector3.one,
                        Volume = (float?)row["params"]?["Volume"] ?? 1f, Pitch = (float?)row["params"]?["Pitch"] ?? 1f,
                        MinDistance = 1f, MaxDistance = 30f });
                    audioReports.Add(new { key, path, clip.samples, clip.frequency, clip.channels });
                }
                var library = AssetDatabase.LoadAssetAtPath<CueLibrary>(CueLibraryPath);
                if (library == null) { library = ScriptableObject.CreateInstance<CueLibrary>(); AssetDatabase.CreateAsset(library, CueLibraryPath); }
                library.Entries = entries.ToArray();
                EditorUtility.SetDirty(library);
                AssetDatabase.SaveAssetIfDirty(library);
                foreach (string file in new[] { "AudioCatalog.json", "EffectCatalog.json" }) Copy(file, Target + "/Metadata/Cues/" + file);
                foreach (string file in Directory.GetFiles(Source + "/Metadata", "*", SearchOption.AllDirectories))
                {
                    string relative = "Metadata/" + Path.GetRelativePath(Source + "/Metadata", file).Replace('\\', '/');
                    Copy(relative, Target + "/Metadata/Cues/" + relative.Substring("Metadata/".Length));
                }
                var report = new
                {
                    passed = true, editModeOnly = true, rendered = false, runtimeVerified = false,
                    audio = audioReports, cueLibrary = CueLibraryPath,
                    smoke = ValidatePrefab(smoke, true, "HugeSmokeTexA_Alb_Alpha"),
                    explosion = ValidatePrefab(explosion, false, "ExplosionSmoke_Fca_Alpha"),
                    warning = ValidatePrefab(warning, true, "Glow06_Alpha"), circleMaterial = CircleMaterialPath,
                    smokeEnvelope = new { origin = "ground", horizontalRadiusMeters = 1f, heightMeters = 3f, runtimeScaling = "radius,1,radius" },
                    adaptation = "原纹理alpha用于真实粒子材质，原图/参数/曲线完整保留。体积、颜色混合、曲线、发射率与时长为Unity适配；未声称原生shader或实机效果一致。",
                    masks = "生成白RGB+原图A，未裁剪重绘；烟2x2原图块随机选择。原爆炸纹理的RGBA着色通道不直接用作最终颜色。",
                    sourceEmitters = new[] { "SmokeFruit/Obj_SmokeFruit_Smoke", "static/Chm_Explosion", "BombFruit/Wpn_ArrowCharge_Bomb_Complete_Spark" }
                };
                string json = JsonConvert.SerializeObject(report, Formatting.Indented) + "\n";
                File.WriteAllText(Source + "/UnityCueValidation.json", json);
                Copy("UnityCueValidation.json", Target + "/Metadata/Cues/UnityCueValidation.json");
                Debug.Log("已生成大逃杀音效库、烟雾、炸弹预告/爆炸和圈线材质；编辑态引用检查通过，未运行游戏。");
            }
            finally
            {
                if (active.IsValid() && active.isLoaded) SceneManager.SetActiveScene(active);
                EditorSceneManager.CloseScene(stage, true);
                Selection.objects = selection;
            }
        }

        private static GameObject BuildSmoke(Scene stage, Material material, Color tint)
        {
            var root = Root("SmokeCloud", stage);
            try
            {
                ParticleSystem particles = Particles(root, "Smoke", material, true, 2.4f);
                var main = particles.main;
                main.duration = 4f;
                main.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 2.4f);
                main.startSize = 1f;
                tint.a = .86f;
                main.startColor = tint;
                main.maxParticles = 64;
                var shape = particles.shape;
                shape.shapeType = ParticleSystemShapeType.Sphere;
                shape.radius = .5f;
                shape.scale = new Vector3(1f, 2f, 1f);
                shape.position = new Vector3(0f, 1.5f, 0f);
                var emission = particles.emission;
                emission.rateOverTime = 16f;
                emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 22) });
                Sheet(particles, 2, 2, true);
                Fade(particles, .08f, .8f);
                var size = particles.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, .7f), new Keyframe(.2f, 1f), new Keyframe(1f, 1f)));
                return PrefabUtility.SaveAsPrefabAsset(root, SmokePrefabPath);
            }
            finally { Object.DestroyImmediate(root); }
        }

        private static GameObject BuildExplosion(Scene stage, Material smokeMaterial, Material glowMaterial)
        {
            var root = Root("BombExplosion", stage);
            try
            {
                ParticleSystem smoke = Particles(root, "ExplosionSmoke", smokeMaterial, false, .85f);
                var main = smoke.main;
                main.startColor = new Color(.75f, .39f, .13f, .85f);
                main.startSize = .75f;
                var shape = smoke.shape;
                shape.shapeType = ParticleSystemShapeType.Sphere;
                shape.radius = .2f;
                shape.position = new Vector3(0f, .4f, 0f);
                var emission = smoke.emission;
                emission.rateOverTime = 0f;
                emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 12) });
                Sheet(smoke, 2, 2, true);
                Fade(smoke, .03f, .45f);
                var size = smoke.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, .35f, 1f, 1.8f));
                ParticleSystem glow = Particles(root, "ExplosionGlow", glowMaterial, false, .25f);
                main = glow.main;
                main.startColor = new Color(1f, .65f, .12f, 1f);
                main.startSize = 1.8f;
                shape = glow.shape;
                shape.enabled = false;
                glow.transform.localPosition = Vector3.up * .25f;
                emission = glow.emission;
                emission.rateOverTime = 0f;
                emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
                Fade(glow, .01f, .1f);
                return PrefabUtility.SaveAsPrefabAsset(root, ExplosionPrefabPath);
            }
            finally { Object.DestroyImmediate(root); }
        }

        private static GameObject BuildWarning(Scene stage, Material glowMaterial, Material sparkMaterial)
        {
            var root = Root("BombWarning", stage);
            try
            {
                ParticleSystem glow = Particles(root, "WarningGlow", glowMaterial, true, .24f);
                var main = glow.main;
                main.startColor = new Color(1f, .32f, .05f, .8f);
                main.startSize = .35f;
                var shape = glow.shape;
                shape.enabled = false;
                var emission = glow.emission;
                emission.rateOverTime = 8f;
                emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
                Fade(glow, .01f, .3f);
                ParticleSystem sparks = Particles(root, "WarningSparks", sparkMaterial, true, .24f);
                main = sparks.main;
                main.startColor = new Color(1f, .65f, .15f, .9f);
                main.startSize = .12f;
                main.startSpeed = .5f;
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                shape = sparks.shape;
                shape.shapeType = ParticleSystemShapeType.Sphere;
                shape.radius = .04f;
                emission = sparks.emission;
                emission.rateOverTime = 14f;
                Sheet(sparks, 4, 2, true);
                Fade(sparks, .02f, .3f);
                return PrefabUtility.SaveAsPrefabAsset(root, WarningPrefabPath);
            }
            finally { Object.DestroyImmediate(root); }
        }

        private static GameObject Root(string name, Scene stage)
        {
            var root = new GameObject(name);
            SceneManager.MoveGameObjectToScene(root, stage);
            return root;
        }

        private static ParticleSystem Particles(GameObject root, string name, Material material, bool loop, float lifetime)
        {
            var child = new GameObject(name);
            child.transform.SetParent(root.transform, false);
            var particles = child.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main;
            main.duration = 1f;
            main.loop = loop;
            main.playOnAwake = true;
            main.startLifetime = lifetime;
            main.startSpeed = 0f;
            main.gravityModifier = 0f;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = 64;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            var renderer = particles.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sortMode = ParticleSystemSortMode.Distance;
            return particles;
        }

        private static void Sheet(ParticleSystem particles, int columns, int rows, bool random)
        {
            var sheet = particles.textureSheetAnimation;
            sheet.enabled = true;
            sheet.numTilesX = columns;
            sheet.numTilesY = rows;
            sheet.animation = ParticleSystemAnimationType.WholeSheet;
            sheet.frameOverTime = 0f;
            if (random) sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 1f - 1f / (columns * rows));
        }

        private static void Fade(ParticleSystem particles, float fadeIn, float fadeOut)
        {
            var color = particles.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, fadeIn),
                        new GradientAlphaKey(1f, Mathf.Max(fadeIn, fadeOut)), new GradientAlphaKey(0f, 1f) });
            color.color = gradient;
        }

        private static Color SourceTint(JObject row)
        {
            JToken color = row["ParticleColor"];
            return new Color((float)color["Color0R"], (float)color["Color0G"], (float)color["Color0B"], 1f);
        }

        private static Material Material(string name, Shader shader, Texture2D texture)
        {
            string path = Target + "/Effects/Materials/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null) { material = new Material(shader); AssetDatabase.CreateAsset(material, path); }
            material.shader = shader;
            material.SetTexture("_BaseMap", texture);
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetFloat("_Cull", (float)CullMode.Off);
            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            material.DisableKeyword("_ALPHATEST_ON");
            material.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssetIfDirty(material);
            return material;
        }

        private static Texture2D Mask(Texture2D original, string name)
        {
            Color32[] pixels = original.GetPixels32();
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(255, 255, 255, pixels[i].a);
            var mask = new Texture2D(original.width, original.height, TextureFormat.RGBA32, false, true);
            try
            {
                mask.SetPixels32(pixels);
                mask.Apply();
                string path = Target + "/Effects/Textures/Masks/" + name + ".png";
                File.WriteAllBytes(path, mask.EncodeToPNG());
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                ImportTexture(path, false);
                return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }
            finally { Object.DestroyImmediate(mask); }
        }

        private static object ValidatePrefab(GameObject prefab, bool loop, string requiredMask)
        {
            ParticleSystem[] systems = prefab.GetComponentsInChildren<ParticleSystem>(true);
            if (systems.Length == 0 || systems.Any(p => p.main.loop != loop))
                throw new InvalidDataException("粒子循环设置不符：" + prefab.name);
            string[] maps = systems.Select(p => p.GetComponent<ParticleSystemRenderer>().sharedMaterial)
                .Select(m => m != null && m.shader != null && m.shader.name != "Hidden/InternalErrorShader" ? m.GetTexture("_BaseMap") : null)
                .Select(t => t == null ? "" : AssetDatabase.GetAssetPath(t)).ToArray();
            if (maps.Any(string.IsNullOrEmpty) || !maps.Any(p => p.EndsWith("/" + requiredMask + ".png", StringComparison.Ordinal)))
                throw new InvalidDataException("原图未实际绑定粒子材质：" + prefab.name);
            return new { path = AssetDatabase.GetAssetPath(prefab), systems = systems.Length, loop, textures = maps,
                localOrigin = new[] { prefab.transform.localPosition.x, prefab.transform.localPosition.y, prefab.transform.localPosition.z } };
        }

        private static void ImportTexture(string path, bool readable)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Default;
            importer.isReadable = readable;
            importer.sRGBTexture = false;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = false;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = 4096;
            importer.SaveAndReimport();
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
            Folder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
