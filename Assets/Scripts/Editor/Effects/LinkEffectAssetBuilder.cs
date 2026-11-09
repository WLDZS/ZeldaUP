using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>把离线提取的 Link 特效计划导入为可独立播放的粒子与音频预制体。</summary>
public static class LinkEffectAssetBuilder
{
    private const string Target = "Assets/GameAsset/Effects/Link";

#pragma warning disable CS0649
    [Serializable] private sealed class Plan
    {
        public TexturePlan[] textures;
        public AudioPlan[] audio;
        public EffectPlan[] prefabs;
    }
    [Serializable] private sealed class TexturePlan
    {
        public string name, original, mask;
        public int columns, rows, frames;
        public bool randomFrame;
    }
    [Serializable] private sealed class AudioPlan { public string name, wav, group; }
    [Serializable] private sealed class EffectPlan
    {
        public string name, group, kind, texture;
        public bool loop;
        public float duration, lifetimeMin, lifetimeMax, sizeMin, sizeMax, speedMin, speedMax;
        public float gravity, radius, rate, audioInterval;
        public int count;
        public float[] color;
        public string[] audioNames;
    }
#pragma warning restore CS0649

    [MenuItem("Tools/Zelda/特效/导入 Link 特效与音效")]
    private static void BuildFromMenu() => Build();

    public static object Build()
    {
        string source = Path.GetFullPath(Path.Combine(Application.dataPath, "../../output/Link/Effects"));
        var plan = JsonUtility.FromJson<Plan>(File.ReadAllText(Path.Combine(source, "UnityImportPlan.json")));
        Shader shader = Shader.Find("Zelda/Effects/OriginalMask");
        if (shader == null) throw new InvalidOperationException("缺少 Zelda/Effects/OriginalMask 特效着色器。");
        var textures = new Dictionary<string, (TexturePlan Plan, Texture2D Mask)>();
        foreach (TexturePlan entry in plan.textures)
        {
            ImportTexture(source, entry.original, Target + "/Textures/Original/" + entry.name + Path.GetExtension(entry.original), false);
            string path = Target + "/Textures/Masks/" + entry.name + Path.GetExtension(entry.mask);
            ImportTexture(source, entry.mask, path, true);
            textures.Add(entry.name, (entry, AssetDatabase.LoadAssetAtPath<Texture2D>(path)));
        }
        var clips = ImportAudio(source, plan.audio, Target + "/Audio", true);

        Mesh slash = BuildSlashMesh();
        var paths = new List<string>();
        Scene preview = EditorSceneManager.NewPreviewScene();
        try
        {
            foreach (EffectPlan entry in plan.prefabs)
            {
                if (entry.kind == "Original")
                {
                    paths.Add(Target + "/Prefabs/" + entry.group + "/" + entry.name + ".prefab");
                    continue;
                }
                var texture = textures[entry.texture];
                Material material = BuildMaterial(shader, texture.Mask, entry.texture,
                    entry.kind == "Slash" || entry.kind == "Impact" || entry.kind == "Glow");
                var instance = new GameObject(entry.name);
                SceneManager.MoveGameObjectToScene(instance, preview);
                try
                {
                    var particles = instance.AddComponent<ParticleSystem>();
                    ConfigureParticles(particles, entry, texture.Plan, material, slash);
                    var audio = instance.AddComponent<AudioSource>();
                    audio.playOnAwake = false;
                    audio.loop = false;
                    audio.spatialBlend = 1f;
                    audio.minDistance = 1f;
                    audio.maxDistance = 22f;
                    audio.dopplerLevel = 0f;
                    var player = instance.AddComponent<ParticleEffectPlayer>();
                    var serialized = new SerializedObject(player);
                    SerializedProperty clipArray = serialized.FindProperty("clips");
                    clipArray.arraySize = entry.audioNames.Length;
                    for (int i = 0; i < entry.audioNames.Length; i++)
                        clipArray.GetArrayElementAtIndex(i).objectReferenceValue = clips[entry.audioNames[i]];
                    serialized.FindProperty("repeatInterval").floatValue = entry.audioInterval;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                    string path = Target + "/Prefabs/" + entry.group + "/" + entry.name + ".prefab";
                    EnsureFolder(Path.GetDirectoryName(path));
                    PrefabUtility.SaveAsPrefabAsset(instance, path);
                    paths.Add(path);
                }
                finally { UnityEngine.Object.DestroyImmediate(instance); }
            }
        }
        finally { EditorSceneManager.ClosePreviewScene(preview); }
        LinkImpactEffectSetup.Build();
        LinkChargeEffectSetup.Build();
        LinkBladeEffectSetup.Build();
        Copy(source, "Catalog.json", Target + "/Metadata/Catalog.json");
        Copy(source, "UnityImportPlan.json", Target + "/Metadata/UnityImportPlan.json");
        Copy(source, "ExtractionAudit.json", Target + "/Metadata/ExtractionAudit.json");
        foreach (string name in new[] { "AttackMapping", "MovementMapping", "MovementSoundMapping", "ELinkSelectedUsers", "SLinkSelectedUsers", "ChargeMapping" })
            Copy(source, "Metadata/" + name + ".json", Target + "/Metadata/" + name + ".json");
        Copy(source, "README.txt", Target + "/README.txt");
        Debug.Log($"Link 特效导入完成：{paths.Count} 个可播放预制体、{clips.Count} 条音频。");
        return new { textures = textures.Count, audio = clips.Count, prefabs = paths, output = Target };
    }

