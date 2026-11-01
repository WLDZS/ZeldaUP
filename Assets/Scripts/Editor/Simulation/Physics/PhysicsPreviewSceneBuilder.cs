using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Zelda.Simulation.Components;
using Zelda.Simulation.Configs;
using Zelda.Simulation.Math;
using Zelda.Editor.Configs;

namespace Zelda.Editor.Simulation.Physics
{
    public static class PhysicsPreviewSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/PhysicsPreview.unity";

        [MenuItem("Tools/Zelda/物理/打开物理测试场景")]
        public static void OpenScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildScene(); EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        public static string BuildScene()
        {
            if (File.Exists(ScenePath)) return ScenePath;
            Scene previous = SceneManager.GetActiveScene();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            try
            {
                EnsureFolder("Assets/GameAsset/PhysicsPreview");
                var root = new GameObject("PhysicsPreview");
                var floor = Box("Ground", new Vector3(0, -.5f, 0), new Vector3(20, 1, 20), Quaternion.identity, root.transform, new Color(.28f, .32f, .38f));
                var wall = Box("Wall", new Vector3(2, 1.5f, 0), new Vector3(.2f, 3, 7), Quaternion.identity, root.transform, new Color(.32f, .58f, .82f));
                var step = Box("Step_0.2m", new Vector3(-.5f, .1f, 2), new Vector3(2, .2f, 1.5f), Quaternion.identity, root.transform, new Color(.38f, .72f, .52f));
                var high = Box("Step_0.6m", new Vector3(-.5f, .3f, 5), new Vector3(2, .6f, 1.5f), Quaternion.identity, root.transform, new Color(.78f, .43f, .4f));
                var ramp = Box("Ramp_25deg", new Vector3(-4, .8f, 2), new Vector3(2, .3f, 4.5f), Quaternion.Euler(-25, 0, 0), root.transform, new Color(.55f, .48f, .76f));
                ActorConfig characterConfig = CharacterConfig();
                var character = CreateActor("CapsuleCharacter", characterConfig, new Vector3(-4, 1.5f, -3), root.transform, true, new Color(.95f, .66f, .22f));
                var session = root.AddComponent<PhysicsPreviewSession>(); session.Configure(new[] { character, floor, wall, step, high, ramp }, character);
                var cameraObject = new GameObject("Main Camera");
                var camera = cameraObject.AddComponent<Camera>(); cameraObject.tag = "MainCamera";
                cameraObject.transform.position = new Vector3(10, 10, -12); cameraObject.transform.LookAt(new Vector3(-1, 1, 1));
                camera.orthographic = true; camera.orthographicSize = 9; camera.backgroundColor = new Color(.08f, .1f, .14f); camera.clearFlags = CameraClearFlags.SolidColor;
                var light = new GameObject("Directional Light").AddComponent<Light>(); light.type = LightType.Directional;
                light.intensity = 2; light.transform.rotation = Quaternion.Euler(50, -30, 0);
                WriteExample("PhysicsCharacter", characterConfig); WriteExample("PhysicsBox", BoxConfig(Vector3.one, Quaternion.identity));
                EnsureFolder("Assets/Scenes"); EditorSceneManager.SaveScene(scene, ScenePath);
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
                if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
            }
            return ScenePath;
        }

        public static void CreatePreview(ActorConfig config)
        {
            var value = new GameObject("ActorPhysicsPreview"); Undo.RegisterCreatedObjectUndo(value, "创建物理预览");
            var preview = value.AddComponent<PhysicsActorPreview>(); preview.SetConfiguration(config);
            Selection.activeGameObject = value; SceneView.RepaintAll();
        }

        private static PhysicsActorPreview Box(string name, Vector3 position, Vector3 size, Quaternion rotation, Transform parent, Color color)
            => CreateActor(name, BoxConfig(size, rotation), position, parent, false, color);

        private static PhysicsActorPreview CreateActor(string name, ActorConfig config, Vector3 position, Transform parent, bool capsule, Color color)
        {
            var root = new GameObject(name); root.transform.SetParent(parent); root.transform.position = position;
            var preview = root.AddComponent<PhysicsActorPreview>(); preview.SetConfiguration(config);
            var visual = GameObject.CreatePrimitive(capsule ? PrimitiveType.Capsule : PrimitiveType.Cube);
            visual.name = "Visual"; Object.DestroyImmediate(visual.GetComponent<Collider>()); visual.transform.SetParent(root.transform, false);
            visual.GetComponent<Renderer>().sharedMaterial = Material(name, color);
            preview.SetVisual(visual.transform); preview.RefreshVisual(); return preview;
        }

        private static Material Material(string name, Color color)
        {
            string path = "Assets/GameAsset/PhysicsPreview/" + name + ".mat";
            var value = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (value != null) return value;
            value = new Material(Shader.Find("Universal Render Pipeline/Lit")); value.color = color;
            AssetDatabase.CreateAsset(value, path); return value;
        }

        private static ActorConfig BoxConfig(Vector3 size, Quaternion rotation)
        {
            var box = new BoxColliderConfig { SizeXRaw = PhysicsConfigGUI.Raw(size.x),
                SizeYRaw = PhysicsConfigGUI.Raw(size.y), SizeZRaw = PhysicsConfigGUI.Raw(size.z) };
            PhysicsConfigGUI.SetRotation(box, rotation);
            return new ActorConfig { Components = new System.Collections.Generic.List<ComponentConfig> {
                new ComponentConfig { Type = nameof(TransformComponent) }, new ComponentConfig { Type = nameof(BoxColliderComponent), BoxCollider = box } } };
        }

        private static ActorConfig CharacterConfig()
        {
            var value = JsonUtility.FromJson<ActorConfig>(File.ReadAllText("Assets/Resources/Configs/Actors/Player.json"));
            value.Components.RemoveAll(c => c.ClientOnly);
            if (!value.Components.Any(c => c.Type == nameof(CapsuleColliderComponent)))
                value.Components.Add(new ComponentConfig { Type = nameof(CapsuleColliderComponent), CapsuleCollider = new CapsuleColliderConfig() });
            if (!value.Components.Any(c => c.Type == nameof(CharacterControllerComponent)))
                value.Components.Add(new ComponentConfig { Type = nameof(CharacterControllerComponent), CharacterController = new CharacterControllerConfig() });
            return value;
        }

        private static void WriteExample(string name, ActorConfig value)
        {
            string path = "Assets/Resources/Configs/Actors/" + name + ".json";
            if (File.Exists(path)) return;
            File.WriteAllText(path, JsonUtility.ToJson(value, true) + "\n"); AssetDatabase.ImportAsset(path);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/'); EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
