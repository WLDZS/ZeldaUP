using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>从已确认的蓄力提示、旋斩原层和网格构建独立可播放素材。</summary>
public static class LinkChargeEffectSetup
{
    private const string Target = "Assets/GameAsset/Effects/Link";
    // 原CPU已核实30归一化源步/秒与默认尺寸比例1；并非原游戏运行帧采样。
    private const float StepsPerSecond = 30f, UnitsToMeters = 1f;
    private const int CurveSamples = 128;

    [MenuItem("Tools/Zelda/特效/重建蓄力与旋斩")]
    private static void BuildFromMenu() => Build();

    public static object Build()
    {
        string source = Path.GetFullPath(Path.Combine(Application.dataPath, "../../output/Link/Effects"));
        var catalog = JObject.Parse(File.ReadAllText(source + "/Catalog.json"));
        var plan = JObject.Parse(File.ReadAllText(source + "/UnityImportPlan.json"));
        var presets = plan["prefabs"].Where(p => (string)p["kind"] == "Original").ToArray();
        var summaries = new Dictionary<string, JObject>();
        foreach (string effect in new[] { "ChargeLvUp", "Ply_RotationCut" })
            summaries.Add(effect, JObject.Parse(File.ReadAllText(source + "/Metadata/Emitters/static/" + effect + "/EsetSummary.json")));
        var ids = summaries.Values.SelectMany(s => s["textureIds"]).Select(id => (ulong)id).ToHashSet();
        var textures = new Dictionary<ulong, Texture2D>();
        foreach (JToken entry in catalog["textures"].Where(t => ids.Contains((ulong)t["guid"])))
        {
            string path = Target + "/Textures/Original/" + (string)entry["name"] + ".png";
            LinkEffectAssetBuilder.Copy(source, (string)entry["original"], path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.sRGBTexture = false;
            importer.alphaIsTransparency = false;
            importer.mipmapEnabled = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            textures.Add((ulong)entry["guid"], AssetDatabase.LoadAssetAtPath<Texture2D>(path));
        }
        var clips = new Dictionary<string, AudioClip>();
        foreach (JToken entry in catalog["audio"].Where(a => (string)a["group"] == "Attack/Charge"))
        {
            string path = Target + "/Audio/Attack/Charge/" + (string)entry["name"] + ".wav";
            LinkEffectAssetBuilder.Copy(source, (string)entry["wav"], path);
            var importer = (AudioImporter)AssetImporter.GetAtPath(path);
            var settings = importer.defaultSampleSettings;
            settings.preloadAudioData = true;
            settings.loadType = AudioClipLoadType.DecompressOnLoad;
            settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            settings.compressionFormat = AudioCompressionFormat.PCM;
            importer.defaultSampleSettings = settings;
            importer.forceToMono = false;
            importer.SaveAndReimport();
            clips.Add((string)entry["name"], AssetDatabase.LoadAssetAtPath<AudioClip>(path));
        }
        var meshes = BuildMeshes(source);
        Shader shader = Shader.Find("Zelda/Effects/OriginalCharge");
        if (shader == null) throw new InvalidOperationException("缺少 Zelda/Effects/OriginalCharge 着色器。");
        Scene preview = EditorSceneManager.NewPreviewScene();
        var paths = new List<string>();
        var materials = new Dictionary<string, Material>();
        try
        {
            foreach (JToken preset in presets)
            {
                string name = (string)preset["name"], effect = (string)preset["sourceEffectNames"][0];
                string path = Target + "/Prefabs/Attack/" + name + ".prefab";
                bool existing = AssetDatabase.LoadAssetAtPath<GameObject>(path) != null;
                GameObject root = existing ? PrefabUtility.LoadPrefabContents(path) : new GameObject(name);
                if (!existing) SceneManager.MoveGameObjectToScene(root, preview);
                try
                {
                    root.name = name;
                    root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                    root.transform.localScale = Vector3.one;
                    for (int i = root.transform.childCount - 1; i >= 0; i--)
                        UnityEngine.Object.DestroyImmediate(root.transform.GetChild(i).gameObject);
                    var rootParticles = root.GetComponent<ParticleSystem>();
                    if (rootParticles == null) rootParticles = root.AddComponent<ParticleSystem>();
                    int index = 0;
                    string directory = source + "/Metadata/Emitters/static/" + effect;
                    foreach (JToken layer in summaries[effect]["emitters"])
                    {
                        string stem = Path.GetFileNameWithoutExtension((string)layer["path"]);
                        var data = JObject.Parse(File.ReadAllText(directory + "/" + stem + ".json"));
                        ParticleSystem particles = rootParticles;
                        if (index > 0)
                        {
                            var child = new GameObject(stem);
                            child.transform.SetParent(root.transform, false);
                            particles = child.AddComponent<ParticleSystem>();
                        }
                        bool visible = (int)data["EmitterInfo"]["IsParticleDraw"] != 0;
                        string materialKey = effect + "/" + stem;
                        if (visible && !materials.ContainsKey(materialKey))
                            materials.Add(materialKey, BuildMaterial(shader, effect, stem, data, directory, textures));
                        Material material = visible ? materials[materialKey] : null;
                        Configure(particles, data, material, meshes, index++);
                    }
                    // 保留源Kaitengiri_1的Scale=2；更高蓄力等级的范围分支由实际技能配置选择。
                    root.transform.localScale *= effect == "Ply_RotationCut" ? 2f : 1f;
                    var audio = root.GetComponent<AudioSource>();
                    if (audio == null) audio = root.AddComponent<AudioSource>();
                    audio.playOnAwake = false;
                    audio.loop = false;
                    audio.spatialBlend = 1f;
                    audio.dopplerLevel = 0f;
                    audio.minDistance = 1f;
                    audio.maxDistance = 22f;
                    audio.pitch = (float?)preset["audioPitch"] ?? 1f;
                    var player = root.GetComponent<ParticleEffectPlayer>();
                    if (player == null) player = root.AddComponent<ParticleEffectPlayer>();
                    var serialized = new SerializedObject(player);
                    var variants = serialized.FindProperty("clips");
                    variants.arraySize = preset["audioNames"].Count();
                    for (int i = 0; i < variants.arraySize; i++)
                        variants.GetArrayElementAtIndex(i).objectReferenceValue = clips[(string)preset["audioNames"][i]];
                    serialized.FindProperty("repeatInterval").floatValue = 0f;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                    LinkEffectAssetBuilder.EnsureFolder(Path.GetDirectoryName(path));
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    paths.Add(path);
                }
                finally
                {
                    if (existing) PrefabUtility.UnloadPrefabContents(root);
                    else UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }
        finally { EditorSceneManager.ClosePreviewScene(preview); }
        foreach (string file in new[] { "Catalog.json", "UnityImportPlan.json", "ExtractionAudit.json" })
            LinkEffectAssetBuilder.Copy(source, file, Target + "/Metadata/" + file);
        foreach (string file in Directory.GetFiles(source + "/Metadata/Charge", "*", SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(source, file).Replace('\\', '/');
            LinkEffectAssetBuilder.Copy(source, relative, Target + "/" + relative);
        }
        LinkEffectAssetBuilder.Copy(source, "Metadata/ChargeMapping.json", Target + "/Metadata/ChargeMapping.json");
        LinkEffectAssetBuilder.Copy(source, "README.txt", Target + "/README.txt");
        return new { prefabs = paths, meshes = meshes.Count, textures = textures.Count, audio = clips.Count };
    }

    private static Dictionary<ulong, Mesh> BuildMeshes(string source)
    {
        var result = new Dictionary<ulong, Mesh>();
        var data = JObject.Parse(File.ReadAllText(source + "/Metadata/Charge/ChargeMeshes.json"));
        foreach (JToken entry in data["meshes"])
        {
            ulong id = (ulong)entry["primitiveId"];
            string path = Target + "/Meshes/Charge/" + (string)entry["name"] + ".asset";
            LinkEffectAssetBuilder.EnsureFolder(Path.GetDirectoryName(path));
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null) { mesh = new Mesh { name = (string)entry["name"] }; AssetDatabase.CreateAsset(mesh, path); }
            Vector3 Basis(JToken v)
                // 原VS先换轴(qx,qz,-qy)，再进入本项目已验证的源→Unity MirrorX。
                => id == 1573425454 ? new Vector3(-(float)v[0], (float)v[2], -(float)v[1])
                    : new Vector3((float)v[0], (float)v[1], (float)v[2]);
            mesh.Clear();
            mesh.vertices = entry["positions"].Select(Basis).ToArray();
            mesh.normals = entry["normals"].Select(Basis).ToArray();
            mesh.uv = entry["uv0"].Select(v => new Vector2((float)v[0], (float)v[1])).ToArray();
            mesh.uv2 = entry["uv1"].Any()
                ? entry["uv1"].Select(v => new Vector2((float)v[0], (float)v[1])).ToArray() : mesh.uv;
            var colors = entry["colors"].Any()
                ? entry["colors"].Select(v => new Color((float)v[0], (float)v[1], (float)v[2], (float)v[3])).ToArray()
                : Enumerable.Repeat(Color.white, mesh.vertexCount).ToArray();
            // Mesh particles consume packed RGBA8 in the current renderer.
            // Kira/Ring have no source color attribute and need the same
            // format for their default white as RotationCut's authored colors.
            mesh.colors32 = colors.Select(c => (Color32)c).ToArray();
            int[] triangles = entry["triangles"].Select(v => (int)v).ToArray();
            if (id == 1573425454)
                for (int i = 0; i < triangles.Length; i += 3)
                    (triangles[i + 1], triangles[i + 2]) = (triangles[i + 2], triangles[i + 1]);
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            AssetDatabase.SaveAssetIfDirty(mesh);
            result.Add(id, mesh);
        }
        return result;
    }

    internal static void Configure(ParticleSystem ps, JObject data, Material material, Dictionary<ulong, Mesh> meshes, int order)
    {
        JToken info = data["EmitterInfo"], emission = data["Emission"], particle = data["ParticleData"];
        JToken animation = data["EmitterStatic"], scale = data["ParticleScale"];
        // 此网格已烘入(-qx,qz,-qy)，源Y/Z尺寸和寿命缩放也须进入同一坐标系。
        bool rotationCut = (ulong)particle["PrimitiveID"] == 1573425454;
        string sizeY = rotationCut ? "Z" : "Y", sizeZ = rotationCut ? "Y" : "Z";
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        Vector3 emitterPosition = Vector(info, "Trans");
        Vector3 emitterRotation = Vector(info, "Rotate");
        if (rotationCut)
        {
            emitterPosition.x = -emitterPosition.x;
            emitterRotation.y = -emitterRotation.y;
            emitterRotation.z = -emitterRotation.z;
        }
        ps.transform.localPosition = emitterPosition * UnitsToMeters;
        ps.transform.localRotation = Quaternion.Euler(emitterRotation * Mathf.Rad2Deg);
        ps.transform.localScale = Vector(info, "Scale");
        var main = ps.main;
        main.loop = false;
        main.playOnAwake = true;
        main.duration = (Number(emission, "Start") + Number(particle, "Life")) / StepsPerSecond;
        main.startDelay = Number(emission, "Start") / StepsPerSecond;
        main.startLifetime = Number(particle, "Life") / StepsPerSecond;
        main.startSpeed = 0f;
        main.startColor = Color.white;
        main.gravityModifier = 0f;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.startSize3D = true;
        main.startSizeX = Number(scale, "ScaleX") * UnitsToMeters;
        main.startSizeY = Number(scale, "Scale" + sizeY) * UnitsToMeters;
        main.startSizeZ = Number(scale, "Scale" + sizeZ) * UnitsToMeters;
        // RotationCut's source VS736/737 has no particle-init rotation input.
        // Its matrix already carries EmitterInfo/EAER rotation; applying the
        // serialized (unused here) RotateInitY adds an erroneous 60 degrees.
        main.startRotation3D = !rotationCut;
        main.startRotationX = rotationCut ? 0f : Number(animation, "RotateInitX");
        main.startRotationY = rotationCut ? 0f : Number(animation, "RotateInitY");
        main.startRotationZ = rotationCut ? 0f : Number(animation, "RotateInitZ");
        main.maxParticles = 2;
        main.stopAction = ParticleSystemStopAction.None;
        var emit = ps.emission;
        emit.enabled = true;
        emit.rateOverTime = 0f;
        emit.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)Number(emission, "Rate")) });
        var shape = ps.shape;
        shape.enabled = false;
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.separateAxes = true;
        size.x = new ParticleSystem.MinMaxCurve(1f, Curve(animation, "ScaleAnim", "NumScaleKeys", "X", 1f));
        size.y = new ParticleSystem.MinMaxCurve(1f, Curve(animation, "ScaleAnim", "NumScaleKeys", sizeY, 1f));
        size.z = new ParticleSystem.MinMaxCurve(1f, Curve(animation, "ScaleAnim", "NumScaleKeys", sizeZ, 1f));
        var fade = ps.colorOverLifetime;
        fade.enabled = false;
        var sheet = ps.textureSheetAnimation;
        sheet.enabled = false;
        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.enabled = (int)info["IsParticleDraw"] != 0;
        renderer.sharedMaterial = material;
        bool mesh = meshes.TryGetValue((ulong)particle["PrimitiveID"], out Mesh primitive);
        renderer.renderMode = mesh ? ParticleSystemRenderMode.Mesh : ParticleSystemRenderMode.Billboard;
        if (mesh) renderer.mesh = primitive;
        renderer.alignment = (int)particle["BillboardType"] == 4 ? ParticleSystemRenderSpace.Local : ParticleSystemRenderSpace.View;
        renderer.sortingOrder = order;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.SetActiveVertexStreams(new List<ParticleSystemVertexStream>
        { ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV,
          ParticleSystemVertexStream.UV2, ParticleSystemVertexStream.AgePercent, ParticleSystemVertexStream.StableRandomX,
          ParticleSystemVertexStream.Center });
        if ((int)particle["BillboardType"] == 4 && ps.GetComponent<ParticleEmitterSpace>() == null)
            ps.gameObject.AddComponent<ParticleEmitterSpace>();
    }

    internal static Material BuildMaterial(Shader shader, string effect, string stem, JObject data, string directory, Dictionary<ulong, Texture2D> textures)
    {
        string path = Target + "/Materials/Charge/" + effect + "/" + stem + ".mat";
        LinkEffectAssetBuilder.EnsureFolder(Path.GetDirectoryName(path));
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null) { material = new Material(shader); AssetDatabase.CreateAsset(material, path); }
        material.shader = shader;
        string[] slots = { "_BaseMap", "_DetailMap", "_GlowMap" };
        for (int i = 0; i < slots.Length; i++)
        {
            JToken sampler = data["Sampler" + i], animation = data["TextureAnim" + i], scroll = data["EmitterStatic"]["TexScrollAnim" + i];
            material.SetTexture(slots[i], textures.TryGetValue((ulong)sampler["TextureID"], out Texture2D texture) ? texture : Texture2D.whiteTexture);
            string prefix = "_Uv" + i;
            bool scale = (bool)animation["IsScale"], move = (bool)animation["IsScroll"];
            material.SetVector(prefix + "Transform", new Vector4(scale ? Number(scroll, "ScaleX") : 1f,
                scale ? Number(scroll, "ScaleY") : 1f, move ? Number(scroll, "ScrollX") : 0f, move ? Number(scroll, "ScrollY") : 0f));
            int repeat = (int)animation["Repeat"];
            material.SetVector(prefix + "Grid", new Vector4(Number(scroll, "UVDivX"), Number(scroll, "UVDivY"),
                (repeat & 1) != 0 ? 2f : 1f, (repeat & 2) != 0 ? 2f : 1f));
            float Wrap(string key) => (string)sampler[key] switch { "ClampEdge" => 0f, "Repeat" => 1f, "Mirror" => 2f,
                _ => throw new InvalidDataException("不支持的蓄力纹理寻址：" + sampler[key]) };
            material.SetVector(prefix + "Wrap", new Vector4(Wrap("WrapU"), Wrap("WrapV"), 0f, 0f));
        }
        material.SetFloat("_Uv2Channel", (int)data["TextureAnim2"]["UvChannel"]);
        int sourceShader = (int)data["ShaderReferences"]["ShaderIndex"];
        material.SetFloat("_Mode", sourceShader);
        // Raw source meshes use top-origin UVs; Unity's generated billboard
        // already reverses V and must not receive a second flip.
        material.SetFloat("_SourceTextureVFlip", sourceShader == 1203 ? 0f : 1f);
        material.SetFloat("_OcclusionRadius", sourceShader == 1202 || sourceShader == 1203
            ? Number(data["EmitterStatic"], "SoftEdgeParam2") : 0f);
        material.SetFloat("_CameraDistanceNear", (int)data["ParticleScale"]["EnableScalingByCameraDistNear"] != 0
            ? Number(data["EmitterStatic"], "ScaleLimitDistNear") * UnitsToMeters : 0f);
        material.SetFloat("_AnimateEmitter", (int)data["ParticleData"]["BillboardType"] == 4 ? 1f : 0f);
        material.SetFloat("_ColorScale", Number(data["EmitterStatic"], "ColorScale"));
        material.SetFloat("_SourceLife", Number(data["ParticleData"], "Life"));
        JToken fluctuation = data["ParticleFluctuation"], emitterStatic = data["EmitterStatic"];
        material.SetFloat("_AlphaWave", (int)fluctuation["IsApplyAlpha"] != 0 ? (int)fluctuation["IsWaveType"] >> 4 : -1f);
        material.SetVector("_AlphaFluctuation", new Vector4(Number(emitterStatic, "AmplitudeX"),
            Number(emitterStatic, "CycleX"), Number(emitterStatic, "PhaseInitX"), Number(emitterStatic, "PhaseRndX")));
        material.SetFloat("_SoftParticleDistance", (int)data["ParticleColor"]["IsSoftParticle"] != 0
            ? Number(data["EmitterStatic"], "SoftPartcileDist") * UnitsToMeters : 0f);
        JToken state = data["RenderState"];
        material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend", (float)((int)state["BlendType"] == 0 ? BlendMode.OneMinusSrcAlpha : BlendMode.One));
        material.SetFloat("_ZTest", (float)((bool)state["IsDepthTest"] ? CompareFunction.LessEqual : CompareFunction.Always));
        material.SetFloat("_ZWrite", (bool)state["IsDepthMask"] ? 1f : 0f);
        material.SetFloat("_Cull", (float)((int)state["DisplaySide"] == 1 ? CullMode.Back : CullMode.Off));
        material.SetFloat("_AlphaThreshold", Number(data["EmitterStatic"], "AlphaThreshold"));
        material.SetTexture("_CurveMap", BuildCurves(path.Replace(".mat", "_Curves.asset"), stem, data, directory));
        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssetIfDirty(material);
        return material;
    }

    private static Texture2D BuildCurves(string path, string stem, JObject data, string directory)
    {
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (texture == null) { texture = new Texture2D(CurveSamples, 3, TextureFormat.RGBAHalf, false, true); AssetDatabase.CreateAsset(texture, path); }
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;
        JToken animation = data["EmitterStatic"], color = data["ParticleColor"], info = data["EmitterInfo"];
        var pixels = new Color[CurveSamples * 3];
        var attributes = Directory.GetFiles(directory, stem + ".*.json").Select(p => JObject.Parse(File.ReadAllText(p))).ToArray();
        JObject Attribute(string magic) => attributes.FirstOrDefault(a => (string)a["section"]["magic"] == magic && (bool)a["Enable"]);
        AnimationCurve AttributeCurve(JObject attr, string axis, float fallback)
        {
            if (attr == null) return AnimationCurve.Constant(0f, 1f, fallback);
            var keys = attr["originalKeyFrames"].Select(k => new Keyframe(Number(k, "Time"), Number(k, axis))).ToArray();
            return Linear(keys);
        }
        float life = Number(data["ParticleData"], "Life"), start = Number(data["Emission"], "Start");
        for (int row = 0; row < 2; row++)
        {
            string name = "Color" + row, alpha = "Alpha" + row;
            AnimationCurve Component(string property, string axis, float initial)
                => (string)color[property + "Type"] == "Constant" ? AnimationCurve.Constant(0f, 1f, initial)
                    : Curve(animation, property, "Num" + property + "Keys", axis, initial);
            var r = Component(name, "X", Number(color, name + "R"));
            var g = Component(name, "Y", Number(color, name + "G"));
            var b = Component(name, "Z", Number(color, name + "B"));
            var a = Component(alpha, "X", Number(color, alpha));
            JObject emitterColor = row == 0 ? Attribute("EAC0") : Attribute("EAC1");
            var emitterR = AttributeCurve(emitterColor, "X", 1f);
            var emitterG = AttributeCurve(emitterColor, "Y", 1f);
            var emitterB = AttributeCurve(emitterColor, "Z", 1f);
            for (int i = 0; i < CurveSamples; i++)
            {
                float age = i / (CurveSamples - 1f), time = start + age * life;
                pixels[row * CurveSamples + i] = new Color(r.Evaluate(age) * Number(info, name + "R") * emitterR.Evaluate(time),
                    g.Evaluate(age) * Number(info, name + "G") * emitterG.Evaluate(time),
                    b.Evaluate(age) * Number(info, name + "B") * emitterB.Evaluate(time),
                    a.Evaluate(age) * Number(info, name + "A"));
            }
        }
        JObject rotation = Attribute("EAER");
        bool rotationCut = (ulong)data["ParticleData"]["PrimitiveID"] == 1573425454;
        float direction = rotationCut ? -1f : 1f;
        var rotationX = AttributeCurve(rotation, "X", 0f);
        var rotationY = AttributeCurve(rotation, "Y", 0f);
        var rotationZ = AttributeCurve(rotation, "Z", 0f);
        JToken pattern = animation["TexPatternAnim0"];
        int count = Mathf.Max(1, (int)pattern["Num"]);
        bool fitLifespan = (int)data["TextureAnim0"]["PatternAnimType"] == 1;
        for (int i = 0; i < CurveSamples; i++)
        {
            float age = i / (CurveSamples - 1f), time = start + age * life;
            // 原0x16250逐分量线性插值，不取最短角；0xf40c按度转弧度。
            // MirrorX需同时转换几何与旋转：C*R(x,y,z)*C = R(x,-y,-z)。
            pixels[CurveSamples * 2 + i] = new Color(rotationX.Evaluate(time) * Mathf.Deg2Rad,
                rotationY.Evaluate(time) * direction * Mathf.Deg2Rad, rotationZ.Evaluate(time) * direction * Mathf.Deg2Rad,
                fitLifespan ? (int)pattern["Table"][Mathf.Min(count - 1, Mathf.FloorToInt(age * count))] : 0);
        }
        texture.SetPixels(pixels);
        texture.Apply(false, false);
        EditorUtility.SetDirty(texture);
        AssetDatabase.SaveAssetIfDirty(texture);
        return texture;
    }

    private static AnimationCurve Curve(JToken data, string name, string count, string axis, float initial)
    {
        var keys = data[name]["Keys"].Take((int)data[count])
            .Select(key => new Keyframe(Number(key, "Time"), Number(key, axis))).ToArray();
        var curve = keys.Length == 0 ? AnimationCurve.Constant(0f, 1f, initial) : Linear(keys);
        curve.preWrapMode = curve.postWrapMode = WrapMode.ClampForever;
        return curve;
    }

    private static AnimationCurve Linear(Keyframe[] keys)
    {
        var curve = new AnimationCurve(keys);
        for (int i = 0; i < curve.length; i++)
        { AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.Linear); AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.Linear); }
        return curve;
    }

    private static float Number(JToken data, string key) => (float)data[key];
    private static Vector3 Vector(JToken data, string prefix)
        => new Vector3(Number(data, prefix + "X"), Number(data, prefix + "Y"), Number(data, prefix + "Z"));
}