    [MenuItem("Tools/Zelda/音频/导入 Link 人声")]
    private static void ImportVoiceFromMenu() => ImportVoice();

    public static object ImportVoice()
    {
        string source = Path.GetFullPath(Path.Combine(Application.dataPath, "../../output/Link/Voice"));
        const string target = "Assets/GameAsset/Characters/Link/Audio/Voice";
        var plan = JsonUtility.FromJson<Plan>(File.ReadAllText(Path.Combine(source, "UnityImportPlan.json")));
        var clips = ImportAudio(source, plan.audio, target, false);
        foreach (string name in new[] { "Catalog.json", "UnityImportPlan.json", "ExtractionAudit.json" })
            Copy(source, name, target + "/Metadata/" + name);
        foreach (string name in new[] { "VoiceMapping.json", "VoiceFindings.txt", "VoiceSourceAudit.json" })
            Copy(source, "Metadata/" + name, target + "/Metadata/" + name);
        Copy(source, "README.txt", target + "/README.txt");
        Debug.Log($"Link 人声导入完成：{clips.Count} 条音频。");
        return new { audio = clips.Count, output = target };
    }

    private static Dictionary<string, AudioClip> ImportAudio(string source, AudioPlan[] entries, string target, bool mono)
    {
        var clips = new Dictionary<string, AudioClip>();
        foreach (AudioPlan entry in entries)
        {
            string path = target + "/" + entry.group + "/" + entry.name + ".wav";
            Copy(source, entry.wav, path);
            var importer = (AudioImporter)AssetImporter.GetAtPath(path);
            importer.forceToMono = mono;
            importer.loadInBackground = false;
            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            settings.preloadAudioData = true;
            settings.loadType = AudioClipLoadType.DecompressOnLoad;
            settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            settings.compressionFormat = AudioCompressionFormat.PCM;
            importer.defaultSampleSettings = settings;
            importer.SaveAndReimport();
            clips.Add(entry.name, AssetDatabase.LoadAssetAtPath<AudioClip>(path));
        }
        return clips;
    }

    private static void ConfigureParticles(ParticleSystem particles, EffectPlan entry, TexturePlan texture,
        Material material, Mesh slash)
    {
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = particles.main;
        main.loop = entry.loop;
        main.duration = entry.duration;
        main.playOnAwake = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(entry.lifetimeMin, entry.lifetimeMax);
        main.startSize = new ParticleSystem.MinMaxCurve(entry.sizeMin, entry.sizeMax);
        main.startSpeed = new ParticleSystem.MinMaxCurve(entry.speedMin, entry.speedMax);
        main.startColor = new Color(entry.color[0], entry.color[1], entry.color[2], entry.color[3]);
        main.gravityModifier = entry.gravity;
        main.maxParticles = Mathf.Max(128, entry.count * 8);
        main.stopAction = ParticleSystemStopAction.None;
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);

        var emission = particles.emission;
        emission.enabled = true;
        emission.rateOverTime = entry.loop ? entry.rate : 0f;
        emission.SetBursts(!entry.loop || entry.rate <= 0f
            ? new[] { new ParticleSystem.Burst(0f, (short)Mathf.Max(1, entry.count)) }
            : Array.Empty<ParticleSystem.Burst>());
        var shape = particles.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 55f;
        shape.radius = entry.radius;
        shape.rotation = new Vector3(-90f, 0f, 0f);
        var renderer = particles.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        if (entry.kind == "Audio") renderer.enabled = false;

