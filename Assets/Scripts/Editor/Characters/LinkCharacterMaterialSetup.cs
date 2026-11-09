using System;
using System.IO;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>显式应用 Link 原始材质计划；不改模型、角色装配或现有材质 GUID。</summary>
public static class LinkCharacterMaterialSetup
{
    private const string Root = "Assets/GameAsset/Characters/Link";
    private const string Metadata = Root + "/Metadata/CharacterMaterialPlan.json";

    [MenuItem("Tools/Zelda/角色/应用 Link 原版材质")]
    public static void Build()
    {
        string source = Path.GetFullPath(Path.Combine(Application.dataPath,
            "../../output/Link/CharacterShader/CharacterMaterialPlan.json"));
        string planText = File.ReadAllText(File.Exists(source) ? source : Metadata);
        var plan = JObject.Parse(planText);
        var entries = (JArray)plan["materials"];
        Shader shader = Shader.Find("Zelda/Characters/OriginalCharacter");
        if (shader == null) throw new InvalidDataException("OriginalCharacter.shader 尚未成功导入。");

        // Raw RG normals bypass Unity normal-map repacking. Color space comes
        // exclusively from original TXTG format, including shared textures.
        foreach (JProperty format in ((JObject)plan["textureColorSpaces"]).Properties())
        {
            string path = Root + "/" + format.Name;
            bool srgb = (bool)format.Value["srgb"];
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            bool changed = importer.textureType != TextureImporterType.Default || importer.sRGBTexture != srgb;
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = srgb;
            if (!srgb && importer.textureCompression != TextureImporterCompression.Uncompressed)
            {
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                changed = true;
            }
            if (changed) importer.SaveAndReimport();
        }

        foreach (JObject entry in entries)
        {
            string path = Root + "/Materials/" + (string)entry["material"] + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null) throw new InvalidDataException("原人物材质不存在：" + path);
            Undo.RecordObject(material, "应用 Link 原版材质");
            // Shader replacement retains _BaseMap/_BumpMap, their references,
            // _BaseColor and the emission properties used by HitFlashView.
            material.shader = shader;
            SetTexture(material, "_SourceAlbedo", entry, "albedo", Texture2D.whiteTexture);
            SetTexture(material, "_SourceNormal", entry, "normal", Texture2D.grayTexture);
            SetTexture(material, "_SourceSpm", entry, "spm", Texture2D.blackTexture);
            SetTexture(material, "_SourceAO", entry, "ao", Texture2D.whiteTexture);
            SetTexture(material, "_SourceTintMask", entry, "tintMask", Texture2D.whiteTexture);
            SetTexture(material, "_SourceTattoo", entry, "tattoo", Texture2D.blackTexture);
            SetTexture(material, "_SourceEyeShadow", entry, "eyeShadow", Texture2D.whiteTexture);
            SetTexture(material, "_SourceEmissionMask", entry, "emissionMask", Texture2D.blackTexture);
            SetTexture(material, "_SourceEmissionColor", entry, "emissionColorMap", Texture2D.whiteTexture);
            material.SetVector("_SourceColor0", Vector(entry["color0"]));
            material.SetVector("_SourceColor1", Vector(entry["color1"]));
            material.SetVector("_SourceColor2", Vector(entry["color2"]));
            material.SetVector("_SourceColor3", Vector(entry["color3"]));
            material.SetVector("_SourceColor4", Vector(entry["color4"]));
            material.SetVector("_SourceValues0", Vector(entry["values0"]));
            material.SetVector("_SourceValues1", Vector(entry["values1"]));
            material.SetVector("_SourceUvChannels", Vector(entry["uvChannels"]));
            material.SetVector("_SourceSpecSrt", Vector(entry["sourceSpecSrt"]));
            Texture normal = material.GetTexture("_SourceNormal");
            material.SetVector("_SourceFlags", new Vector4(normal.width > 1 ? 1 : 0,
                (float)entry["sourceSpecMaskMode"], HasTexture(entry, "tattoo") ? 1 : 0,
                (bool)entry["emissionEnabled"] ? 1 : 0));
            material.SetFloat("_SourceType", (float)entry["sourceType"]);
            material.SetFloat("_SourceGBufferFlags", (float)entry["sourceGbufferFlags"]);
            material.SetFloat("_SourceTint", (bool)entry["tintExpression"] ? 1 : 0);
            material.SetFloat("_SourceVertexBlend", (bool)entry["vertexBlendExpression"] ? 1 : 0);
            material.SetFloat("_SourceShadowScale", 1);
            material.SetFloat("_SourceShadowOff", 0);
            bool alphaClip = (bool)entry["alphaClip"];
            material.SetFloat("_AlphaClip", alphaClip ? 1 : 0);
            material.SetFloat("_Cutoff", (float)entry["cutoff"]);
            material.SetFloat("_Cull", (float)entry["cull"]);
            material.DisableKeyword("_NORMALMAP");
            material.DisableKeyword("_METALLICSPECGLOSSMAP");
            if (alphaClip) material.EnableKeyword("_ALPHATEST_ON"); else material.DisableKeyword("_ALPHATEST_ON");
            material.renderQueue = alphaClip ? (int)UnityEngine.Rendering.RenderQueue.AlphaTest
                : (int)UnityEngine.Rendering.RenderQueue.Geometry;
            material.SetOverrideTag("RenderType", alphaClip ? "TransparentCutout" : "Opaque");
            EditorUtility.SetDirty(material);
        }
        File.WriteAllText(Metadata, planText);
        AssetDatabase.ImportAsset(Metadata);
        AssetDatabase.SaveAssets();
        Debug.Log($"Link 人物材质已应用：{entries.Count} 份；原始材质计划：{Metadata}。场景可接入原版 GBuffer/deferred 光照公式或保留 Unity 适配；深度、阴影与环境状态由场景承载。");
    }

    private static bool HasTexture(JObject entry, string field) => !string.IsNullOrEmpty((string)entry[field]);

    private static Vector4 Vector(JToken array) => new Vector4((float)array[0], (float)array[1], (float)array[2], (float)array[3]);

    private static void SetTexture(Material material, string property, JObject entry, string field, Texture2D fallback)
    {
        if (!HasTexture(entry, field))
        {
            material.SetTexture(property, fallback);
            return;
        }
        string path = Root + "/" + (string)entry[field];
        Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (texture == null) throw new InvalidDataException("原材质贴图不存在：" + path);
        material.SetTexture(property, texture);
    }
}
