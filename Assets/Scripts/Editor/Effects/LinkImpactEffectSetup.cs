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
            string path = Target + "/Textures/Masks/" + (string)entry["name"] + Path.GetExtension((string)entry["mask"]);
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
            limitations = "VFXB clock, billboard/shape enums, random ranges and NVN texture combiner are Unity adaptations; Light keeps original IsParticleDraw=0."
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
        custom.enabled = true;
        custom.SetMode(ParticleSystemCustomData.Custom1, ParticleSystemCustomDataMode.Vector);
        custom.SetVectorComponentCount(ParticleSystemCustomData.Custom1, 1);
        custom.SetVector(ParticleSystemCustomData.Custom1, 0, new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 1f)));
        var renderer = particles.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        int billboard = (int)particle["BillboardType"];
        renderer.renderMode = billboard == 5 ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
        renderer.alignment = billboard == 3 ? ParticleSystemRenderSpace.Local : ParticleSystemRenderSpace.View;
        renderer.lengthScale = 1f;
        renderer.velocityScale = (int)scale["EnableAddScaleY"] != 0 ? 1f / SourceStepsPerSecond : 0f;
        renderer.sortingOrder = order;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.enabled = (int)info["IsParticleDraw"] != 0;
        renderer.SetActiveVertexStreams(new List<ParticleSystemVertexStream>
        { ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV, ParticleSystemVertexStream.Custom1X });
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
        int textureCount = 0;
        string[] names = { "_BaseMap", "_DetailMap", "_GlowMap" };
        for (int i = 0; i < names.Length; i++)
        {
            ulong id = (ulong)data["Sampler" + i]["TextureID"];
            bool exists = textures.TryGetValue(id, out Texture2D texture);
            material.SetTexture(names[i], exists ? texture : Texture2D.whiteTexture);
            if (exists) textureCount++;
        }
        material.SetFloat("_TextureCount", textureCount);
        JToken color = data["ParticleColor"];
        bool secondColor = Number(color, "Color1R") != 1f || Number(color, "Color1G") != 1f || Number(color, "Color1B") != 1f
            || (int)data["EmitterStatic"]["NumColor1Keys"] > 0;
        material.SetFloat("_UseColor1", secondColor ? 1f : 0f);
        material.SetFloat("_DstBlend", (int)data["RenderState"]["BlendType"] == 0 ? (float)BlendMode.OneMinusSrcAlpha : (float)BlendMode.One);
        material.SetFloat("_ZTest", (bool)data["RenderState"]["IsDepthTest"] ? (float)CompareFunction.LessEqual : (float)CompareFunction.Always);
        material.SetTexture("_CurveMap", ColorCurves(name, data));
        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssetIfDirty(material);
        return material;
    }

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
            var r = Curve(animation, source, "Num" + source + "Keys", "X", Number(color, source + "R"));
            var g = Curve(animation, source, "Num" + source + "Keys", "Y", Number(color, source + "G"));
            var b = Curve(animation, source, "Num" + source + "Keys", "Z", Number(color, source + "B"));
            var a = Curve(animation, alpha, "Num" + alpha + "Keys", "X", Number(color, alpha));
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