        if (entry.kind == "Slash")
        {
            shape.enabled = false;
            main.startSpeed = 0f;
            main.gravityModifier = 0f;
            main.startRotation = 0f;
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = slash;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
        }
        else if (entry.kind == "Impact" || entry.kind == "Debris")
        {
            shape.shapeType = ParticleSystemShapeType.Sphere;
            if (entry.kind == "Impact")
            {
                renderer.renderMode = ParticleSystemRenderMode.Stretch;
                renderer.lengthScale = 2.5f;
                renderer.velocityScale = 0.12f;
            }
        }
        else if (entry.kind == "Footprint")
        {
            shape.enabled = false;
            main.startSpeed = 0f;
            main.gravityModifier = 0f;
            main.startRotation = 0f;
            renderer.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
        }
        else if (entry.kind == "Glow")
        {
            shape.enabled = false;
            main.startSpeed = 0f;
            main.gravityModifier = 0f;
            main.startLifetime = entry.duration;
            main.startSize3D = true;
            Texture image = material.GetTexture("_BaseMap");
            main.startSizeX = entry.sizeMin * image.width / image.height;
            main.startSizeY = entry.sizeMin;
            main.startSizeZ = 1f;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
        }

        var fade = particles.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.1f),
                new GradientAlphaKey(0.8f, 0.65f), new GradientAlphaKey(0f, 1f) });
        fade.color = gradient;
        var size = particles.sizeOverLifetime;
        size.enabled = true;
        size.size = entry.kind == "Footprint" || entry.kind == "Glow"
            ? new ParticleSystem.MinMaxCurve(1f)
            : new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.5f),
                new Keyframe(0.25f, 1f), new Keyframe(1f, entry.kind == "Slash" ? 1.15f : 1.7f)));
        if (texture.frames > 1)
        {
            var sheet = particles.textureSheetAnimation;
            sheet.enabled = true;
            sheet.numTilesX = texture.columns;
            sheet.numTilesY = texture.rows;
            sheet.animation = ParticleSystemAnimationType.WholeSheet;
            float lastFrame = (texture.frames - 1f) / (texture.columns * texture.rows - 1f);
            sheet.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, lastFrame));
            if (texture.randomFrame)
            {
                sheet.frameOverTime = 0f;
                sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, lastFrame);
            }
            sheet.cycleCount = 1;
        }
    }

    private static Material BuildMaterial(Shader shader, Texture2D mask, string name, bool additive)
    {
        string path = Target + "/Materials/" + name + (additive ? "_Additive.mat" : "_Alpha.mat");
        EnsureFolder(Path.GetDirectoryName(path));
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }
        material.shader = shader;
        material.SetTexture("_BaseMap", mask);
        material.SetColor("_Tint", Color.white);
        material.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssetIfDirty(material);
        return material;
    }

    private static Mesh BuildSlashMesh()
    {
        string path = Target + "/Meshes/SlashArc.asset";
        EnsureFolder(Path.GetDirectoryName(path));
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh == null)
        {
            mesh = new Mesh { name = "SlashArc" };
            AssetDatabase.CreateAsset(mesh, path);
        }
        const int segments = 40;
        var vertices = new Vector3[(segments + 1) * 2];
        var uv = new Vector2[vertices.Length];
        var triangles = new int[segments * 6];
        for (int i = 0; i <= segments; i++)
        {
            float t = i / (float)segments;
            float angle = Mathf.Lerp(-70f, 70f, t) * Mathf.Deg2Rad;
            var direction = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
            vertices[i * 2] = direction * 0.69f;
            vertices[i * 2 + 1] = direction * 0.91f;
            uv[i * 2] = new Vector2(t, 0f);
            uv[i * 2 + 1] = new Vector2(t, 1f);
            if (i == segments) continue;
            int j = i * 6, v = i * 2;
            triangles[j] = v; triangles[j + 1] = v + 1; triangles[j + 2] = v + 2;
            triangles[j + 3] = v + 1; triangles[j + 4] = v + 3; triangles[j + 5] = v + 2;
        }
        mesh.Clear();
        mesh.vertices = vertices;
        mesh.uv = uv;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
        AssetDatabase.SaveAssetIfDirty(mesh);
        return mesh;
    }

    private static void ImportTexture(string source, string relative, string path, bool mask)
    {
        Copy(source, relative, path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Default;
        importer.sRGBTexture = !mask;
        importer.alphaSource = TextureImporterAlphaSource.FromInput;
        importer.alphaIsTransparency = true;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.filterMode = FilterMode.Bilinear;
        importer.mipmapEnabled = false;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();
    }

    internal static void Copy(string source, string relative, string path)
    {
        EnsureFolder(Path.GetDirectoryName(path));
        File.Copy(Path.Combine(source, relative), path, true);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
    }

    internal static void EnsureFolder(string path)
    {
        path = path.Replace('\\', '/');
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
