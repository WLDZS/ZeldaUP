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
    /// <summary>原版道具 ELink、发射器、纹理、primitive 与曲线的显式导入；原生粒子调度/环境渲染仍是适配。</summary>
    public static class BattleRoyaleCueImporter
    {
        public const string Target = "Assets/GameAsset/Items/BattleRoyale";
        public const string CueLibraryPath = Target + "/BattleRoyaleCueLibrary.asset";
        public const string SmokePrefabPath = Target + "/Effects/Prefabs/SmokeCloud.prefab";
        public const string ExplosionPrefabPath = Target + "/Effects/Prefabs/BombExplosion.prefab";
        public const string WarningPrefabPath = Target + "/Effects/Prefabs/BombWarning.prefab";
        public const string CircleMaterialPath = Target + "/Effects/Materials/Circle.mat";
        private static string Project => Path.GetFullPath(Path.Combine(Application.dataPath, "../.."));
        private static string Source => Project + "/output/BattleRoyaleItems/Cues";
        private static string Research => Project + "/work/research/OriginalPlayerPresentation20261117/Effects";
        private const string ExplosionSmokeName = "002_ExplosionSmoke";
        private const string ExplosionSmokeMeshPath = Target + "/Effects/Meshes/ExplosionEmission_3843044002.asset";
        private const ulong ExplosionSmokeMeshId = 3843044002;
        private const float StepsPerSecond = 30f;
        private const int CurveSamples = 128;

        [MenuItem("Tools/Zelda/大逃杀/导入道具音效与特效")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new InvalidOperationException("请在脚本编译完成的编辑模式导入道具表现。");
            var audio = (JArray)JObject.Parse(File.ReadAllText(Source + "/AudioCatalog.json"))["clips"];
            var plan = JObject.Parse(File.ReadAllText(Research + "/ItemEffectImportPlan.json"));
            string[] expectedKeys = { "supply.meat", "supply.stamina", "smoke.burst", "bomb.warning", "bomb.explosion" };
            if (!audio.Select(a => (string)a["key"]).OrderBy(k => k).SequenceEqual(expectedKeys.OrderBy(k => k)))
                throw new InvalidDataException("道具音效清单必须正好包含五个既定Key。");
            foreach (string folder in new[] { "Audio", "Effects/Textures/Original", "Effects/Materials/Original", "Effects/Meshes", "Effects/Prefabs", "Metadata/Cues/OriginalItem" })
                Folder(Target + "/" + folder);
            Shader shader = Shader.Find("Zelda/Effects/OriginalItem");
            if (shader == null) throw new InvalidDataException("缺少 Zelda/Effects/OriginalItem shader。");
            var textures = new Dictionary<ulong, Texture2D>();
            foreach (JObject row in plan["textures"])
            {
                string path = Target + "/Effects/Textures/Original/" + (string)row["name"] + ".png";
                CopyAbsolute(Project + "/" + (string)row["png"], path);
                ImportTexture(path);
                textures.Add((ulong)row["guid"], AssetDatabase.LoadAssetAtPath<Texture2D>(path));
            }
            var meshes = BuildMeshes(plan);
            var circle = AssetDatabase.LoadAssetAtPath<Material>(CircleMaterialPath);
            if (circle == null)
            {
                circle = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
                AssetDatabase.CreateAsset(circle, CircleMaterialPath);
            }
            Scene active = SceneManager.GetActiveScene();
            Object[] selection = Selection.objects;
            Scene stage = EditorSceneManager.NewPreviewScene();
            try
            {
                GameObject smoke = BuildEffect(stage, "SmokeCloud", SmokePrefabPath, plan, shader, textures, meshes);
                GameObject explosion = BuildEffect(stage, "BombExplosion", ExplosionPrefabPath, plan, shader, textures, meshes);
                GameObject warning = BuildEffect(stage, "BombWarning", WarningPrefabPath, plan, shader, textures, meshes);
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
                foreach (string file in Directory.GetFiles(Research, "*.json", SearchOption.TopDirectoryOnly))
                    CopyAbsolute(file, Target + "/Metadata/Cues/OriginalItem/" + Path.GetFileName(file));
                foreach (JToken row in plan["layers"])
                    CopyAbsolute(Project + "/" + (string)row["json"], Target + "/Metadata/Cues/OriginalItem/" + (string)row["group"] + "/" + (string)row["name"] + ".json");
                var report = new
                {
                    passed = true, editModeOnly = true, rendered = false, runtimeVerified = false,
                    audio = audioReports, cueLibrary = CueLibraryPath,
                    smoke = ValidatePrefab(smoke, 5), explosion = ValidatePrefab(explosion, 9), warning = ValidatePrefab(warning, 4),
                    textures = textures.Count, meshes = meshes.Count, stepsPerSecond = StepsPerSecond, unitsToMeters = 1f,
                    sourceChain = plan["sourceChain"], smokeDistribution = plan["smokeDistribution"],
                    limitations = plan["limitations"],
                    adaptation = "原始纹理 RGBA、primitive 顶点/UV/Alpha、HDR 双色曲线、尺寸/寿命和事件比例进入运行资源；源 shader 核心公式按保留译码适配。原生环境、密度驱动、随机/体积/速度拉伸和全部着色程序未完整闭合；未声称原版像素一致。"
                };
                File.WriteAllText(Research + "/UnityCueValidation.json", JsonConvert.SerializeObject(report, Formatting.Indented) + "\n");
                CopyAbsolute(Research + "/UnityCueValidation.json", Target + "/Metadata/Cues/OriginalItem/UnityCueValidation.json");
                Debug.Log("已生成原道具特效：5 层破裂烟、4 层投掷炸弹预告、9 层爆炸（deferred Light 禁画）。仅编辑态构建，未声称原版运行画面一致。");
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(stage);
                if (active.IsValid() && active.isLoaded) SceneManager.SetActiveScene(active);
                Selection.objects = selection;
            }
        }

        [MenuItem("Tools/Zelda/大逃杀/更新炸弹爆炸素材")]
        public static void ImportExplosionSources()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new InvalidOperationException("请在脚本编译完成的编辑模式更新爆炸素材。");

            string sourceDirectory = Project + "/output/BattleRoyaleItems/BombExplosion/Emitters/Chm_Explosion";
            var root = PrefabUtility.LoadPrefabContents(ExplosionPrefabPath);
            try
            {
                var clock = root.GetComponent<OriginalItemEffectClock>();
                var particles = root.GetComponentsInChildren<ParticleSystem>(true);
                var smoke = particles.SingleOrDefault(ps => ps.name == ExplosionSmokeName);
                if (clock == null || particles.Length != 9 || smoke == null)
                    throw new InvalidDataException("BombExplosion 必须包含时钟及主烟在内的九个爆炸发射器。");

                JToken volume = null;
                clock.Emitters = particles.Select(ps =>
                {
                    string path = Path.Combine(sourceDirectory, ps.name + ".json");
                    var data = JObject.Parse(File.ReadAllText(path));
                    if (ps == smoke) volume = data["ShapeInfo"];
                    return EmitterCurves(ps, path, data);
                }).ToArray();
                ConfigureExplosionSmokeShape(smoke, volume);
                ConfigureExplosionPresentation(root);
                PrefabUtility.SaveAsPrefabAsset(root, ExplosionPrefabPath, out bool saved);
                if (!saved)
                    throw new IOException("无法保存爆炸特效 prefab。");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        internal static void ConfigureExplosionPresentation(GameObject root)
        {
            ConfigureExplosionSpark(root.transform.Find("005_Spark_S").GetComponent<ParticleSystem>(),
                new Vector2(.024f, .059f), new Vector2(10f, 24f), 1.1f, 0f);
            ConfigureExplosionSpark(root.transform.Find("006_Spark_M").GetComponent<ParticleSystem>(),
                new Vector2(.038f, .080f), new Vector2(8f, 17f), 1.55f, .35f);

            Transform lightNode = root.transform.Find("000_PointLight");
            lightNode.localPosition = Vector3.up * .32f;
            var light = lightNode.GetComponent<Light>();
            if (light == null) light = lightNode.gameObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, .58f, .28f);
            light.intensity = 6.5f;
            light.range = 4.6f;
            light.shadows = LightShadows.None;
        }

        private static void ConfigureExplosionSpark(ParticleSystem particles, Vector2 width, Vector2 speed, float peak, float gravity)
        {
            var main = particles.main;
            main.startSize3D = false;
            main.startSize = new ParticleSystem.MinMaxCurve(width.x, width.y);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
            main.startRotation3D = false;
            main.startRotation = 0f;
            main.gravityModifier = gravity;
            var shape = particles.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = .12f;
            shape.randomPositionAmount = 0f;
            var force = particles.forceOverLifetime;
            force.enabled = false;
            var velocity = particles.velocityOverLifetime;
            velocity.enabled = false;
            var spin = particles.rotationOverLifetime;
            spin.enabled = false;
            var drag = particles.limitVelocityOverLifetime;
            drag.separateAxes = false;
            drag.limit = float.MaxValue;

            var size = particles.sizeOverLifetime;
            size.enabled = true;
            size.separateAxes = false;
            var taper = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(.40f, .63f), new Keyframe(1f, .18f));
            size.size = new ParticleSystem.MinMaxCurve(1f, taper);

            var renderer = particles.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.cameraVelocityScale = 0f;
            renderer.velocityScale = .012f;
            renderer.lengthScale = 1.9f;
            renderer.rotateWithStretchDirection = true;
            Material material = renderer.sharedMaterial;
            material.SetVector("_SourceGeometry", Vector4.zero);
            material.SetFloat("_SourcePrimitive", 0f);
            material.SetFloat("_SourceDepthOffset", 0f);
            material.SetFloat("_SparkDisplayPeak", peak);
            material.SetVector("_SparkTint", new Vector4(1f, .91f, .30f, 1f));
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssetIfDirty(material);
        }

        private static void ConfigureExplosionSmokeShape(ParticleSystem smoke, JToken volume)
        {
            string path = Project + $"/output/BattleRoyaleItems/BombExplosion/Geometry/PRIM-{ExplosionSmokeMeshId}.json";
            var source = JObject.Parse(File.ReadAllText(path));
            if ((int)volume["VolumeType"] != 15 || (ulong)volume["PrimitiveIndex"] != ExplosionSmokeMeshId
                || (ulong)source["primitiveId"] != ExplosionSmokeMeshId)
                throw new InvalidDataException("爆炸主烟的原发射网格引用不匹配。");

            Vector3[] vertices = source["positions"].Select(Vec).ToArray();
            Vector3[] normals = source["normals"].Select(Vec).ToArray();
            int[] triangles = source["indices"].Select(v => (int)v).ToArray();
            if (vertices.Length == 0 || normals.Length != vertices.Length
                || triangles.Length == 0 || triangles.Length % 3 != 0 || triangles.Any(i => i < 0 || i >= vertices.Length))
                throw new InvalidDataException("爆炸主烟的原发射网格顶点或索引无效。");

            var imported = new Mesh
            {
                name = "ExplosionEmission_3843044002",
                vertices = vertices,
                normals = normals,
                triangles = triangles
            };
            imported.RecalculateBounds();
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(ExplosionSmokeMeshPath);
            if (mesh == null)
            {
                mesh = imported;
                AssetDatabase.CreateAsset(mesh, ExplosionSmokeMeshPath);
            }
            else
            {
                // The existing prefab can already reference this mesh during a reimport.
                EditorUtility.CopySerialized(imported, mesh);
                Object.DestroyImmediate(imported);
                EditorUtility.SetDirty(mesh);
                AssetDatabase.SaveAssetIfDirty(mesh);
            }

            // Unity samples the source triangles for birth positions. Existing Smoke_L stays the render mesh.
            var shape = smoke.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Mesh;
            shape.meshShapeType = ParticleSystemMeshShapeType.Triangle;
            shape.mesh = mesh;
            shape.scale = Vector(volume, "VolumeFormScale");
        }

        private static Dictionary<string, Mesh> BuildMeshes(JObject plan)
        {
            var result = new Dictionary<string, Mesh>(StringComparer.Ordinal);
            foreach (JToken row in plan["meshes"])
            {
                var source = JObject.Parse(File.ReadAllText(Project + "/" + (string)row["json"]));
                JToken shape = source["shapes"].Single(), attributes = shape["attributes"];
                string key = (string)row["package"] + "_" + (string)row["id"];
                string path = Target + "/Effects/Meshes/" + key + ".asset";
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (mesh == null) { mesh = new Mesh { name = (string)source["Name"] }; AssetDatabase.CreateAsset(mesh, path); }
                mesh.Clear();
                // These source planar meshes already use the source VS local plane; no arbitrary axis/size bake.
                mesh.vertices = attributes["_p0"]["data"].Select(Vec).ToArray();
                mesh.normals = attributes["_n0"]["data"].Select(Vec).ToArray();
                mesh.uv = attributes["_u0"]["data"].Select(Uv).ToArray();
                mesh.uv2 = attributes["_u1"] != null ? attributes["_u1"]["data"].Select(Uv).ToArray() : mesh.uv;
                // Keep the unscaled source plane for the original directional vertex path.
                // Unity's Position stream has already been billboarded/rotated by its particle renderer.
                mesh.SetUVs(2, mesh.vertices.Select(v => new Vector2(v.x, v.y)).ToList());
                mesh.SetUVs(3, mesh.vertices.Select(v => new Vector2(v.z, 0f)).ToList());
                mesh.colors32 = attributes["_c0"] != null
                    ? attributes["_c0"]["data"].Select(v => (Color32)new Color((float)v[0], (float)v[1], (float)v[2], (float)v[3])).ToArray()
                    : Enumerable.Repeat((Color32)Color.white, mesh.vertexCount).ToArray();
                JToken lod = shape["lods"].First();
                if ((string)lod["primitiveType"] != "Triangles") throw new InvalidDataException("尚未支持的源 mesh 索引模式。" + key);
                mesh.triangles = lod["indices"].Select(v => (int)v + (int)lod["FirstVertex"]).ToArray();
                mesh.RecalculateBounds();
                EditorUtility.SetDirty(mesh);
                AssetDatabase.SaveAssetIfDirty(mesh);
                result.Add(key, mesh);
            }
            return result;
        }

        private static GameObject BuildEffect(Scene scene, string group, string path, JObject plan, Shader shader,
            Dictionary<ulong, Texture2D> textures, Dictionary<string, Mesh> meshes)
        {
            var root = new GameObject(group);
            SceneManager.MoveGameObjectToScene(root, scene);
            try
            {
                int order = 0;
                var emitters = new List<OriginalItemEffectClock.Emitter>();
                foreach (JToken row in plan["layers"].Where(r => (string)r["group"] == group))
                {
                    string source = Project + "/" + (string)row["json"];
                    JObject data = JObject.Parse(File.ReadAllText(source));
                    var child = new GameObject((string)row["name"]);
                    child.transform.SetParent(root.transform, false);
                    var ps = child.AddComponent<ParticleSystem>();
                    Configure(ps, row, data, BuildMaterial(shader, group, row, data, textures), meshes, order++);
                    emitters.Add(EmitterCurves(ps, source, data));
                }
                root.AddComponent<OriginalItemEffectClock>().Emitters = emitters.ToArray();
                if (group == "BombExplosion") ConfigureExplosionPresentation(root);
                return PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { Object.DestroyImmediate(root); }
        }

        private static void Configure(ParticleSystem ps, JToken row, JObject data, Material material,
            Dictionary<string, Mesh> meshes, int order)
        {
            JToken info = data["EmitterInfo"], emitData = data["Emission"], particle = data["ParticleData"], scale = data["ParticleScale"];
            JToken animation = data["EmitterStatic"], velocity = data["ParticleVelocity"], volume = data["ShapeInfo"];
            float eventScale = (float)row["eventScale"];
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.transform.localPosition = Vec(row["eventPosition"]) + Vector(info, "Trans") * eventScale;
            ps.transform.localRotation = Quaternion.Euler(Vector(info, "Rotate") * Mathf.Rad2Deg);
            ps.transform.localScale = Vector(info, "Scale") * eventScale;
            bool infinite = (bool)particle["InfiniteLife"], once = (bool)emitData["isOneTime"];
            float life = Number(particle, "Life") / StepsPerSecond;
            float interval = Mathf.Max(1f, Number(emitData, "Interval")) / StepsPerSecond;
            int count = Mathf.RoundToInt(Number(emitData, "Rate"));
            var main = ps.main;
            main.duration = Mathf.Max(interval, life);
            main.loop = !once;
            main.playOnAwake = true;
            main.startDelay = Number(emitData, "Start") / StepsPerSecond;
            main.startLifetime = infinite ? new ParticleSystem.MinMaxCurve(float.PositiveInfinity)
                : new ParticleSystem.MinMaxCurve(Mathf.Max(1f / StepsPerSecond, life * (1f - Number(particle, "LifeRandom") / 100f)), life);
            main.startSpeed = RandomRange(Number(velocity, "AllDirection") * StepsPerSecond, Number(velocity, "VelRandom"));
            main.startColor = Color.white;
            Vector3 initialSize = Vector(scale, "Scale"), sizeRandom = Vector(scale, "ScaleRandom");
            bool uniform = initialSize.x == initialSize.y && initialSize.y == initialSize.z
                && sizeRandom.x == sizeRandom.y && sizeRandom.y == sizeRandom.z;
            main.startSize3D = !uniform;
            if (uniform) main.startSize = SizeRange(initialSize.x, sizeRandom.x); // One native random shared by all XYZ.
            else
            {
                main.startSizeX = SizeRange(initialSize.x, sizeRandom.x);
                main.startSizeY = SizeRange(initialSize.y, sizeRandom.y);
                main.startSizeZ = SizeRange(initialSize.z, sizeRandom.z);
            }
            main.startRotation3D = true;
            main.startRotationX = Rotation(animation, "X");
            main.startRotationY = Rotation(animation, "Y");
            main.startRotationZ = Rotation(animation, "Z");
            main.gravityModifier = 0f;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            main.maxParticles = Mathf.Max(count * 2, Mathf.CeilToInt(count * life / interval) + count);
            var emission = ps.emission;
            emission.rateOverTime = once ? 0f : Number(emitData, "Rate") / interval;
            emission.SetBursts(once ? new[] { new ParticleSystem.Burst(0f, (short)count) } : Array.Empty<ParticleSystem.Burst>());
            var shape = ps.shape;
            int kind = (int)volume["VolumeType"];
            shape.enabled = kind != 0;
            if ((string)row["group"] == "BombExplosion" && (string)row["name"] == ExplosionSmokeName)
                ConfigureExplosionSmokeShape(ps, volume);
            else
            {
                // Other source volume types use their existing Unity shape adapters.
                shape.shapeType = kind == 2 ? ParticleSystemShapeType.Circle : kind == 6 ? ParticleSystemShapeType.Hemisphere : ParticleSystemShapeType.Sphere;
                shape.radius = Mathf.Max(Number(volume, "VolumeRadiusX"), Number(volume, "VolumeRadiusY"), Number(volume, "VolumeRadiusZ"));
            }
            shape.randomPositionAmount = Number(emitData, "PositionRandom");
            var force = ps.forceOverLifetime;
            float gravity = Number(emitData, "GravityScale") * StepsPerSecond * StepsPerSecond;
            force.enabled = gravity != 0f;
            force.space = (bool)emitData["IsWorldGravity"] ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
            force.x = Number(emitData, "GravityDirX") * gravity;
            force.y = Number(emitData, "GravityDirY") * gravity;
            force.z = Number(emitData, "GravityDirZ") * gravity;
            var movement = ps.velocityOverLifetime;
            float designated = Number(velocity, "DesignatedDirScale") * StepsPerSecond;
            movement.enabled = designated != 0f;
            movement.space = ParticleSystemSimulationSpace.Local;
            movement.x = Number(velocity, "DesignatedDirX") * designated;
            movement.y = Number(velocity, "DesignatedDirY") * designated;
            movement.z = Number(velocity, "DesignatedDirZ") * designated;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.separateAxes = true;
            size.x = new ParticleSystem.MinMaxCurve(1f, Curve(animation, "ScaleAnim", "NumScaleKeys", "X", 1f));
            size.y = new ParticleSystem.MinMaxCurve(1f, Curve(animation, "ScaleAnim", "NumScaleKeys", "Y", 1f));
            size.z = new ParticleSystem.MinMaxCurve(1f, Curve(animation, "ScaleAnim", "NumScaleKeys", "Z", 1f));
            var spin = ps.rotationOverLifetime;
            spin.enabled = Vector(animation, "RotateAdd") != Vector3.zero;
            spin.separateAxes = true;
            spin.x = Number(animation, "RotateAddX") * StepsPerSecond;
            spin.y = Number(animation, "RotateAddY") * StepsPerSecond;
            spin.z = Number(animation, "RotateAddZ") * StepsPerSecond;
            var drag = ps.limitVelocityOverLifetime;
            float air = Number(animation, "AirRes");
            drag.enabled = air > 0f && air < 1f;
            drag.drag = air > 0f ? -Mathf.Log(air) * StepsPerSecond : 0f;
            drag.multiplyDragByParticleSize = false;
            drag.multiplyDragByParticleVelocity = false;
            drag.limit = float.MaxValue;
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            bool mesh = meshes.TryGetValue((string)row["package"] + "_" + (string)particle["PrimitiveID"], out Mesh primitive);
            renderer.renderMode = mesh ? ParticleSystemRenderMode.Mesh : ParticleSystemRenderMode.Billboard;
            if (mesh) renderer.mesh = primitive;
            renderer.alignment = (int)particle["BillboardType"] == 3 ? ParticleSystemRenderSpace.Local : ParticleSystemRenderSpace.View;
            renderer.enabled = (int)info["IsParticleDraw"] != 0 && (int)info["DrawPath"] != 6;
            renderer.pivot = new Vector3(Number(animation, "CenterX") * .5f, Number(animation, "CenterY") * .5f, 0f);
            renderer.sortingOrder = order;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.SetActiveVertexStreams(new List<ParticleSystemVertexStream> { ParticleSystemVertexStream.Position,
                ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV, ParticleSystemVertexStream.UV2,
                ParticleSystemVertexStream.UV3, ParticleSystemVertexStream.UV4,
                ParticleSystemVertexStream.AgePercent, ParticleSystemVertexStream.StableRandomX,
                ParticleSystemVertexStream.InvStartLifetime, ParticleSystemVertexStream.Center,
                ParticleSystemVertexStream.Velocity, ParticleSystemVertexStream.SizeXYZ, ParticleSystemVertexStream.Rotation3D });
            material.SetFloat("_SourcePrimitive", mesh ? 1f : 0f);
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssetIfDirty(material);
        }

        private static Material BuildMaterial(Shader shader, string group, JToken row, JObject data, Dictionary<ulong, Texture2D> textures)
        {
            string name = group + "_" + (string)row["name"];
            string path = Target + "/Effects/Materials/Original/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null) { material = new Material(shader); AssetDatabase.CreateAsset(material, path); }
            material.shader = shader;
            string[] slots = { "_BaseMap", "_DetailMap", "_GlowMap" };
            for (int i = 0; i < 3; i++)
            {
                ulong id = (ulong)data["Sampler" + i]["TextureID"];
                material.SetTexture(slots[i], textures.TryGetValue(id, out Texture2D texture) ? texture : Texture2D.whiteTexture);
                ConfigureUv(material, data, i);
            }
            material.SetVector("_UvChannels", new Vector4((int)data["TextureAnim0"]["UvChannel"], (int)data["TextureAnim1"]["UvChannel"], (int)data["TextureAnim2"]["UvChannel"], 0f));
            int mode = (int)row["shaderMode"];
            material.SetFloat("_Mode", mode);
            material.SetFloat("_InfiniteLife", (bool)data["ParticleData"]["InfiniteLife"] ? 1f : 0f);
            material.SetFloat("_SourceLife", Number(data["ParticleData"], "Life"));
            material.SetFloat("_ColorScale", Number(data["EmitterStatic"], "ColorScale"));
            material.SetVector("_EmitterColor0", EmitterColor(data, 0));
            material.SetVector("_EmitterColor1", EmitterColor(data, 1));
            material.SetVector("_SourceGeometry", new Vector4((int)data["ParticleData"]["BillboardType"],
                (int)data["ParticleScale"]["EnableAddScaleY"] == 0 ? 0f : Number(data["EmitterStatic"], "AddVelToScale"),
                Number(data["EmitterStatic"], "CenterX"), Number(data["EmitterStatic"], "CenterY")));
            material.SetFloat("_SourceDepthOffset", Number(data["EmitterStatic"], "Padding"));
            material.SetFloat("_SoftParticleDistance", (int)data["ParticleColor"]["IsSoftParticle"] == 0 ? 0f : Number(data["EmitterStatic"], "SoftPartcileDist"));
            material.SetFloat("_AlphaThreshold", Number(data["EmitterStatic"], "AlphaThreshold"));
            material.SetFloat("_SmokeDensity", 1f);
            material.SetFloat("_EventAlpha", 1f);
            material.SetFloat("_EmitterFadeIn", (int)data["EmitterInfo"]["IsAlphaFadeIn"] != 0 ? Number(data["EmitterInfo"], "FadeInTime") / StepsPerSecond : 0f);
            material.SetVector("_NearDistance", new Vector4(Number(data["EmitterStatic"], "NearDistAlphaParam1"), Number(data["EmitterStatic"], "NearDistAlphaParam2"), (int)data["ParticleColor"]["IsNearDistAlpha"], 0f));
            // SmokeBomb persistent distortion constants are recovered from BNSH frag constant bank1.
            material.SetVector("_SourceParameter", mode == 13 ? new Vector4(.05f, .025f, 0f, 0f)
                : mode == 10 || mode == 11 ? new Vector4(.08f, .03f, 0f, 0f)
                : new Vector4(Number(data["EmitterStatic"], "Coefficient0"), Number(data["EmitterStatic"], "Coefficient1"), 0f, 0f));
            material.SetTexture("_CurveMap", ColorCurves(name, data));
            material.SetVector("_RandomColorRows", new Vector4((string)data["ParticleColor"]["Color0Type"] == "3" ? Mathf.Max(1, (int)data["EmitterStatic"]["NumColor0Keys"]) : 0,
                (string)data["ParticleColor"]["Color1Type"] == "3" ? Mathf.Max(1, (int)data["EmitterStatic"]["NumColor1Keys"]) : 0, 0f, 0f));
            JToken state = data["RenderState"];
            bool blend = (bool)state["IsBlendEnable"];
            material.SetFloat("_SrcBlend", (float)(blend ? BlendMode.SrcAlpha : BlendMode.One));
            material.SetFloat("_DstBlend", (float)(!blend ? BlendMode.Zero : (int)state["BlendType"] == 0 ? BlendMode.OneMinusSrcAlpha : BlendMode.One));
            material.SetFloat("_ZTest", (bool)state["IsDepthTest"] ? (float)CompareFunction.LessEqual : (float)CompareFunction.Always);
            material.SetFloat("_ZWrite", (bool)state["IsDepthMask"] ? 1f : 0f);
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssetIfDirty(material);
            return material;
        }
    private static void ConfigureUv(UnityEngine.Material material, JObject data, int slot)
    {
        JToken animation = data["TextureAnim" + slot], sampler = data["Sampler" + slot];
        JToken scroll = data["EmitterStatic"]["TexScrollAnim" + slot];
        JToken pattern = data["EmitterStatic"]["TexPatternAnim" + slot];
        bool scale = (bool)animation["IsScale"], move = (bool)animation["IsScroll"], rotate = (bool)animation["IsRotate"];
        string prefix = "_Uv" + slot;
        material.SetVector(prefix + "Transform", new Vector4(
            scale ? Number(scroll, "ScaleX") : 1f, scale ? Number(scroll, "ScaleY") : 1f,
            move ? Number(scroll, "ScrollX") : 0f, move ? Number(scroll, "ScrollY") : 0f));
        material.SetVector(prefix + "Velocity", new Vector4(
            scale ? Number(scroll, "ScaleAddX") : 0f, scale ? Number(scroll, "ScaleAddY") : 0f,
            move ? Number(scroll, "ScrollAddX") : 0f, move ? Number(scroll, "ScrollAddY") : 0f));
        material.SetVector(prefix + "Random", new Vector4(
            scale ? Number(scroll, "ScaleRandomX") : 0f, scale ? Number(scroll, "ScaleRandomY") : 0f,
            move ? Number(scroll, "ScrollRandomX") : 0f, move ? Number(scroll, "ScrollRandomY") : 0f));
        material.SetVector(prefix + "Rotation", rotate
            ? new Vector4(Number(scroll, "Rotation"), Number(scroll, "RotationAdd"), Number(scroll, "RotationRandom"), 0f)
            : Vector4.zero);
        material.SetVector(prefix + "Wrap", new Vector4(Wrap(sampler, "WrapU"), Wrap(sampler, "WrapV"), 0f, 0f));
        int repeat = (int)animation["Repeat"];
        bool arrayAtlas = (ulong)sampler["TextureID"] == 1171335233;

        // 原顶点程序使用Repeat倍数/UVDiv；例如Spike的2/2=1，不能把整张尖峰再切半。
        material.SetVector(prefix + "Grid", new Vector4(arrayAtlas ? 2f : Number(scroll, "UVDivX"), arrayAtlas ? 2f : Number(scroll, "UVDivY"),
            (repeat & 1) != 0 ? 2f : 1f, (repeat & 2) != 0 ? 2f : 1f));
        material.SetVector(prefix + "Pattern", new Vector4(Number(pattern, "Num"), (int)animation["PatternAnimType"],
            Number(pattern, "Frequency"), (int)animation["IsPatAnimLoopRandom"]));
        int patternType = (int)animation["PatternAnimType"];
        // Random selects directly from NumRandom tiles; Num/Table belong to the
        // timed pattern path. Debris30 is a 6x5 atlas with NumRandom=30 even
        // though Num=2 and the unused Table is all-zero (source VS91/92).
        bool randomPattern = patternType == 4;
        int count = Mathf.Clamp(Mathf.RoundToInt(Number(pattern, randomPattern ? "NumRandom" : "Num")), 1, 32);
        int[] frames = pattern["Table"].Take(count).Select(value => (int)value).ToArray();
        bool identity = frames.SequenceEqual(Enumerable.Range(0, count));
        if (patternType != 0 && !randomPattern && !identity && frames.Any(value => value != 0))
            throw new InvalidOperationException("道具特效尚未支持此纹理帧表：" + slot);
        material.SetVector(prefix + "Frames", new Vector4(arrayAtlas ? 4 : count, arrayAtlas || randomPattern || identity ? 1f : 0f,
            (int)animation["InvRandU"], (int)animation["InvRandV"]));
    }

    private static float Wrap(JToken sampler, string axis)
        => (string)sampler[axis] switch
        {
            "ClampEdge" => 0f,
            "Repeat" => 1f,
            "Mirror" => 2f,
            _ => throw new InvalidOperationException("道具特效尚未支持此纹理寻址模式：" + sampler[axis])
        };

    private static Texture2D ColorCurves(string name, JObject data)
    {
        string path = Target + "/Effects/Materials/Original/" + name + "_Curves.asset";
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (texture == null)
        {
            texture = new Texture2D(CurveSamples, 5, TextureFormat.RGBAHalf, false, true) { name = name + " color curves" };
            AssetDatabase.CreateAsset(texture, path);
        }
        if (texture.width != CurveSamples || texture.height != 5)
            texture.Reinitialize(CurveSamples, 5, TextureFormat.RGBAHalf, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;
        JToken animation = data["EmitterStatic"], color = data["ParticleColor"];
        var pixels = new Color[CurveSamples * 5];
        for (int row = 0; row < 2; row++)
        {
            string source = "Color" + row, alpha = "Alpha" + row;
            var r = ColorCurve(animation, color, source, "X", Number(color, source + "R"));
            var g = ColorCurve(animation, color, source, "Y", Number(color, source + "G"));
            var b = ColorCurve(animation, color, source, "Z", Number(color, source + "B"));
            var a = ColorCurve(animation, color, alpha, "X", Number(color, alpha));
            for (int i = 0; i < CurveSamples; i++)
            {
                float t = i / (CurveSamples - 1f);
                Color value = new Color(r.Evaluate(t), g.Evaluate(t), b.Evaluate(t), a.Evaluate(t));
                // Source VS92 indexes Color0/1 palettes with the same stable particle random
                // (92.vert.glsl:373-421); type3 is not an age curve despite stale decoder enum.
                if ((string)color[source + "Type"] == "3")
                {
                    int count = Mathf.Max(1, (int)animation["Num" + source + "Keys"]);
                    JToken entry = animation[source]["Keys"][Mathf.Min(count - 1, Mathf.FloorToInt(t * count))];
                    value.r = Number(entry, "X"); value.g = Number(entry, "Y"); value.b = Number(entry, "Z");
                }
                pixels[row * CurveSamples + i] = value;
            }
        }
        for (int i = 0; i < CurveSamples; i++)
        {
            float t = i / (CurveSamples - 1f);
            pixels[CurveSamples * 2 + i] = new Color(
                Curve(animation, "Anim1Keys", "NumAnim2Keys", "X", 0f).Evaluate(t),
                Curve(animation, "Anim1Keys", "NumAnim2Keys", "Y", 0f).Evaluate(t),
                Curve(animation, "Anim1Keys", "NumAnim2Keys", "Z", 0f).Evaluate(t), 0f);
            pixels[CurveSamples * 3 + i] = new Color(
                Curve(animation, "Anim2Keys", "NumAnim3Keys", "X", 0f).Evaluate(t),
                Curve(animation, "Anim2Keys", "NumAnim3Keys", "Y", 0f).Evaluate(t),
                Curve(animation, "Anim2Keys", "NumAnim3Keys", "Z", 0f).Evaluate(t), 0f);
            pixels[CurveSamples * 4 + i] = new Color(
                Curve(animation, "ParamAnim", "NumParamKeys", "X", 0f).Evaluate(t),
                Curve(animation, "ParamAnim", "NumParamKeys", "Y", 0f).Evaluate(t),
                Curve(animation, "ParamAnim", "NumParamKeys", "Z", 0f).Evaluate(t), 0f);
        }
        texture.SetPixels(pixels);
        texture.Apply(false, false);
        EditorUtility.SetDirty(texture);
        AssetDatabase.SaveAssetIfDirty(texture);
        return texture;
    }

    private static AnimationCurve ColorCurve(JToken animation, JToken color, string name, string axis, float initial)
    {
        switch ((string)color[name + "Type"])
        {
            case "3": // Source VS92 palette is baked separately; alpha still follows its own source type.
            case "Constant": return AnimationCurve.Constant(0f, 1f, initial);
            case "Animated8Key": return Curve(animation, name, "Num" + name + "Keys", axis, initial);
            default: throw new InvalidOperationException("道具特效尚未支持此颜色模式：" + name + "=" + color[name + "Type"]);
        }
    }

    private static AnimationCurve Curve(JToken animation, string name, string countName, string axis, float initial)
    {
        var points = new SortedDictionary<float, float> { [0f] = initial };
        foreach (JToken point in animation[name]["Keys"].Take((int)animation[countName]))
            points[Mathf.Clamp01(Number(point, "Time"))] = Number(point, axis);
        if (!points.ContainsKey(1f)) points.Add(1f, points.Last().Value);
        var curve = new AnimationCurve(points.Select(point => new Keyframe(point.Key, point.Value)).ToArray());
        for (int i = 0; i < curve.length; i++)
        {
            AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
            AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
        }
        return curve;
    }


        private static Color EmitterColor(JObject data, int index)
        {
            JToken info = data["EmitterInfo"];
            string key = "Color" + index;
            return new Color(Number(info, key + "R"), Number(info, key + "G"), Number(info, key + "B"), Number(info, key + "A"));
        }

        private static OriginalItemEffectClock.Emitter EmitterCurves(ParticleSystem ps, string path, JObject data)
        {
            var sections = new Dictionary<string, JObject>();
            foreach (string file in Directory.GetFiles(Path.GetDirectoryName(path), Path.GetFileNameWithoutExtension(path) + ".*.EA*.json"))
            {
                var section = JObject.Parse(File.ReadAllText(file));
                if (!(bool)section["Enable"]) continue;
                byte[] raw = File.ReadAllBytes(Path.ChangeExtension(file, ".bin"));
                int payload = (int)section["section"]["binaryOffset"];
                if (raw[payload + 1] != 0 || raw[payload + 2] != 0)
                    throw new InvalidDataException("原道具发射器仅接入已闭合的非循环线性曲线：" + file);
                sections.Add((string)section["section"]["magic"], section);
            }
            AnimationCurve SourceCurve(string magic, string axis, float fallback)
            {
                if (!sections.TryGetValue(magic, out JObject section)) return AnimationCurve.Constant(0f, 1f, fallback);
                var curve = new AnimationCurve(section["originalKeyFrames"].Select(p => new Keyframe(Number(p, "Time"), Number(p, axis))).ToArray());
                for (int i = 0; i < curve.length; i++)
                {
                    AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
                    AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
                }
                curve.preWrapMode = curve.postWrapMode = WrapMode.ClampForever;
                return curve;
            }
            AnimationCurve[] ColorCurves(int index)
            {
                Color initial = EmitterColor(data, index);
                return new[] { SourceCurve("EAC" + index, "X", initial.r), SourceCurve("EAC" + index, "Y", initial.g),
                    SourceCurve("EAC" + index, "Z", initial.b), SourceCurve("EAA" + index, "X", initial.a) };
            }
            AnimationCurve[] size = Array.Empty<AnimationCurve>();
            if (sections.ContainsKey("EASL"))
            {
                if (Vector(data["ParticleScale"], "ScaleRandom") != Vector3.zero)
                    throw new InvalidDataException("此出生尺寸曲线还需要原随机组合证据：" + path);
                size = new[] { SourceCurve("EASL", "X", 1f), SourceCurve("EASL", "Y", 1f), SourceCurve("EASL", "Z", 1f) };
            }
            return new OriginalItemEffectClock.Emitter { Particles = ps, Color0 = ColorCurves(0), Color1 = ColorCurves(1), BirthSize = size };
        }

        // Original 12188 birth scale is one-sided; velocity has its own still-adapted random mapping.
        private static ParticleSystem.MinMaxCurve SizeRange(float value, float percent)
            => new ParticleSystem.MinMaxCurve(Mathf.Max(0f, value * (1f - percent / 100f)), value);
        private static ParticleSystem.MinMaxCurve RandomRange(float value, float percent)
            => new ParticleSystem.MinMaxCurve(Mathf.Max(0f, value * (1f - percent / 200f)), value * (1f + percent / 200f));
        private static ParticleSystem.MinMaxCurve Rotation(JToken animation, string axis)
            => new ParticleSystem.MinMaxCurve(Number(animation, "RotateInit" + axis) - Number(animation, "RotateInitRand" + axis) * .5f,
                Number(animation, "RotateInit" + axis) + Number(animation, "RotateInitRand" + axis) * .5f);
        private static Vector3 Vec(JToken v) => new Vector3((float)v[0], (float)v[1], (float)v[2]);
        private static Vector2 Uv(JToken v) => new Vector2((float)v[0], (float)v[1]);
        private static float Number(JToken value, string key) => (float)value[key];
        private static Vector3 Vector(JToken value, string prefix) => new Vector3(Number(value, prefix + "X"), Number(value, prefix + "Y"), Number(value, prefix + "Z"));

        private static object ValidatePrefab(GameObject prefab, int expectedLayers)
        {
            var systems = prefab.GetComponentsInChildren<ParticleSystem>(true);
            if (systems.Length != expectedLayers) throw new InvalidDataException("原版层数不符：" + prefab.name);
            foreach (var ps in systems)
            {
                var renderer = ps.GetComponent<ParticleSystemRenderer>();
                if (renderer.sharedMaterial == null || renderer.sharedMaterial.shader.name != "Zelda/Effects/OriginalItem")
                    throw new InvalidDataException("原版道具材质缺失：" + ps.name);
            }
            return new { path = AssetDatabase.GetAssetPath(prefab), systems = systems.Length,
                visible = systems.Count(ps => ps.GetComponent<ParticleSystemRenderer>().enabled),
                meshes = systems.Count(ps => ps.GetComponent<ParticleSystemRenderer>().renderMode == ParticleSystemRenderMode.Mesh),
                clock = prefab.GetComponent<OriginalItemEffectClock>() != null };
        }
        private static void ImportTexture(string path)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Default;
            importer.isReadable = false;
            importer.sRGBTexture = false;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = false;
            importer.mipmapEnabled = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = 4096;
            importer.SaveAndReimport();
        }
        private static void Copy(string relative, string target) => CopyAbsolute(Path.Combine(Source, relative), target);
        private static void CopyAbsolute(string source, string target)
        {
            Folder(Path.GetDirectoryName(target).Replace('\\', '/'));
            File.Copy(source, target, true);
            AssetDatabase.ImportAsset(target, ImportAssetOptions.ForceSynchronousImport);
        }
        private static void Folder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            Folder(Path.GetDirectoryName(path).Replace('\\', '/'));
            AssetDatabase.CreateFolder(Path.GetDirectoryName(path), Path.GetFileName(path));
        }
    }
}
