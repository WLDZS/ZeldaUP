using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// Batch entry point: -executeMethod AdditionalCharacterAssets.Run
// Sources stay outside Assets. Only one model per character and independent .anim assets are retained.
public static class AdditionalCharacterAssets
{
    // JsonUtility populates these source/plan DTO fields through serialization.
#pragma warning disable CS0649
    [Serializable] public class Plan { public Character[] characters; public string reportPath; }
    [Serializable] public class Character
    {
        public string name, assetRoot, modelPath, prefabPath, sourceModel, sourceBindings, sourceTextures, exportPackagePath;
        public bool createModel, refreshClips;
        public Clip[] clips;
    }
    [Serializable] public class Clip { public string name, sourceFbx, sourceInfo, folder; public bool inPlaceXZ; }
    [Serializable] private class Info
    {
        public string name, source_animation, source_file;
        public int source_frame_count, export_frame_count, source_timebase_fps, export_fps, animated_bones;
        public float duration_seconds;
        public bool loop, unity_loop_pose_correction, static_pose;
    }
    [Serializable] private class Bindings { public Binding[] bindings; }
    [Serializable] private class Binding
    {
        public string material, baseColor, normalMap, emissionMap;
        public bool alphaClip;
        public float smoothness, alphaCutoff;
        public float[] baseColorTint, emissionColorTint;
    }
    [Serializable] private class SourceSamples { public SourceBone[] bones; }
    [Serializable] private class SourceBone { public string name; public SourceSample[] samples; }
    [Serializable] private class SourceSample { public float[] translation; }
#pragma warning restore CS0649
    [Serializable] private class Origin
    {
        public string sourceFbx, sourceInfo, sourceFbxSha256, sourceInfoSha256, clipAsset;
    }
    [Serializable] private class Report
    {
        public bool passed;
        public string unityVersion, planPath, error;
        public int totalClips, totalSourceFrames, totalExportIntervals;
        public List<CharacterReport> characters = new List<CharacterReport>();
    }
    [Serializable] private class CharacterReport
    {
        public string name, prefab, model, controller, package;
        public ModelReport geometry;
        public List<ClipReport> clips = new List<ClipReport>();
    }
    [Serializable] private class ModelReport
    {
        public int meshes, vertices, triangles, bones, unweightedVertices, invalidBoneReferences, missingTextures;
        public bool genericAvatarValid, urpMaterials, boneDeformationVerified;
        public float heightMeters, maxVertexMovementMeters;
        public string testedBone;
    }
    [Serializable] private class ClipReport
    {
        public string name, asset, sourceAnimation, sourceFile, sourceFbxSha256, sourceInfoSha256, rootPath;
        public int sourceFrames, exportIntervals, sourceTimebaseFps, sourceAnimatedBones, curveCount, sampleCount;
        public float fps, seconds, maxBoneMovementMeters, maxBoneRotationDegrees, maxMeshMovementMeters;
        public bool loop, loopBlend, finiteCurves, bindingsValid, temporaryDependenciesAbsent, dynamicallyDeformed, staticPose;
        public bool expectedInPlaceXZ, sourceRootSamplesAvailable, sourceVerticalRangeVerified;
        public Vector3 rootDeltaMeters, rootRangeMeters;
        public float maxRootXZMovementMeters, sourceRootYRangeMeters;
    }

    [Obsolete]
    public static void Run()
    {
        string workspace = Path.GetFullPath(Path.Combine(Application.dataPath, "../.."));
        RunFromPlan(Path.Combine(workspace, "work/asset-expansion/ImportPlan.json"));
    }

