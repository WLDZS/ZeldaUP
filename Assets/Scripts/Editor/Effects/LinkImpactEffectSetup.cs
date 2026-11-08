using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>显式将已提取的普通剑命中十二层记录转换为 Unity 粒子；不依赖当前编辑场景。</summary>
public static class LinkImpactEffectSetup
{
    private const string Target = "Assets/GameAsset/Effects/Link";
    private const string PrefabPath = Target + "/Prefabs/Attack/HitSpark.prefab";
    private const string MaterialDirectory = Target + "/Materials/Impact";
    // VFXB 时间和尺寸单位尚无运行时证明。统一采用 60 步/秒、每单位 0.25 米作为可校准的适配。
    // 这对源 GravityScale=0.0109 得到 9.81 m/s²，但不据此声称已确认原始时钟。
    private const float SourceStepsPerSecond = 60f, UnitsToMeters = .25f;
    private const int CurveSamples = 128;

    [MenuItem("Tools/Zelda/特效/重建普通剑命中")]
    private static void BuildFromMenu() => Build();

    public static object Build()
    {
        string source = Path.GetFullPath(Path.Combine(Application.dataPath, "../../output/Link/Effects"));
        string directory = Path.Combine(source, "Metadata/Emitters/static/RctHit_Sword_Quick");
        JObject summary = JObject.Parse(File.ReadAllText(Path.Combine(directory, "EsetSummary.json")));
        var layers = summary["emitters"].Select(entry =>
        {
            string file = Path.GetFileName((string)entry["path"]);
            return (Name: Path.GetFileNameWithoutExtension(file), Data: JObject.Parse(File.ReadAllText(Path.Combine(directory, file))));
        }).ToArray();
        var catalog = JObject.Parse(File.ReadAllText(Path.Combine(source, "Catalog.json")));
        var textures = new Dictionary<ulong, Texture2D>();
        foreach (JToken entry in catalog["textures"])
        {
            ulong id = (ulong)entry["guid"];
            if (!summary["textureIds"].Any(value => (ulong)value == id)) continue;
            string path = Target + "/Textures/Original/" + (string)entry["name"] + Path.GetExtension((string)entry["original"]);
            // 本命中集的原 TXTG 为 BC4/BC5 UNORM；RGB参与原片元公式，不能使用白RGB遮罩或sRGB采样。
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null && (importer.sRGBTexture || importer.alphaIsTransparency))
            {
                importer.sRGBTexture = false;
                importer.alphaIsTransparency = false;
                importer.SaveAndReimport();
            }
            textures.Add(id, AssetDatabase.LoadAssetAtPath<Texture2D>(path)
                ?? throw new InvalidOperationException("请先导入原始命中纹理：" + path));
        }
        Shader shader = Shader.Find("Zelda/Effects/OriginalImpact");
        if (shader == null) throw new InvalidOperationException("缺少 Zelda/Effects/OriginalImpact 着色器。");
        if (!AssetDatabase.IsValidFolder(MaterialDirectory)) AssetDatabase.CreateFolder(Target + "/Materials", "Impact");

