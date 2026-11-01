using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// Editor-only import helper. It changes assets only in the selected Link folder.
public static class LinkUnitySetup
{
    private const string DefaultRoot = "Assets/Characters/Link";

    [Serializable] private class BindingFile { public Binding[] bindings; }
    [Serializable] private class Binding
    {
        public string material;
        public string baseColor;
        public string normalMap;
        public bool alphaClip;
        public float smoothness;
    }
    [Serializable] private class Report
    {
        public string unityVersion;
        public string prefab;
        public int meshes;
        public int vertices;
        public int triangles;
        public int bones;
        public int unweightedVertices;
        public int invalidBoneReferences;
        public int missingTextures;
        public bool urpMaterials;
        public bool genericAvatarValid;
        public bool boneDeformationVerified;
        public float heightMeters;
        public string testedBone;
        public float maxVertexMovementMeters;
    }

    [MenuItem("Tools/Link/Configure model and create prefab")]
    private static void ConfigureMenu() { Debug.Log(Configure(DefaultRoot)); }

    public static string Configure(string root = DefaultRoot)
    {
        root = root.TrimEnd('/');
        string modelPath = root + "/Models/Link.fbx";
        string bindingPath = root + "/Metadata/UnityMaterialBindings.json";
        var file = JsonUtility.FromJson<BindingFile>(File.ReadAllText(bindingPath));
        var normalPaths = new HashSet<string>(file.bindings.Where(x => !string.IsNullOrEmpty(x.normalMap))
            .Select(x => root + "/" + x.normalMap));
        foreach (string path in Directory.GetFiles(root + "/Textures", "*.png", SearchOption.AllDirectories))
        {
            string assetPath = path.Replace('\\', '/');
            var texture = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (texture == null) throw new InvalidOperationException("Texture not imported: " + path);
            bool normal = normalPaths.Contains(assetPath);
            bool color = path.Contains("_Alb") || path.Contains("BaseColor") || path.Contains("_Emm") || path.Contains("_Emc");
            var desiredType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            bool changed = texture.textureType != desiredType || texture.sRGBTexture != (!normal && color);
            texture.textureType = desiredType;
            texture.sRGBTexture = !normal && color;
            texture.mipmapEnabled = true;
            texture.maxTextureSize = 2048;
            if (changed) texture.SaveAndReimport();
        }

        bool useUrp = GraphicsSettings.currentRenderPipeline != null;
        Shader shader = Shader.Find(useUrp ? "Universal Render Pipeline/Lit" : "Standard");
        if (shader == null) throw new InvalidOperationException("Required material shader is unavailable");
        string materialsFolder = root + "/Materials";
        if (!AssetDatabase.IsValidFolder(materialsFolder)) AssetDatabase.CreateFolder(root, "Materials");
        var model = AssetImporter.GetAtPath(modelPath) as ModelImporter;
        if (model == null) throw new InvalidOperationException("Model not imported: " + modelPath);
        model.animationType = ModelImporterAnimationType.Generic;
        model.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        model.importAnimation = false;
        model.importCameras = false;
        model.importLights = false;
        model.isReadable = true;
        model.optimizeGameObjects = false;
        model.importNormals = ModelImporterNormals.Import;
        model.importTangents = ModelImporterTangents.CalculateMikk;
        model.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        model.globalScale = 1.0f;

        int missingTextures = 0;
        foreach (var binding in file.bindings)
        {
            string materialPath = materialsFolder + "/" + binding.material + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, materialPath);
            }
            material.shader = shader;
            Texture2D baseMap = AssetDatabase.LoadAssetAtPath<Texture2D>(root + "/" + binding.baseColor);
            Texture2D normalMap = string.IsNullOrEmpty(binding.normalMap) ? null
                : AssetDatabase.LoadAssetAtPath<Texture2D>(root + "/" + binding.normalMap);
            if (baseMap == null || (!string.IsNullOrEmpty(binding.normalMap) && normalMap == null)) missingTextures++;
            material.SetTexture(useUrp ? "_BaseMap" : "_MainTex", baseMap);
            material.SetColor(useUrp ? "_BaseColor" : "_Color", Color.white);
            material.SetTexture("_BumpMap", normalMap);
            material.SetFloat("_BumpScale", 0.4f);
            material.SetFloat(useUrp ? "_Smoothness" : "_Glossiness", binding.smoothness);
            if (normalMap != null) material.EnableKeyword("_NORMALMAP");
            else material.DisableKeyword("_NORMALMAP");
            if (useUrp)
            {
                material.SetFloat("_Cull", 0);
                material.SetFloat("_Surface", 0);
                material.SetFloat("_ZWrite", 1);
                material.SetFloat("_AlphaClip", binding.alphaClip ? 1 : 0);
                material.SetFloat("_Cutoff", 0.5f);
                material.SetFloat("_SpecularHighlights", 0);
                if (binding.alphaClip) material.EnableKeyword("_ALPHATEST_ON");
                else material.DisableKeyword("_ALPHATEST_ON");
            }
            material.renderQueue = binding.alphaClip ? (int)RenderQueue.AlphaTest : (int)RenderQueue.Geometry;
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            model.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), binding.material), material);
        }
        AssetDatabase.SaveAssets();
        model.SaveAndReimport();
        GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
        var previewScene = EditorSceneManager.NewPreviewScene();
        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(source, previewScene);
        try
        {
            instance.name = "Link";
            string prefabPath = root + "/Prefabs/Link.prefab";
            var previous = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            var previousAnimator = previous == null ? null : previous.GetComponent<Animator>();
            var configuredAnimator = instance.GetComponent<Animator>();
            configuredAnimator.runtimeAnimatorController = previousAnimator != null && previousAnimator.runtimeAnimatorController != null
                ? previousAnimator.runtimeAnimatorController
                : AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(root + "/Animations/Controller/Link_Locomotion.controller");
            configuredAnimator.applyRootMotion = false;
            PrefabUtility.SaveAsPrefabAsset(instance, prefabPath);
            var renderers = instance.GetComponentsInChildren<SkinnedMeshRenderer>();
            var report = new Report { unityVersion = Application.unityVersion, prefab = prefabPath,
                meshes = renderers.Length, missingTextures = missingTextures,
                urpMaterials = useUrp && renderers.All(r => r.sharedMaterials.All(m =>
                    m != null && m.shader != null && m.shader.name == "Universal Render Pipeline/Lit")) };
            var bones = new HashSet<Transform>();
            Bounds bounds = renderers[0].bounds;
            foreach (var renderer in renderers)
            {
                Mesh mesh = renderer.sharedMesh;
                report.vertices += mesh.vertexCount;
                report.triangles += mesh.triangles.Length / 3;
                bounds.Encapsulate(renderer.bounds);
                foreach (var bone in renderer.bones)
                    if (bone == null) report.invalidBoneReferences++; else bones.Add(bone);
                foreach (BoneWeight weight in mesh.boneWeights)
                    if (weight.weight0 + weight.weight1 + weight.weight2 + weight.weight3 < 0.99f)
                        report.unweightedVertices++;
            }
            report.bones = instance.GetComponentsInChildren<Transform>().Count(t =>
                t != instance.transform && !t.name.Equals("Link_Rig") && t.GetComponent<Renderer>() == null);
            report.heightMeters = bounds.size.y;
            var animator = instance.GetComponent<Animator>();
            report.genericAvatarValid = animator != null && animator.avatar != null && animator.avatar.isValid;
            Transform joint = instance.GetComponentsInChildren<Transform>()
                .FirstOrDefault(t => t.name == "Arm_1_L" || t.name == "Arm_L" || t.name == "Elbow_L");
            if (joint == null) throw new InvalidOperationException("Arm joint was not found");
            report.testedBone = joint.name;
            var initialMeshes = renderers.Select(r => { var m = new Mesh(); r.BakeMesh(m); return m; }).ToArray();
            // Skinned renderer culling bounds are deliberately padded. Measure the
            // actual rest-pose geometry instead of treating those bounds as height.
            Bounds geometryBounds = new Bounds(renderers[0].transform.TransformPoint(initialMeshes[0].vertices[0]), Vector3.zero);
            for (int i = 0; i < renderers.Length; i++)
                foreach (Vector3 vertex in initialMeshes[i].vertices)
                    geometryBounds.Encapsulate(renderers[i].transform.TransformPoint(vertex));
            report.heightMeters = geometryBounds.size.y;
            Quaternion rotation = joint.localRotation;
            joint.localRotation = rotation * Quaternion.Euler(0, 0, 30);
            for (int i = 0; i < renderers.Length; i++)
            {
                Mesh deformed = new Mesh();
                renderers[i].BakeMesh(deformed);
                Vector3[] before = initialMeshes[i].vertices;
                Vector3[] after = deformed.vertices;
                for (int v = 0; v < before.Length; v++)
                {
                    if (!float.IsFinite(after[v].x) || !float.IsFinite(after[v].y) || !float.IsFinite(after[v].z))
                        throw new InvalidOperationException("Non-finite skinned vertex");
                    report.maxVertexMovementMeters = Mathf.Max(report.maxVertexMovementMeters,
                        Vector3.Distance(before[v], after[v]));
                }
                UnityEngine.Object.DestroyImmediate(initialMeshes[i]);
                UnityEngine.Object.DestroyImmediate(deformed);
            }
            joint.localRotation = rotation;
            report.boneDeformationVerified = report.maxVertexMovementMeters > 0.001f;
            if (report.meshes != 24 || report.unweightedVertices != 0 || report.invalidBoneReferences != 0
                || missingTextures != 0 || !report.genericAvatarValid || !report.boneDeformationVerified
                || report.heightMeters < 1.7f || report.heightMeters > 1.9f)
                throw new InvalidOperationException("Link validation failed: " + JsonUtility.ToJson(report));
            string json = JsonUtility.ToJson(report, true);
            File.WriteAllText(root + "/Metadata/UnityValidation.json", json + "\n");
            AssetDatabase.ImportAsset(root + "/Metadata/UnityValidation.json");
            AssetDatabase.SaveAssets();
            return json;
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(instance);
            EditorSceneManager.ClosePreviewScene(previewScene);
        }
    }
}
