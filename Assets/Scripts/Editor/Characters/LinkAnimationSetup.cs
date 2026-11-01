using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// FBX files are conversion sources. Only the shared mesh and native clips stay in Assets.
public static class LinkAnimationSetup
{
    public static readonly string[] Names = { "Idle", "Walk", "Run", "WalkTurnLeft", "WalkTurnRight", "RunTurnLeft", "RunTurnRight" };
    public static readonly string[] TurningNames = { "WalkTurnLeft", "WalkTurnRight", "RunTurnLeft", "RunTurnRight" };
    [Serializable] private class Info { public int export_frame_count; public int export_fps; public float duration_seconds; public bool unity_loop_pose_correction; }

    [MenuItem("Tools/Link/Reimport animation clips from source folder")]
    public static void ReimportMenu()
    {
        string source = Path.GetFullPath(Path.Combine(Application.dataPath, "../../output/Link/Animations"));
        if (!Directory.Exists(source)) source = EditorUtility.OpenFolderPanel("Select Link animation source folder", "", "");
        if (!string.IsNullOrEmpty(source)) Reimport(source);
    }

    public static void Reimport(string sourceFolder)
    {
        sourceFolder = Path.GetFullPath(sourceFolder);
        // Check every source before touching the existing clips.
        foreach (string name in Names)
        {
            string source = SourceFolder(sourceFolder, name);
            if (!File.Exists(Path.Combine(source, "Link_" + name + ".fbx")) || !File.Exists(Path.Combine(source, name + "Info.json")))
                throw new FileNotFoundException("Animation source is incomplete: " + name + " in " + source);
        }
        var avatar = AssetDatabase.LoadAllAssetsAtPath(LinkAssetPaths.Model).OfType<Avatar>().FirstOrDefault(a => a.isValid);
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(LinkAssetPaths.Prefab);
        if (avatar == null || prefab == null) throw new InvalidOperationException("Configure the shared Link model first.");
        string temporary = "Assets/LinkAnimationImport_" + Guid.NewGuid().ToString("N");
        AssetDatabase.CreateFolder("Assets", Path.GetFileName(temporary));
        var scene = EditorSceneManager.NewPreviewScene();
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        instance.GetComponent<Animator>().enabled = false;
        try
        {
            Directory.CreateDirectory(LinkAssetPaths.Clips);
            AssetDatabase.Refresh();
            foreach (string name in Names)
            {
                string source = SourceFolder(sourceFolder, name);
                var info = JsonUtility.FromJson<Info>(File.ReadAllText(Path.Combine(source, name + "Info.json")));
                if (info == null || info.export_fps != 60 || info.export_frame_count <= 0)
                    throw new InvalidDataException("Expected 60 Hz animation metadata: " + name);
                string path = temporary + "/Link_" + name + ".fbx";
                File.Copy(Path.Combine(source, "Link_" + name + ".fbx"), path);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                var importer = (ModelImporter)AssetImporter.GetAtPath(path);
                importer.animationType = ModelImporterAnimationType.Generic;
                importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                importer.sourceAvatar = avatar;
                importer.importAnimation = true;
                importer.animationCompression = ModelImporterAnimationCompression.Off;
                importer.resampleCurves = true;
                importer.importCameras = importer.importLights = false;
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                if (importer.defaultClipAnimations.Length == 0) throw new InvalidDataException("No animation take: " + name);
                var take = importer.defaultClipAnimations[0];
                take.name = name;
                take.firstFrame = 0;
                take.lastFrame = info.export_frame_count;
                take.loopTime = true;
                take.loopPose = info.unity_loop_pose_correction;
                importer.clipAnimations = new[] { take };
                importer.SaveAndReimport();
                var imported = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview__"));
                string target = LinkAssetPaths.Clips + "/" + name + ".anim";
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(target);
                if (clip == null) { clip = new AnimationClip(); AssetDatabase.CreateAsset(clip, target); }
                // Updating the existing asset preserves all Animator and scene references.
                EditorUtility.CopySerialized(imported, clip);
                clip.name = name;
                clip.legacy = false;
                clip.frameRate = info.export_fps;
                clip.wrapMode = WrapMode.Loop;
                var settings = AnimationUtility.GetAnimationClipSettings(clip);
                settings.loopTime = true;
                settings.loopBlend = info.unity_loop_pose_correction;
                AnimationUtility.SetAnimationClipSettings(clip, settings);
                AnimationImportUtility.ReduceConstantCurves(clip);
                AnimationImportUtility.MatchBindingRoot(clip, instance, includeInactive: false);
                if (Mathf.Abs(clip.length - info.duration_seconds) > 0.001f || AnimationUtility.GetCurveBindings(clip).Length == 0)
                    throw new InvalidDataException("Invalid clip length or empty curves: " + name);
                EditorUtility.SetDirty(clip);
                AssetDatabase.SaveAssets();
                if (AssetDatabase.GetDependencies(target, true).Any(p => p.StartsWith(temporary + "/")))
                    throw new InvalidDataException("Clip still depends on the temporary FBX: " + name);
            }
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(instance);
            EditorSceneManager.ClosePreviewScene(scene);
            AssetDatabase.DeleteAsset(temporary);
            AssetDatabase.SaveAssets();
        }
        Debug.Log("Reimported seven Link clips using the shared rig; temporary animation FBXs removed.");
    }

    private static string SourceFolder(string root, string name) => name.Contains("Turn") ? Path.Combine(root, "Turning") : root;

}