    [Obsolete]
    public static void RunFromPlan(string planPath)
    {
        string workspace = Path.GetFullPath(Path.Combine(Application.dataPath, "../.."));
        planPath = Path.GetFullPath(planPath);
        var plan = JsonUtility.FromJson<Plan>(File.ReadAllText(planPath));
        ValidatePlan(plan);
        string reportPath = string.IsNullOrEmpty(plan.reportPath)
            ? Path.Combine(workspace, "output/AssetExpansionValidation.json") : Path.GetFullPath(plan.reportPath);
        var report = new Report { unityVersion = Application.unityVersion, planPath = planPath };
        string temporary = "Assets/AdditionalAnimationImport_" + Guid.NewGuid().ToString("N");
        EnsureFolder(temporary);
        try
        {
            foreach (var character in plan.characters)
            {
                if (character.createModel) ConfigureModel(character);
                var avatar = AssetDatabase.LoadAllAssetsAtPath(character.modelPath).OfType<Avatar>().FirstOrDefault(a => a.isValid);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(character.prefabPath);
                if (avatar == null || prefab == null) throw new InvalidDataException("Shared model/prefab/Avatar missing: " + character.name);
                var characterReport = new CharacterReport { name = character.name, model = character.modelPath, prefab = character.prefabPath };
                report.characters.Add(characterReport);
                characterReport.geometry = ValidateModel(prefab);
                foreach (var item in character.clips)
                {
                    string infoText = File.ReadAllText(item.sourceInfo);
                    var info = ReadInfo(item, infoText);
                    string target = ClipPath(character, item);
                    string originPath = OriginPath(character, item);
                    var origin = MakeOrigin(item, target);
                    AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(target);
                    if (clip != null)
                    {
                        CheckExistingOrigin(originPath, origin, character.refreshClips);
                    }
                    if (clip == null || character.refreshClips)
                    {
                        var importedClip = ImportClip(item, info, avatar, prefab, temporary);
                        if (clip == null)
                        {
                            clip = importedClip;
                            EnsureFolder(Path.GetDirectoryName(target));
                            AssetDatabase.CreateAsset(clip, target);
                        }
                        else
                        {
                            // Retain the existing GUID and Animator references when re-exporting the same source.
                            EditorUtility.CopySerialized(importedClip, clip);
                            UnityEngine.Object.DestroyImmediate(importedClip);
                            EditorUtility.SetDirty(clip);
                        }
                        EnsureFolder(Path.GetDirectoryName(originPath));
                        File.WriteAllText(originPath, JsonUtility.ToJson(origin, true) + "\n");
                        AssetDatabase.ImportAsset(originPath, ImportAssetOptions.ForceSynchronousImport);
                        string infoAsset = originPath.Replace(".origin.json", ".info.json");
                        File.WriteAllText(infoAsset, infoText);
                        AssetDatabase.ImportAsset(infoAsset, ImportAssetOptions.ForceSynchronousImport);
                        AssetDatabase.SaveAssetIfDirty(clip);
                    }
                    var clipReport = ValidateClip(clip, item, info, origin, prefab, temporary);
                    characterReport.clips.Add(clipReport);
                    report.totalClips++;
                    report.totalSourceFrames += info.source_frame_count;
                    report.totalExportIntervals += info.export_frame_count;
                    Debug.Log("Validated " + character.name + "/" + item.name + ": " + info.duration_seconds + " s, 60 Hz, loop=" + info.loop);
                }
                if (character.createModel) characterReport.controller = ConfigureController(character);
            }
            for (int index = 0; index < plan.characters.Length; index++)
            {
                var character = plan.characters[index];
                if (string.IsNullOrEmpty(character.exportPackagePath)) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(character.exportPackagePath));
                string[] assets = AssetDatabase.FindAssets("", new[] { character.assetRoot }).Select(AssetDatabase.GUIDToAssetPath)
                    .Where(path => !AssetDatabase.IsValidFolder(path)).Distinct().OrderBy(path => path).ToArray();
                AssetDatabase.ExportPackage(assets, character.exportPackagePath, ExportPackageOptions.Default);
                if (!File.Exists(character.exportPackagePath) || new FileInfo(character.exportPackagePath).Length == 0)
                    throw new IOException("Unity package export produced no file: " + character.exportPackagePath);
                report.characters[index].package = character.exportPackagePath;
            }
            report.passed = true;
            Debug.Log("Additional character assets validated: " + report.totalClips + " clips.");
        }
        catch (Exception error)
        {
            report.error = error.ToString();
            throw;
        }
        finally
        {
            AssetDatabase.DeleteAsset(temporary);
            Directory.CreateDirectory(Path.GetDirectoryName(reportPath));
            File.WriteAllText(reportPath, JsonUtility.ToJson(report, true) + "\n");
        }
    }

    private static void ValidatePlan(Plan plan)
    {
        if (plan == null || plan.characters == null || plan.characters.Length == 0) throw new InvalidDataException("Empty import plan.");
        var targets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var character in plan.characters)
        {
            if (string.IsNullOrEmpty(character.name) || character.clips == null || character.clips.Length == 0)
                throw new InvalidDataException("Character name/clips are missing.");
            RequireAssetPath(character.assetRoot);
            RequireAssetPath(character.modelPath);
            RequireAssetPath(character.prefabPath);
            if (!string.IsNullOrEmpty(character.exportPackagePath) && !Path.IsPathRooted(character.exportPackagePath))
                throw new InvalidDataException("exportPackagePath must be absolute.");
            if (!character.modelPath.StartsWith(character.assetRoot + "/", StringComparison.Ordinal)
                || !character.prefabPath.StartsWith(character.assetRoot + "/", StringComparison.Ordinal))
                throw new InvalidDataException("Model and prefab must belong to the character folder.");
            if (character.createModel)
            {
                RequireFile(character.sourceModel);
                RequireFile(character.sourceBindings);
                if (!Path.IsPathRooted(character.sourceTextures) || !Directory.Exists(character.sourceTextures))
                    throw new DirectoryNotFoundException(character.sourceTextures);
            }
            foreach (var item in character.clips)
            {
                if (string.IsNullOrEmpty(item.name) || item.name.IndexOfAny(new[] { '/', '\\' }) >= 0)
                    throw new InvalidDataException("Clip name must be a single filename.");
                RequireFile(item.sourceFbx);
                RequireFile(item.sourceInfo);
                ReadInfo(item, File.ReadAllText(item.sourceInfo));
                string target = ClipPath(character, item);
                RequireAssetPath(target);
                if (!targets.Add(target)) throw new InvalidDataException("Duplicate clip target: " + target);
                if (File.Exists(target)) CheckExistingOrigin(OriginPath(character, item), MakeOrigin(item, target), character.refreshClips);
            }
        }
    }

    private static Info ReadInfo(Clip item, string json)
    {
        var info = JsonUtility.FromJson<Info>(json);
        if (info == null || info.export_fps != 60 || info.export_frame_count <= 0 || !Finite(info.duration_seconds)
            || Mathf.Abs(info.duration_seconds - info.export_frame_count / 60f) > 0.0001f
            || string.IsNullOrEmpty(info.source_animation) || !Regex.IsMatch(json, "\"loop\"\\s*:"))
            throw new InvalidDataException("Invalid 60 Hz source metadata: " + item.sourceInfo);
        return info;
    }

    private static AnimationClip ImportClip(Clip item, Info info, Avatar avatar, GameObject prefab, string temporary)
    {
        string path = temporary + "/" + Guid.NewGuid().ToString("N") + ".fbx";
        File.Copy(item.sourceFbx, path);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var importer = (ModelImporter)AssetImporter.GetAtPath(path);
        importer.animationType = ModelImporterAnimationType.Generic;
        importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
        importer.sourceAvatar = avatar;
        importer.importAnimation = true;
        importer.animationCompression = ModelImporterAnimationCompression.Off;
        importer.resampleCurves = true;
        importer.optimizeGameObjects = false;
        importer.importCameras = importer.importLights = false;
        importer.materialImportMode = ModelImporterMaterialImportMode.None;
        if (importer.defaultClipAnimations.Length != 1) throw new InvalidDataException("Expected one animation take: " + item.sourceFbx);
        var take = importer.defaultClipAnimations[0];
        take.name = item.name;
        take.firstFrame = 0;
        take.lastFrame = info.export_frame_count;
        take.loopTime = info.loop;
        take.loopPose = info.loop && info.unity_loop_pose_correction;
        importer.clipAnimations = new[] { take };
        importer.SaveAndReimport();
        var imported = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Single(c => !c.name.StartsWith("__preview__"));
        var clip = UnityEngine.Object.Instantiate(imported);
        clip.name = item.name;
        clip.legacy = false;
        clip.frameRate = 60;
        clip.wrapMode = info.loop ? WrapMode.Loop : WrapMode.Once;
        var settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = info.loop;
        settings.loopBlend = info.loop && info.unity_loop_pose_correction;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        AnimationImportUtility.ReduceConstantCurves(clip);
        if (AnimationUtility.GetCurveBindings(clip).Any(b => b.type != typeof(Transform)))
            throw new InvalidDataException("Unexpected non-Transform animation binding: " + clip.name);
        AnimationImportUtility.MatchBindingRoot(clip, prefab, includeInactive: true);
        if (Mathf.Abs(clip.length - info.duration_seconds) > 0.001f) throw new InvalidDataException("Imported duration differs: " + item.name);
        return clip;
    }

    private static ClipReport ValidateClip(AnimationClip clip, Clip item, Info info, Origin origin, GameObject prefab, string temporary)
    {
        var settings = AnimationUtility.GetAnimationClipSettings(clip);
        var bindings = AnimationUtility.GetCurveBindings(clip);
        var report = new ClipReport { name = item.name, asset = origin.clipAsset, sourceAnimation = info.source_animation,
            sourceFile = info.source_file, sourceFbxSha256 = origin.sourceFbxSha256, sourceInfoSha256 = origin.sourceInfoSha256,
            sourceFrames = info.source_frame_count, exportIntervals = info.export_frame_count, sourceTimebaseFps = info.source_timebase_fps,
            sourceAnimatedBones = info.animated_bones, curveCount = bindings.Length, fps = clip.frameRate, seconds = clip.length,
            loop = settings.loopTime, loopBlend = settings.loopBlend, expectedInPlaceXZ = item.inPlaceXZ, staticPose = info.static_pose };
        if (clip.frameRate != 60 || Mathf.Abs(clip.length - info.duration_seconds) > 0.001f || bindings.Length == 0
            || settings.loopTime != info.loop || settings.loopBlend != (info.loop && info.unity_loop_pose_correction))
            throw new InvalidDataException("Clip settings differ from source metadata: " + item.name);
        foreach (var binding in bindings)
        {
            if (binding.type != typeof(Transform) || (!string.IsNullOrEmpty(binding.path) && prefab.transform.Find(binding.path) == null))
                throw new InvalidDataException("Unresolved animation path: " + item.name + " / " + binding.path);
            var curve = AnimationUtility.GetEditorCurve(clip, binding);
            foreach (var key in curve.keys)
                if (!Finite(key.time) || !Finite(key.value) || float.IsNaN(key.inTangent) || float.IsNaN(key.outTangent))
                    throw new InvalidDataException("Invalid animation key: " + item.name + " / " + binding.path);
            // Infinite tangents are legal stepped interpolation; evaluate the resulting curve at each exported sample.
            for (int frame = 0; frame <= info.export_frame_count; frame++)
                if (!Finite(curve.Evaluate(frame / 60f))) throw new InvalidDataException("Non-finite sampled curve: " + item.name);
        }
        report.finiteCurves = report.bindingsValid = true;
        report.temporaryDependenciesAbsent = !AssetDatabase.GetDependencies(origin.clipAsset, true).Any(p => p.StartsWith(temporary + "/", StringComparison.Ordinal));
        if (!report.temporaryDependenciesAbsent) throw new InvalidDataException("Temporary FBX dependency remains: " + item.name);
        var scene = EditorSceneManager.NewPreviewScene();
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        var meshes = new List<Mesh>();
        try
        {
            foreach (var animator in instance.GetComponentsInChildren<Animator>(true)) { animator.enabled = false; animator.applyRootMotion = false; }
            var bones = instance.GetComponentsInChildren<Transform>(true);
            var root = bones.FirstOrDefault(t => t.name == "Root");
            if (root == null) throw new InvalidDataException("Locomotion Root bone is missing: " + item.name);
            report.rootPath = AnimationUtility.CalculateTransformPath(root, instance.transform);
            var renderers = instance.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            clip.SampleAnimation(instance, 0);
            var initialPositions = bones.Select(b => instance.transform.InverseTransformPoint(b.position)).ToArray();
            var initialRotations = bones.Select(b => b.localRotation).ToArray();
            Vector3 initialRoot = instance.transform.InverseTransformPoint(root.position);
            Vector3 min = initialRoot, max = initialRoot, currentRoot = initialRoot;
            var initialVertices = renderers.Select(r => BakeVertices(r, meshes)).ToArray();
            int bakeStride = Mathf.Max(1, info.export_frame_count / 12);
            for (int frame = 0; frame <= info.export_frame_count; frame++)
            {
                clip.SampleAnimation(instance, frame / 60f);
                report.sampleCount++;
                currentRoot = instance.transform.InverseTransformPoint(root.position);
                min = Vector3.Min(min, currentRoot); max = Vector3.Max(max, currentRoot);
                Vector3 delta = currentRoot - initialRoot;
                report.maxRootXZMovementMeters = Mathf.Max(report.maxRootXZMovementMeters, new Vector2(delta.x, delta.z).magnitude);
                for (int bone = 0; bone < bones.Length; bone++)
                {
                    var position = instance.transform.InverseTransformPoint(bones[bone].position);
                    if (!Finite(position) || !Finite(bones[bone].localScale)) throw new InvalidDataException("Non-finite sampled pose: " + item.name);
                    report.maxBoneMovementMeters = Mathf.Max(report.maxBoneMovementMeters, Vector3.Distance(initialPositions[bone], position));
                    report.maxBoneRotationDegrees = Mathf.Max(report.maxBoneRotationDegrees, Quaternion.Angle(initialRotations[bone], bones[bone].localRotation));
                }
                if (frame % bakeStride != 0 && frame != info.export_frame_count) continue;
                for (int renderer = 0; renderer < renderers.Length; renderer++)
                {
                    var vertices = BakeVertices(renderers[renderer], meshes);
                    for (int vertex = 0; vertex < vertices.Length; vertex++)
                    {
                        if (!Finite(vertices[vertex])) throw new InvalidDataException("Non-finite skinned vertex: " + item.name);
                        report.maxMeshMovementMeters = Mathf.Max(report.maxMeshMovementMeters, Vector3.Distance(initialVertices[renderer][vertex], vertices[vertex]));
                    }
                }
            }
            report.rootDeltaMeters = currentRoot - initialRoot;
            report.rootRangeMeters = max - min;
            report.dynamicallyDeformed = report.maxMeshMovementMeters > 0.00001f;
            if (!report.dynamicallyDeformed && !info.static_pose) throw new InvalidDataException("Clip does not deform the character mesh: " + item.name);
            if (item.inPlaceXZ && report.maxRootXZMovementMeters > 0.001f)
                throw new InvalidDataException("In-place root XZ drift exceeds 1 mm: " + item.name + " = " + report.maxRootXZMovementMeters);
            string sourcePath = item.sourceInfo.EndsWith("Info.json", StringComparison.Ordinal)
                ? item.sourceInfo.Substring(0, item.sourceInfo.Length - "Info.json".Length) + "Source.json" : null;
            if (sourcePath != null && File.Exists(sourcePath))
            {
                var samples = JsonUtility.FromJson<SourceSamples>(File.ReadAllText(sourcePath));
                var sourceRoot = samples.bones?.FirstOrDefault(b => b.name == "Root");
                if (sourceRoot != null && sourceRoot.samples != null && sourceRoot.samples.Length > 0)
                {
                    report.sourceRootSamplesAvailable = true;
                    var heights = sourceRoot.samples.Select(s => s.translation[1]).ToArray();
                    report.sourceRootYRangeMeters = heights.Max() - heights.Min();
                    report.sourceVerticalRangeVerified = Mathf.Abs(report.sourceRootYRangeMeters - report.rootRangeMeters.y) <= 0.001f;
                    if (!report.sourceVerticalRangeVerified) throw new InvalidDataException("Root Y range differs from source: " + item.name
                        + " source=" + report.sourceRootYRangeMeters + " Unity=" + report.rootRangeMeters.y);
                }
            }
            return report;
        }
        finally
        {
            foreach (var mesh in meshes) UnityEngine.Object.DestroyImmediate(mesh);
            UnityEngine.Object.DestroyImmediate(instance);
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }

    private static void ConfigureModel(Character character)
    {
        EnsureFolder(character.assetRoot + "/Models");
        EnsureFolder(character.assetRoot + "/Metadata");
        EnsureFolder(character.assetRoot + "/Materials");
        EnsureFolder(Path.GetDirectoryName(character.prefabPath));
        CopyVerified(character.sourceModel, character.modelPath);
        string bindingsPath = character.assetRoot + "/Metadata/UnityMaterialBindings.json";
        CopyVerified(character.sourceBindings, bindingsPath);
        foreach (string source in Directory.GetFiles(character.sourceTextures, "*", SearchOption.AllDirectories))
        {
            if (source.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)) continue;
            string destination = character.assetRoot + "/Textures/" + Path.GetRelativePath(character.sourceTextures, source).Replace('\\', '/');
            EnsureFolder(Path.GetDirectoryName(destination));
            CopyVerified(source, destination);
        }
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        var file = JsonUtility.FromJson<Bindings>(File.ReadAllText(bindingsPath));
        if (file?.bindings == null || file.bindings.Length == 0) throw new InvalidDataException("Empty material bindings.");
        var normalPaths = new HashSet<string>(file.bindings.Where(b => !string.IsNullOrEmpty(b.normalMap)).Select(b => character.assetRoot + "/" + b.normalMap));
        var colorPaths = new HashSet<string>(file.bindings.Select(b => character.assetRoot + "/" + b.baseColor)
            .Concat(file.bindings.Where(b => !string.IsNullOrEmpty(b.emissionMap)).Select(b => character.assetRoot + "/" + b.emissionMap)));
        foreach (string asset in Directory.GetFiles(character.assetRoot + "/Textures", "*", SearchOption.AllDirectories).Select(p => p.Replace('\\', '/')))
        {
            if (!(AssetImporter.GetAtPath(asset) is TextureImporter texture)) continue;
            bool normal = normalPaths.Contains(asset);
            texture.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            texture.sRGBTexture = !normal && colorPaths.Contains(asset);
            texture.mipmapEnabled = true;
            texture.maxTextureSize = 2048;
            texture.SaveAndReimport();
        }
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null || GraphicsSettings.currentRenderPipeline == null) throw new InvalidOperationException("This import expects URP/Lit.");
        var model = AssetImporter.GetAtPath(character.modelPath) as ModelImporter;
        if (model == null) throw new InvalidDataException("Model did not import: " + character.modelPath);
        model.animationType = ModelImporterAnimationType.Generic;
        model.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        model.importAnimation = false;
        model.importCameras = model.importLights = false;
        model.isReadable = true;
        model.optimizeGameObjects = false;
        model.importNormals = ModelImporterNormals.Import;
        model.importTangents = ModelImporterTangents.CalculateMikk;
        model.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        model.globalScale = 1;
        foreach (var binding in file.bindings)
        {
            if (string.IsNullOrEmpty(binding.material) || binding.material.IndexOfAny(new[] { '/', '\\' }) >= 0)
                throw new InvalidDataException("Invalid material name.");
            var baseMap = AssetDatabase.LoadAssetAtPath<Texture2D>(character.assetRoot + "/" + binding.baseColor);
            var normalMap = string.IsNullOrEmpty(binding.normalMap) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(character.assetRoot + "/" + binding.normalMap);
            var emissionMap = string.IsNullOrEmpty(binding.emissionMap) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(character.assetRoot + "/" + binding.emissionMap);
            if (baseMap == null || (!string.IsNullOrEmpty(binding.normalMap) && normalMap == null)
                || (!string.IsNullOrEmpty(binding.emissionMap) && emissionMap == null)) throw new InvalidDataException("Missing texture: " + binding.material);
            string path = character.assetRoot + "/Materials/" + binding.material + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null) { material = new Material(shader); AssetDatabase.CreateAsset(material, path); }
            material.shader = shader;
            material.SetTexture("_BaseMap", baseMap);
            material.SetColor("_BaseColor", BindingColor(binding.baseColorTint, Color.white));
            material.SetTexture("_BumpMap", normalMap);
            material.SetTexture("_EmissionMap", emissionMap);
            material.SetColor("_EmissionColor", emissionMap != null ? BindingColor(binding.emissionColorTint, Color.white) : Color.black);
            if (emissionMap != null) material.EnableKeyword("_EMISSION"); else material.DisableKeyword("_EMISSION");
            material.SetFloat("_BumpScale", 0.4f);
            material.SetFloat("_Smoothness", binding.smoothness);
            material.SetFloat("_Cull", 0);
            material.SetFloat("_Surface", 0);
            material.SetFloat("_ZWrite", 1);
            material.SetFloat("_AlphaClip", binding.alphaClip ? 1 : 0);
            material.SetFloat("_Cutoff", binding.alphaCutoff > 0 ? binding.alphaCutoff : 0.5f);
            material.SetFloat("_SpecularHighlights", 0);
            if (normalMap != null) material.EnableKeyword("_NORMALMAP"); else material.DisableKeyword("_NORMALMAP");
            if (binding.alphaClip) material.EnableKeyword("_ALPHATEST_ON"); else material.DisableKeyword("_ALPHATEST_ON");
            material.renderQueue = binding.alphaClip ? (int)RenderQueue.AlphaTest : (int)RenderQueue.Geometry;
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            model.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), binding.material), material);
        }
        AssetDatabase.SaveAssets();
        model.SaveAndReimport();
        if (AssetDatabase.LoadAssetAtPath<GameObject>(character.prefabPath) != null) return;
        var scene = EditorSceneManager.NewPreviewScene();
        var sourceModel = AssetDatabase.LoadAssetAtPath<GameObject>(character.modelPath);
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(sourceModel, scene);
        try
        {
            instance.name = character.name;
            var animator = instance.GetComponent<Animator>();
            if (animator == null) animator = instance.AddComponent<Animator>();
            animator.applyRootMotion = false;
            PrefabUtility.SaveAsPrefabAsset(instance, character.prefabPath);
        }
        finally { UnityEngine.Object.DestroyImmediate(instance); EditorSceneManager.ClosePreviewScene(scene); }
    }

    private static Color BindingColor(float[] rgba, Color fallback)
    {
        if (rgba == null || rgba.Length == 0) return fallback;
        if (rgba.Length != 4 || rgba.Any(v => !Finite(v))) throw new InvalidDataException("Invalid material color.");
        return new Color(rgba[0], rgba[1], rgba[2], rgba[3]);
    }

    private static ModelReport ValidateModel(GameObject prefab)
    {
        var scene = EditorSceneManager.NewPreviewScene();
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        var meshes = new List<Mesh>();
        try
        {
            var animator = instance.GetComponent<Animator>();
            if (animator != null) animator.enabled = false;
            var renderers = instance.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (renderers.Length == 0) throw new InvalidDataException("No skinned meshes: " + prefab.name);
            var report = new ModelReport { meshes = renderers.Length, genericAvatarValid = animator != null && animator.avatar != null && animator.avatar.isValid,
                urpMaterials = renderers.All(r => r.sharedMaterials.All(m => m != null && m.shader != null && m.shader.name == "Universal Render Pipeline/Lit")) };
            var bones = new HashSet<Transform>();
            Bounds bounds = default;
            bool haveBounds = false;
            foreach (var renderer in renderers)
            {
                var mesh = renderer.sharedMesh;
                if (mesh == null) throw new InvalidDataException("Missing shared mesh.");
                report.vertices += mesh.vertexCount; report.triangles += mesh.triangles.Length / 3;
                foreach (var bone in renderer.bones) if (bone == null) report.invalidBoneReferences++; else bones.Add(bone);
                var counts = mesh.GetBonesPerVertex();
                var weights = mesh.GetAllBoneWeights();
                try
                {
                    int weightIndex = 0;
                    for (int vertex = 0; vertex < mesh.vertexCount; vertex++)
                    {
                        float sum = 0;
                        int count = counts.Length > vertex ? counts[vertex] : 0;
                        for (int influence = 0; influence < count; influence++)
                        {
                            var weight = weights[weightIndex++]; sum += weight.weight;
                            if (!Finite(weight.weight) || weight.boneIndex < 0 || weight.boneIndex >= renderer.bones.Length) report.invalidBoneReferences++;
                        }
                        if (!Finite(sum) || Mathf.Abs(sum - 1) > 0.01f) report.unweightedVertices++;
                    }
                }
                finally { counts.Dispose(); weights.Dispose(); }
                foreach (var material in renderer.sharedMaterials)
                    if (material == null || material.GetTexture("_BaseMap") == null
                        || (material.IsKeywordEnabled("_NORMALMAP") && material.GetTexture("_BumpMap") == null)
                        || (material.IsKeywordEnabled("_EMISSION") && material.GetTexture("_EmissionMap") == null)) report.missingTextures++;
                foreach (var vertex in BakeVertices(renderer, meshes))
                {
                    Vector3 position = renderer.transform.TransformPoint(vertex);
                    if (!Finite(position)) throw new InvalidDataException("Non-finite rest vertex.");
                    if (!haveBounds) { bounds = new Bounds(position, Vector3.zero); haveBounds = true; } else bounds.Encapsulate(position);
                }
            }
            report.bones = bones.Count; report.heightMeters = bounds.size.y;
            var joint = bones.FirstOrDefault(b => b.name == "Arm_1_L" || b.name == "Arm_L" || b.name == "Elbow_L")
                ?? bones.FirstOrDefault(b => b.name.Contains("Arm") || b.name.Contains("Leg")) ?? bones.First();
            report.testedBone = joint.name;
            var before = renderers.Select(r => BakeVertices(r, meshes)).ToArray();
            joint.localRotation *= Quaternion.Euler(0, 0, 30);
            for (int renderer = 0; renderer < renderers.Length; renderer++)
            {
                var after = BakeVertices(renderers[renderer], meshes);
                for (int vertex = 0; vertex < after.Length; vertex++)
                {
                    if (!Finite(after[vertex])) throw new InvalidDataException("Non-finite deformed vertex.");
                    report.maxVertexMovementMeters = Mathf.Max(report.maxVertexMovementMeters, Vector3.Distance(before[renderer][vertex], after[vertex]));
                }
            }
            report.boneDeformationVerified = report.maxVertexMovementMeters > 0.001f;
            if (report.unweightedVertices != 0 || report.invalidBoneReferences != 0 || report.missingTextures != 0
                || !report.genericAvatarValid || !report.urpMaterials || !report.boneDeformationVerified)
                throw new InvalidDataException("Model validation failed: " + JsonUtility.ToJson(report));
            return report;
        }
        finally
        {
            foreach (var mesh in meshes) UnityEngine.Object.DestroyImmediate(mesh);
            UnityEngine.Object.DestroyImmediate(instance);
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }

    private static string ConfigureController(Character character)
    {
        string path = character.assetRoot + "/Animations/Controller/" + character.name + "_Actions.controller";
        EnsureFolder(Path.GetDirectoryName(path));
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
        if (controller == null)
        {
            controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            var stateMachine = controller.layers[0].stateMachine;
            foreach (var item in character.clips)
            {
                var state = stateMachine.AddState(item.name);
                state.motion = AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipPath(character, item));
                state.writeDefaultValues = false;
                if (item.name.Equals("Idle", StringComparison.OrdinalIgnoreCase)) stateMachine.defaultState = state;
            }
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
        }
        var contents = PrefabUtility.LoadPrefabContents(character.prefabPath);
        try
        {
            var animator = contents.GetComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            PrefabUtility.SaveAsPrefabAsset(contents, character.prefabPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(contents); }
        return path;
    }

    private static Vector3[] BakeVertices(SkinnedMeshRenderer renderer, List<Mesh> owned)
    {
        var mesh = new Mesh();
        renderer.BakeMesh(mesh);
        // Keep only managed samples; destroy each temporary mesh immediately to bound native memory.
        try { return mesh.vertices; }
        finally { UnityEngine.Object.DestroyImmediate(mesh); }
    }
    private static string ClipPath(Character character, Clip clip) => character.assetRoot + "/Animations/Clips/"
        + (string.IsNullOrEmpty(clip.folder) ? "" : clip.folder.Trim('/') + "/") + clip.name + ".anim";
    private static string OriginPath(Character character, Clip clip) => character.assetRoot + "/Metadata/AdditionalAnimations/"
        + (string.IsNullOrEmpty(clip.folder) ? "" : clip.folder.Trim('/') + "/") + clip.name + ".origin.json";
    private static Origin MakeOrigin(Clip item, string target) => new Origin { sourceFbx = Path.GetFullPath(item.sourceFbx), sourceInfo = Path.GetFullPath(item.sourceInfo),
        sourceFbxSha256 = Hash(item.sourceFbx), sourceInfoSha256 = Hash(item.sourceInfo), clipAsset = target };
    private static void CheckExistingOrigin(string path, Origin expected, bool allowSourceRevision)
    {
        if (!File.Exists(path)) throw new InvalidDataException("Refusing to overwrite an existing clip without this import's origin record: " + expected.clipAsset);
        var existing = JsonUtility.FromJson<Origin>(File.ReadAllText(path));
        if (existing == null || existing.sourceFbx != expected.sourceFbx || existing.sourceInfo != expected.sourceInfo
            || (!allowSourceRevision && (existing.sourceFbxSha256 != expected.sourceFbxSha256 || existing.sourceInfoSha256 != expected.sourceInfoSha256))
            || existing.clipAsset != expected.clipAsset)
            throw new InvalidDataException("Existing clip has a different source; it was not overwritten: " + expected.clipAsset);
    }
    private static void CopyVerified(string source, string destination)
    {
        if (File.Exists(destination))
        {
            if (Hash(source) != Hash(destination)) throw new InvalidDataException("Refusing to replace a different existing source asset: " + destination);
            return;
        }
        File.Copy(source, destination);
    }
    private static string Hash(string path)
    {
        using (var algorithm = SHA256.Create()) using (var stream = File.OpenRead(path))
            return BitConverter.ToString(algorithm.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
    }
    private static void RequireFile(string path)
    {
        if (string.IsNullOrEmpty(path) || !Path.IsPathRooted(path) || !File.Exists(path)) throw new FileNotFoundException("Expected an absolute source file path.", path);
    }
    private static void RequireAssetPath(string path)
    {
        if (string.IsNullOrEmpty(path) || !path.StartsWith("Assets/", StringComparison.Ordinal) || path.Contains("\\") || path.Split('/').Any(part => part == ".." || part == "."))
            throw new InvalidDataException("Invalid project asset path: " + path);
    }
    private static void EnsureFolder(string path)
    {
        path = path.Replace('\\', '/');
        RequireAssetPath(path);
        if (AssetDatabase.IsValidFolder(path)) return;
        if (Directory.Exists(path))
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            if (AssetDatabase.IsValidFolder(path)) return;
            throw new IOException("Existing folder could not be registered with the Asset Database: " + path);
        }
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        if (parent != "Assets") EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
    private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    private static bool Finite(Vector3 value) => Finite(value.x) && Finite(value.y) && Finite(value.z);
}
