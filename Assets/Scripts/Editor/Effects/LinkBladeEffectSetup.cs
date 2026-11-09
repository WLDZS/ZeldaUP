using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>用已解码的刀光层、原RGBA与着色公式更新三个刀光预制体。</summary>
public static class LinkBladeEffectSetup
{
    private const string Target = "Assets/GameAsset/Effects/Link";

    [MenuItem("Tools/Zelda/特效/重建原始刀光材质")]
    private static void BuildFromMenu() => Build();

    public static object Build()
    {
        string source = Path.GetFullPath(Path.Combine(Application.dataPath, "../../output/Link/Effects"));
        var mapping = JObject.Parse(File.ReadAllText(source + "/Metadata/Blade/BladeMapping.json"));
        var catalog = JObject.Parse(File.ReadAllText(source + "/Catalog.json"));
        SwordBlurData swordBlur = ImportSwordBlur(source);
        Shader shader = Shader.Find("Zelda/Effects/OriginalBlade");
        if (shader == null) throw new InvalidOperationException("缺少 Zelda/Effects/OriginalBlade 着色器。");
        var textures = new Dictionary<ulong, Texture2D>();
        var ids = mapping["textures"].Select(t => (ulong)t["guid"]).ToHashSet();
        foreach (JToken texture in catalog["textures"].Where(t => ids.Contains((ulong)t["guid"])))
        {
            // 单独导入源RGBA设置，避免改变蓄力/命中特效共用纹理的导入参数。
            string path = Target + "/Textures/Blade/" + (string)texture["name"] + ".png";
            LinkEffectAssetBuilder.Copy(source, (string)texture["original"], path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = false;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.mipmapEnabled = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            textures.Add((ulong)texture["guid"], AssetDatabase.LoadAssetAtPath<Texture2D>(path));
        }
        var paths = new List<string>();
        Texture2D additiveNeutral = AdditiveNeutral();
        Mesh previewArc = AssetDatabase.LoadAssetAtPath<Mesh>(Target + "/Meshes/SlashArc.asset");
        foreach (JToken variant in mapping["variants"])
        {
            string path = Target + "/Prefabs/Attack/" + (string)variant["prefab"] + ".prefab";
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                for (int i = root.transform.childCount - 1; i >= 0; i--)
                    UnityEngine.Object.DestroyImmediate(root.transform.GetChild(i).gameObject);
                int order = 0;
                foreach (JToken layer in variant["layers"])
                {
                    string emitterPath = Path.Combine(source, (string)layer["emitter"]);
                    var data = JObject.Parse(File.ReadAllText(emitterPath));
                    Material material = BuildMaterial(shader, (string)variant["effect"], (string)layer["name"], data,
                        textures, additiveNeutral, order, ReadSwordBlurParameters(emitterPath));
                    ParticleSystem particles;
                    if (order == 0) particles = root.GetComponent<ParticleSystem>();
                    else
                    {
                        var child = new GameObject((string)layer["name"]);
                        child.transform.SetParent(root.transform, false);
                        particles = child.AddComponent<ParticleSystem>();
                    }
                    Configure(particles, material, previewArc, order++);
                }
                PrefabUtility.SaveAsPrefabAsset(root, path);
                paths.Add(path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        foreach (string file in Directory.GetFiles(source + "/Metadata/Blade", "*", SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(source, file).Replace('\\', '/');
            LinkEffectAssetBuilder.Copy(source, relative, Target + "/" + relative);
        }
        var library = AssetDatabase.LoadAssetAtPath<CueLibrary>(Target + "/LinkCueLibrary.asset");
        CueBinding slash = library.Find("weapon.sword.slash");
        slash.SwordBlur = swordBlur;
        slash.TrailBaseSocket = "SwordBlurBase";
        EditorUtility.SetDirty(library);
        AssetDatabase.SaveAssetIfDirty(library);
        return new { prefabs = paths, textures = textures.Count, visibleLayers = mapping["variants"].Sum(v => v["layers"].Count()),
            swordBlurAnimations = swordBlur.Animations.Length };
    }

    private static Vector4 ReadSwordBlurParameters(string emitterPath)
    {
        string[] paths = Directory.GetFiles(Path.GetDirectoryName(emitterPath), Path.GetFileNameWithoutExtension(emitterPath) + ".*.CADP.bin");
        if (paths.Length != 1) throw new InvalidDataException("刀光层需要唯一 CADP 记录：" + emitterPath);
        byte[] bytes = File.ReadAllBytes(paths[0]);
        if (bytes.Length < 0x40) throw new InvalidDataException("刀光 CADP 记录不完整：" + paths[0]);
        var parameters = new Vector4(BitConverter.ToSingle(bytes, 0x34), BitConverter.ToSingle(bytes, 0x38),
            BitConverter.ToSingle(bytes, 0x3c), 0f);
        if (!Finite(parameters.x) || !Finite(parameters.y) || !Finite(parameters.z) || parameters.x <= 0f || parameters.y <= 0f)
            throw new InvalidDataException("刀光 CADP 宽度或历史窗口无效：" + paths[0]);
        return parameters;
    }

    private static SwordBlurData ImportSwordBlur(string source)
    {
        var document = JObject.Parse(File.ReadAllText(Path.Combine(source, "Metadata/SwordBlur/PlayerSwordBlur.json")));
        JToken provenance = document["source"];
        string originalPath = Path.GetFullPath(Path.Combine(source, "../../../work/romfs", (string)provenance["romfsPath"]));
        using (SHA256 hash = SHA256.Create())
        using (var stream = File.OpenRead(originalPath))
        {
            string digest = BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
            if (digest != (string)provenance["compressedSha256"])
                throw new InvalidDataException("原版 WBR 文件与提取来源 SHA256 不一致：" + originalPath);
        }
        var animations = new List<SwordBlurData.Animation>();
        Matrix4x4 reflectX = Matrix4x4.Scale(new Vector3(-1f, 1f, 1f));
        foreach (JToken record in document["records"])
        {
            string name = (string)record["animation"];
            (string key, string clip) = name switch
            {
                "Sword_Attack_S1" => ("sword_attack_01", "Attack01"),
                "Sword_Attack_S2" => ("sword_attack_02", "Attack02"),
                "Sword_Attack_S3" => ("sword_attack_03", "Attack03"),
                "Sword_Attack_SF" => ("sword_attack_04", "Attack04"),
                _ => throw new InvalidDataException("未支持的 WBR 动画：" + name)
            };
            var clipSource = JObject.Parse(File.ReadAllText(Path.Combine(source, "../Animations/MasterSword", clip + "Source.json")));
            int frameCount = (int)clipSource["source_frame_count"];
            int start = (int)record["startFrame"], end = (int)record["endFrame"], count = (int)record["sampleCount"];
            var samples = (JArray)record["samples"];
            if ((string)clipSource["source_animation"] != name || frameCount <= 0 || start < 0 || end > frameCount
                || end <= start || count != (end - start) * 10 || samples.Count != count || animations.Any(a => a.Key == key))
                throw new InvalidDataException("原版 WBR 动画或样本范围不匹配：" + name);
            var weaponFrames = new Matrix4x4[count];
            var baseFrames = new Matrix4x4[count];
            for (int i = 0; i < count; i++)
            {
                weaponFrames[i] = ReadSourceFrame(samples[i], "weapon");
                baseFrames[i] = ReadSourceFrame(samples[i], "base");
            }
            // 原加载器按十点段插值武器朝向，并将原平移与边界线性插值各混合一半；最后一段不改。
            for (int block = 0; block < count / 10 - 1; block++)
            {
                int first = block * 10;
                Matrix4x4 a = weaponFrames[first], b = weaponFrames[first + 10];
                for (int k = 0; k < 10; k++)
                {
                    int i = first + k;
                    float t = k / 10f;
                    Vector3 position = .5f * (Vector3)weaponFrames[i].GetColumn(3)
                        + .5f * Vector3.Lerp((Vector3)a.GetColumn(3), (Vector3)b.GetColumn(3), t);
                    weaponFrames[i] = Matrix4x4.TRS(position, Quaternion.Slerp(a.rotation, b.rotation, t), Vector3.one);
                }
            }
            for (int i = 0; i < count; i++)
            {
                weaponFrames[i] = reflectX * weaponFrames[i] * reflectX;
                baseFrames[i] = reflectX * baseFrames[i] * reflectX;
            }
            animations.Add(new SwordBlurData.Animation { Key = key, FrameCount = frameCount, StartFrame = start, EndFrame = end,
                WeaponFrames = weaponFrames, BaseFrames = baseFrames });
        }
        if (animations.Count != 4) throw new InvalidDataException("WBR 数据必须包含四段普通攻击。");
        string path = Target + "/Meshes/PlayerSwordBlur.asset";
        LinkEffectAssetBuilder.EnsureFolder(Path.GetDirectoryName(path));
        var data = AssetDatabase.LoadAssetAtPath<SwordBlurData>(path);
        if (data == null) { data = ScriptableObject.CreateInstance<SwordBlurData>(); AssetDatabase.CreateAsset(data, path); }
        data.Animations = animations.ToArray();
        EditorUtility.SetDirty(data);
        AssetDatabase.SaveAssetIfDirty(data);
        return data;
    }

    internal static Matrix4x4 ReadSourceFrame(JToken sample, string prefix)
    {
        Vector3 ReadVector(string field)
        {
            var values = (JArray)sample[field];
            if (values.Count != 3) throw new InvalidDataException("WBR 向量不是三分量：" + field);
            var value = new Vector3((float)values[0], (float)values[1], (float)values[2]);
            if (!Finite(value.x) || !Finite(value.y) || !Finite(value.z)) throw new InvalidDataException("WBR 向量含有非有限值：" + field);
            return value;
        }
        Vector3 position = ReadVector(prefix + "Position"), axisAngle = ReadVector(prefix + "AxisAngle");
        float angle = axisAngle.magnitude;
        Quaternion rotation = angle > 0f ? Quaternion.AngleAxis(angle * Mathf.Rad2Deg, axisAngle / angle) : Quaternion.identity;
        return Matrix4x4.TRS(position, rotation, Vector3.one);
    }

    private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

    internal static Material BuildMaterial(Shader shader, string effect, string layer, JObject data, Dictionary<ulong, Texture2D> textures,
        Texture2D additiveNeutral, int order, Vector4 swordBlurParameters)
    {
        string path = Target + "/Materials/Blade/" + effect + "/" + layer + ".mat";
        LinkEffectAssetBuilder.EnsureFolder(Path.GetDirectoryName(path));
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null) { material = new Material(shader); AssetDatabase.CreateAsset(material, path); }
        material.shader = shader;
        string[] samplers = { "_BaseMap", "_DetailMap", "_MaskMap" };
        var rotations = Vector4.zero;
        for (int i = 0; i < 3; i++)
        {
            JToken sampler = data["Sampler" + i], animation = data["TextureAnim" + i];
            JToken scroll = data["EmitterStatic"]["TexScrollAnim" + i];
            // 空加法支路使用RGB乘法单位元1、alpha加法单位元0；原运行时dummy纹理尚未追踪。
            Texture fallback = i == 1 && (int)data["ShaderReferences"]["ShaderIndex"] == 0 ? additiveNeutral : Texture2D.whiteTexture;
            material.SetTexture(samplers[i], textures.TryGetValue((ulong)sampler["TextureID"], out Texture2D texture) ? texture : fallback);
            bool scale = (bool)animation["IsScale"], move = (bool)animation["IsScroll"];
            material.SetVector("_Uv" + i + "Transform", new Vector4(scale ? (float)scroll["ScaleX"] : 1f,
                scale ? (float)scroll["ScaleY"] : 1f, move ? (float)scroll["ScrollX"] : 0f, move ? (float)scroll["ScrollY"] : 0f));
            int repeat = (int)animation["Repeat"];
            material.SetVector("_Uv" + i + "Grid", new Vector4((float)scroll["UVDivX"], (float)scroll["UVDivY"],
                (repeat & 1) != 0 ? 2f : 1f, (repeat & 2) != 0 ? 2f : 1f));
            float Wrap(string key) => (string)sampler[key] switch
            { "ClampEdge" => 0f, "Repeat" => 1f, "Mirror" => 2f, _ => throw new InvalidDataException("未知刀光纹理寻址：" + sampler[key]) };
            material.SetVector("_Uv" + i + "Wrap", new Vector4(Wrap("WrapU"), Wrap("WrapV"), 0f, 0f));
            material.SetVector("_Uv" + i + "Random", new Vector4(move ? (float)scroll["ScrollRandomX"] : 0f,
                move ? (float)scroll["ScrollRandomY"] : 0f, 0f, 0f));
            rotations[i] = (bool)animation["IsRotate"] ? (float)scroll["Rotation"] : 0f;
        }
        material.SetVector("_UvRotation", rotations);
        JToken color = data["ParticleColor"], info = data["EmitterInfo"], state = data["RenderState"], source = data["EmitterStatic"];
        for (int i = 0; i < 2; i++)
        {
            string c = "Color" + i;
            material.SetColor("_Color" + i, new Color((float)color[c + "R"] * (float)info[c + "R"],
                (float)color[c + "G"] * (float)info[c + "G"], (float)color[c + "B"] * (float)info[c + "B"],
                (float)color["Alpha" + i] * (float)info[c + "A"]));
        }
        material.SetFloat("_Mode", (int)data["ShaderReferences"]["ShaderIndex"]);
        material.SetFloat("_ColorScale", (float)source["ColorScale"]);
        material.SetVector("_SwordBlurParams", swordBlurParameters);
        material.SetFloat("_AlphaThreshold", (float)source["AlphaThreshold"]);
        material.SetFloat("_SoftDistance", (int)color["IsSoftParticle"] != 0 ? (float)source["SoftPartcileDist"] : 0f);
        material.SetVector("_FacingRange", new Vector4((float)source["SoftEdgeParam1"], (float)source["SoftEdgeParam2"], 0f, 0f));
        material.SetFloat("_DstBlend", (int)state["BlendType"] == 0 ? (float)BlendMode.OneMinusSrcAlpha : (float)BlendMode.One);
        material.SetFloat("_ZTest", (bool)state["IsDepthTest"] ? (float)CompareFunction.LessEqual : (float)CompareFunction.Always);
        material.SetFloat("_Cull", (int)state["DisplaySide"] == 1 ? (float)CullMode.Back : (float)CullMode.Off);
        material.renderQueue = 3000 + order;
        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssetIfDirty(material);
        return material;
    }

    internal static Texture2D AdditiveNeutral()
    {
        string path = Target + "/Textures/Blade/AdditiveNeutral.asset";
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (texture == null)
        {
            texture = new Texture2D(1, 1, TextureFormat.RGBA32, false, true) { name = "AdditiveNeutral" };
            AssetDatabase.CreateAsset(texture, path);
        }
        texture.SetPixel(0, 0, new Color(1f, 1f, 1f, 0f));
        texture.Apply(false, false);
        EditorUtility.SetDirty(texture);
        AssetDatabase.SaveAssetIfDirty(texture);
        return texture;
    }

    internal static void Configure(ParticleSystem particles, Material material, Mesh arc, int order)
    {
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = particles.main;
        // 原DrawPath=7由武器历史驱动；独立预览弧和0.25秒仅供素材检查。
        main.loop = false; main.duration = .25f; main.startLifetime = .25f;
        main.startDelay = 0f; main.startSpeed = 0f; main.startSize3D = false; main.startSize = 1f;
        main.startRotation3D = false; main.startRotation = 0f; main.startColor = Color.white;
        main.gravityModifier = 0f; main.playOnAwake = true;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        var emission = particles.emission;
        emission.enabled = true; emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
        var shape = particles.shape; shape.enabled = false;
        var size = particles.sizeOverLifetime; size.enabled = false;
        var color = particles.colorOverLifetime; color.enabled = false;
        var sheet = particles.textureSheetAnimation; sheet.enabled = false;
        var renderer = particles.GetComponent<ParticleSystemRenderer>();
        renderer.enabled = true; renderer.sharedMaterial = material;
        renderer.renderMode = ParticleSystemRenderMode.Mesh; renderer.mesh = arc;
        renderer.alignment = ParticleSystemRenderSpace.Local; renderer.sortingOrder = order;
        renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
    }
}