        // LoadPrefabContents 自带隔离 PreviewScene，并保留现有根对象和预制体 GUID。
        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            for (int i = root.transform.childCount - 1; i >= 0; i--)
                UnityEngine.Object.DestroyImmediate(root.transform.GetChild(i).gameObject);
            // 根粒子改为源 Back 层，保留独立素材播放器与音频配置；CuePlayer 可关闭其内嵌音频。
            var rootParticles = root.GetComponent<ParticleSystem>();
            if (rootParticles == null) rootParticles = root.AddComponent<ParticleSystem>();
            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            root.transform.localScale = Vector3.one;
            for (int i = 0; i < layers.Length; i++)
            {
                var particles = rootParticles;
                if (i > 0)
                {
                    var layer = new GameObject(layers[i].Name);
                    layer.transform.SetParent(root.transform, false);
                    particles = layer.AddComponent<ParticleSystem>();
                }
                Configure(particles, layers[i].Data,
                    Material(shader, layers[i].Name, layers[i].Data, textures), i);
            }
            if (PrefabUtility.SaveAsPrefabAsset(root, PrefabPath) == null)
                throw new InvalidOperationException("保存普通剑命中特效失败。");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        return new
        {
            prefab = PrefabPath, emitters = layers.Length, textures = textures.Count,
            sourceStepsPerSecond = SourceStepsPerSecond, unitsToMeters = UnitsToMeters,
            limitations = "VFXB clock, billboard/shape enums, random ranges and UV loop-random scheduling remain Unity adaptations; fragment formulas use decoded source shader variants, and Light keeps original IsParticleDraw=0."
        };
    }

    private static void Configure(ParticleSystem particles, JObject data, UnityEngine.Material material, int order)
    {
        JToken info = data["EmitterInfo"], emission = data["Emission"], particle = data["ParticleData"];
        JToken scale = data["ParticleScale"], shapeData = data["ShapeInfo"], velocity = data["ParticleVelocity"];
        JToken animation = data["EmitterStatic"];
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        particles.transform.localPosition = Vector(info, "Trans") * UnitsToMeters;
        particles.transform.localRotation = Quaternion.Euler(Vector(info, "Rotate") * Mathf.Rad2Deg);
        particles.transform.localScale = Vector(info, "Scale");
        var main = particles.main;
        float life = Number(particle, "Life") / SourceStepsPerSecond;
        float lifeRandom = Mathf.Clamp01(Number(particle, "LifeRandom") / 100f);
        main.loop = false;
        main.playOnAwake = true;
        main.duration = Mathf.Max(1f / SourceStepsPerSecond, life);
        main.startDelay = Number(emission, "Start") / SourceStepsPerSecond;
        main.startLifetime = new ParticleSystem.MinMaxCurve(Mathf.Max(.001f, life * (1f - lifeRandom)), life);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.startColor = Color.white;
        main.gravityModifier = 0f;
        main.startSize3D = true;
        main.startSizeX = RandomRange(Number(scale, "ScaleX") * UnitsToMeters, Number(scale, "ScaleRandomX"));
        main.startSizeY = RandomRange(Number(scale, "ScaleY") * UnitsToMeters, Number(scale, "ScaleRandomY"));
        main.startSizeZ = RandomRange(Number(scale, "ScaleZ") * UnitsToMeters, Number(scale, "ScaleRandomZ"));
        main.startRotation3D = true;
        main.startRotationX = Rotation(animation, info, "X");
        main.startRotationY = Rotation(animation, info, "Y");
        main.startRotationZ = Rotation(animation, info, "Z");
        float radialSpeed = Number(velocity, "AllDirection") * UnitsToMeters * SourceStepsPerSecond;
        main.startSpeed = RandomRange(radialSpeed, Number(velocity, "VelRandom"));
        int count = Mathf.Max(1, Mathf.RoundToInt(Number(emission, "Rate")));
        main.maxParticles = count * 2;
        var emit = particles.emission;
        emit.rateOverTime = 0f;
        emit.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

        var shape = particles.shape;
        // 0 是源点发射；6 的带纬度体积适配为以局部 +Z 为外法线的半球。
        shape.enabled = (int)shapeData["VolumeType"] != 0;
        shape.shapeType = ParticleSystemShapeType.Hemisphere;
        shape.radius = Mathf.Max(Number(shapeData, "VolumeRadiusX"), Number(shapeData, "VolumeRadiusY"), Number(shapeData, "VolumeRadiusZ")) * UnitsToMeters;
        shape.rotation = Vector3.zero;
        shape.position = Vector3.zero;
        shape.randomPositionAmount = Number(emission, "PositionRandom") * UnitsToMeters;
        var forces = particles.forceOverLifetime;
        float acceleration = Number(emission, "GravityScale") * UnitsToMeters * SourceStepsPerSecond * SourceStepsPerSecond;
        forces.enabled = acceleration != 0f;
        forces.space = (bool)emission["IsWorldGravity"] ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
        forces.x = Number(emission, "GravityDirX") * acceleration;
        forces.y = Number(emission, "GravityDirY") * acceleration;
        forces.z = Number(emission, "GravityDirZ") * acceleration;
        var drag = particles.limitVelocityOverLifetime;
        float airResistance = Number(animation, "AirRes");
        drag.enabled = airResistance < 1f;
        drag.drag = airResistance > 0f ? -Mathf.Log(airResistance) * SourceStepsPerSecond : SourceStepsPerSecond;
        drag.multiplyDragByParticleSize = false;
        drag.multiplyDragByParticleVelocity = false;
        drag.limit = float.MaxValue;
        var size = particles.sizeOverLifetime;
        size.enabled = true;
        size.separateAxes = true;
        size.x = new ParticleSystem.MinMaxCurve(1f, Curve(animation, "ScaleAnim", "NumScaleKeys", "X", 1f));
        size.y = new ParticleSystem.MinMaxCurve(1f, Curve(animation, "ScaleAnim", "NumScaleKeys", "Y", 1f));
        size.z = new ParticleSystem.MinMaxCurve(1f, Curve(animation, "ScaleAnim", "NumScaleKeys", "Z", 1f));

        var custom = particles.customData;
        custom.enabled = false;
        var renderer = particles.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        int billboard = (int)particle["BillboardType"];
        bool velocityStretch = billboard == 5 && (int)scale["EnableAddScaleY"] != 0;
        // Unity的旧Stretch在速度为零时会坍缩；未启用速度拉伸的源层保留自身尺寸和旋转。
        renderer.renderMode = velocityStretch ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
        renderer.alignment = billboard == 3 ? ParticleSystemRenderSpace.Local : ParticleSystemRenderSpace.View;
        renderer.lengthScale = 1f;
        renderer.velocityScale = velocityStretch ? 1f / SourceStepsPerSecond : 0f;
        // 原顶点使用 (corner + Center/2) * size；Unity pivot同样按完整粒子尺寸偏移。
        renderer.pivot = new Vector3(Number(animation, "CenterX") * .5f, Number(animation, "CenterY") * .5f, 0f);
        renderer.sortingOrder = order;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.enabled = (int)info["IsParticleDraw"] != 0;
        renderer.SetActiveVertexStreams(new List<ParticleSystemVertexStream>
        {
            ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color,
            ParticleSystemVertexStream.UV, ParticleSystemVertexStream.AgePercent, ParticleSystemVertexStream.StableRandomX
        });
    }

    private static UnityEngine.Material Material(Shader shader, string name, JObject data, Dictionary<ulong, Texture2D> textures)
    {
        string path = MaterialDirectory + "/" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<UnityEngine.Material>(path);
        if (material == null)
        {
            material = new UnityEngine.Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }
        material.shader = shader;
        string[] names = { "_BaseMap", "_DetailMap", "_GlowMap" };
        for (int i = 0; i < names.Length; i++)
        {
            ulong id = (ulong)data["Sampler" + i]["TextureID"];
            bool exists = textures.TryGetValue(id, out Texture2D texture);
            material.SetTexture(names[i], exists ? texture : Texture2D.whiteTexture);
            ConfigureUv(material, data, i);
        }
        int sourceShader = (int)data["ShaderReferences"]["ShaderIndex"];
        // 按该版本已解码的片元程序选择公式；编号只属于这个原资源转换器。
        (int colorMode, int alphaMode) = sourceShader switch
        {
            1461 => (0, 0),
            1462 => (1, 1),
            1463 => (2, 0),
            1464 => (2, 3),
            1465 => (4, 4),
            1318 => (3, 5),
            1466 => (2, 2),
            1467 => (1, 0),
            1316 => (2, 0),
            1468 => (2, 2),
            756 => (0, 0), // Light的IsParticleDraw=0，不执行可见片元。
            _ => throw new InvalidOperationException("尚未解码的普通剑命中着色程序：" + sourceShader)
        };
        material.SetFloat("_ColorMode", colorMode);
        material.SetFloat("_AlphaMode", alphaMode);
        material.SetFloat("_ColorScale", Number(data["EmitterStatic"], "ColorScale"));
        material.SetFloat("_SourceLife", Number(data["ParticleData"], "Life"));
        material.SetFloat("_SoftParticleDistance", sourceShader == 1461 || sourceShader == 1462 || sourceShader == 1467
            ? Number(data["EmitterStatic"], "SoftPartcileDist") * UnitsToMeters : 0f);
        JToken state = data["RenderState"];
        bool blend = (bool)state["IsBlendEnable"];
        material.SetFloat("_SrcBlend", (float)(blend ? BlendMode.SrcAlpha : BlendMode.One));
        material.SetFloat("_DstBlend", (float)(!blend ? BlendMode.Zero
            : (int)state["BlendType"] == 0 ? BlendMode.OneMinusSrcAlpha : BlendMode.One));
        material.SetFloat("_ZTest", (bool)state["IsDepthTest"] ? (float)CompareFunction.LessEqual : (float)CompareFunction.Always);
        material.SetFloat("_ZWrite", (bool)state["IsDepthMask"] ? 1f : 0f);
        material.SetFloat("_AlphaThreshold", Number(data["EmitterStatic"], "AlphaThreshold"));
        material.SetTexture("_CurveMap", ColorCurves(name, data));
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
        // 原顶点程序使用Repeat倍数/UVDiv；例如Spike的2/2=1，不能把整张尖峰再切半。
        material.SetVector(prefix + "Grid", new Vector4(Number(scroll, "UVDivX"), Number(scroll, "UVDivY"),
            (repeat & 1) != 0 ? 2f : 1f, (repeat & 2) != 0 ? 2f : 1f));
        material.SetVector(prefix + "Pattern", new Vector4(Number(pattern, "Num"), (int)animation["PatternAnimType"],
            Number(pattern, "Frequency"), (int)animation["IsPatAnimLoopRandom"]));
        int count = Mathf.Max(1, Mathf.RoundToInt(Number(pattern, "Num")));
        int[] frames = pattern["Table"].Take(count).Select(value => (int)value).ToArray();
        bool identity = frames.SequenceEqual(Enumerable.Range(0, count));
        if ((int)animation["PatternAnimType"] != 0 && !identity && frames.Any(value => value != 0))
            throw new InvalidOperationException("普通剑命中尚未支持此纹理帧表：" + slot);
        material.SetVector(prefix + "Frames", new Vector4(count, identity ? 1f : 0f,
            (int)animation["InvRandU"], (int)animation["InvRandV"]));
    }

    private static float Wrap(JToken sampler, string axis)
        => (string)sampler[axis] switch
        {
            "ClampEdge" => 0f,
            "Repeat" => 1f,
            "Mirror" => 2f,
            _ => throw new InvalidOperationException("普通剑命中尚未支持此纹理寻址模式：" + sampler[axis])
        };

    private static Texture2D ColorCurves(string name, JObject data)
    {
        string path = MaterialDirectory + "/" + name + "_Curves.asset";
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (texture == null)
        {
            texture = new Texture2D(CurveSamples, 2, TextureFormat.RGBAHalf, false, true) { name = name + " color curves" };
            AssetDatabase.CreateAsset(texture, path);
        }
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;
        JToken animation = data["EmitterStatic"], color = data["ParticleColor"];
        var pixels = new Color[CurveSamples * 2];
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
                pixels[row * CurveSamples + i] = new Color(r.Evaluate(t), g.Evaluate(t), b.Evaluate(t), a.Evaluate(t));
            }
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
            case "Constant": return AnimationCurve.Constant(0f, 1f, initial);
            case "Animated8Key": return Curve(animation, name, "Num" + name + "Keys", axis, initial);
            default: throw new InvalidOperationException("普通剑命中尚未支持此颜色模式：" + name + "=" + color[name + "Type"]);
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

    // 百分比随机范围的运行解释未验证：寿命按缩短范围、尺寸/速度按以原值为中心的百分比范围适配。
    private static ParticleSystem.MinMaxCurve RandomRange(float value, float percent)
        => new ParticleSystem.MinMaxCurve(Mathf.Max(0f, value * (1f - percent / 200f)), value * (1f + percent / 200f));

    private static ParticleSystem.MinMaxCurve Rotation(JToken animation, JToken info, string axis)
    {
        float value = Number(animation, "RotateInit" + axis);
        float random = Number(animation, "RotateInitRand" + axis) + Number(info, "RotateRand" + axis);
        return new ParticleSystem.MinMaxCurve(value - random * .5f, value + random * .5f);
    }

    private static float Number(JToken value, string key) => (float)value[key];
    private static Vector3 Vector(JToken value, string prefix)
        => new Vector3(Number(value, prefix + "X"), Number(value, prefix + "Y"), Number(value, prefix + "Z"));
}
