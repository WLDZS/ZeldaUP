using System;
using System.IO;
using System.Linq;
using TMPro;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Zelda.WalkTest.Editor
{
    public static class LinkWalkSceneSetup
    {
        public const string Root = "Assets/WalkTest";
        public const string ScenePath = Root + "/Scenes/LinkWalkTest.unity";
        public const string TuningPath = Root + "/Settings/LinkWalkTuning.asset";
        public const string ControllerPath = LinkAssetPaths.Controller;
        private static Material grass, stone, darkStone;

        [MenuItem("Tools/Link/Open walking test scene")]
        public static void Open()
        {
            if (!File.Exists(ScenePath)) { Create(); return; }
            BackupDirtyScenes();
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        [MenuItem("Tools/Link/Rebuild walking test scene")]
        public static void Create()
        {
            foreach (string folder in new[] { "Scenes", "Settings", "Prefabs", "Materials", "Validation" })
                Directory.CreateDirectory(Root + "/" + folder);
            Directory.CreateDirectory(LinkAssetPaths.Controllers);
            AssetDatabase.Refresh();
            BackupDirtyScenes();
            var previous = Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt).ToArray();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            foreach (var old in previous) EditorSceneManager.CloseScene(old, true);

            var profile = AssetDatabase.LoadAssetAtPath<LinkWalkTuning>(TuningPath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<LinkWalkTuning>();
                AssetDatabase.CreateAsset(profile, TuningPath);
            }
            var controller = ConfigureController(profile);
            grass = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/CheckerGrid.mat")
                ?? Material("Ground", new Color(0.68f, 0.7f, 0.73f));
            stone = Material("WarmStone", new Color(0.58f, 0.62f, 0.68f));
            darkStone = Material("DarkStone", new Color(0.32f, 0.36f, 0.42f));
            var environment = new GameObject("Environment");
            Cube("TestGround", environment.transform, new Vector3(0, -0.188f, 0), new Vector3(36, 0.4f, 36), grass);
            for (int z = -10; z <= 12; z++)
            {
                if (z % 2 == 0) WorldLabel(z + " m", new Vector3(-2.15f, 0.045f, z), environment.transform, 0.45f);
            }
            Ramp(environment.transform, new Vector3(6, 0, 2), 3, 5, 1.2f);
            Cube("RampLanding", environment.transform, new Vector3(6, 0.6f, 8.5f), new Vector3(3, 1.2f, 3), stone);
            WorldLabel("SLOPE", new Vector3(6, 0.04f, 0.9f), environment.transform, 0.7f);
            for (int i = 0; i < 5; i++)
                Cube("Step_" + (i + 1), environment.transform, new Vector3(-6, 0.075f * (i + 1), 2 + i * 0.65f),
                    new Vector3(3, 0.15f * (i + 1), 0.65f), stone);
            Cube("StairLanding", environment.transform, new Vector3(-6, 0.375f, 5.85f), new Vector3(3, 0.75f, 1.8f), stone);
            WorldLabel("STEPS / 15 cm", new Vector3(-6, 0.04f, 0.8f), environment.transform, 0.6f);
            for (int i = 0; i < 3; i++)
                Cube("CameraObstacle_" + i, environment.transform, new Vector3(5 + i * 2.1f, 1.1f, -5), new Vector3(0.7f, 2.2f, 0.7f), stone);
            Cube("CollisionWall", environment.transform, new Vector3(-6, 0.8f, -4), new Vector3(4, 1.6f, 0.5f), darkStone);
            WorldLabel("COLLISION", new Vector3(-6, 0.04f, -5.2f), environment.transform, 0.65f);
            foreach (float x in new[] { -17.7f, 17.7f })
                Cube("Boundary", environment.transform, new Vector3(x, 0.25f, 0), new Vector3(0.4f, 0.5f, 36), darkStone);
            foreach (float z in new[] { -17.7f, 17.7f })
                Cube("Boundary", environment.transform, new Vector3(0, 0.25f, z), new Vector3(36, 0.5f, 0.4f), darkStone);
            SetupLighting();

            var player = new GameObject("Link_Player");
            player.tag = "Player";
            player.transform.position = new Vector3(0, 0.06f, -7);
            var capsule = player.AddComponent<CharacterController>();
            capsule.height = 1.8f;
            capsule.radius = 0.26f;
            capsule.center = new Vector3(0, 0.9f, 0);
            capsule.skinWidth = 0.025f;
            capsule.minMoveDistance = 0;
            capsule.stepOffset = profile.stepHeight;
            capsule.slopeLimit = profile.slopeLimit;
            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(LinkAssetPaths.Prefab), scene);
            model.name = "LinkVisual";
            model.transform.SetParent(player.transform, false);
            var animator = model.GetComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var target = new GameObject("CameraTarget").transform;
            target.SetParent(player.transform, false);
            target.localPosition = new Vector3(0, 1.35f, 0);
            target.localRotation = Quaternion.Euler(profile.initialPitch, 0, 0);
            var motor = player.AddComponent<LinkWalkMotor>();
            var presentation = player.AddComponent<LinkPlayerAnimation>();
            presentation.Configure(model.transform, animator);
            var actor = player.AddComponent<LinkPlayer>();
            actor.Configure(profile, motor, presentation, target);
            foreach (Transform t in player.GetComponentsInChildren<Transform>()) t.gameObject.layer = 2;
            PrefabUtility.SaveAsPrefabAssetAndConnect(player, Root + "/Prefabs/Link_Player.prefab", InteractionMode.AutomatedAction);

            var main = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            main.tag = "MainCamera";
            var camera = main.GetComponent<Camera>();
            camera.nearClipPlane = 0.08f;
            camera.farClipPlane = 120f;
            camera.fieldOfView = profile.cameraFieldOfView;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
            var brain = main.AddComponent<CinemachineBrain>();
            brain.UpdateMethod = CinemachineBrain.UpdateMethods.LateUpdate;
            brain.BlendUpdateMethod = CinemachineBrain.BrainUpdateMethods.LateUpdate;
            brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, 0.2f);
            var cameraObject = new GameObject("Cinemachine Follow Camera");
            var cm = cameraObject.AddComponent<CinemachineCamera>();
            cm.Follow = target;
            cm.Lens.FieldOfView = profile.cameraFieldOfView;
            cm.Lens.NearClipPlane = 0.08f;
            cm.Lens.FarClipPlane = 120f;
            var follow = cameraObject.AddComponent<CinemachineThirdPersonFollow>();
            follow.Damping = profile.cameraDamping;
            follow.CameraDistance = profile.cameraDistance;
            follow.ShoulderOffset = Vector3.zero;
            follow.VerticalArmLength = 0.15f;
            follow.CameraSide = 0.5f;
            follow.AvoidObstacles.Enabled = true;
            follow.AvoidObstacles.CollisionFilter = 1;
            follow.AvoidObstacles.IgnoreTag = "Player";
            follow.AvoidObstacles.CameraRadius = 0.18f;
            follow.AvoidObstacles.DampingIntoCollision = 0;
            follow.AvoidObstacles.DampingFromCollision = 0.25f;
            var cameraInput = cameraObject.AddComponent<LinkWalkCameraInput>();
            cameraInput.tuning = profile;
            cameraInput.player = actor;
            cameraInput.orbitTarget = target;
            cameraInput.follow = follow;
            main.transform.SetPositionAndRotation(target.position - target.forward * profile.cameraDistance, target.rotation);
            SetupHud(motor);
            new GameObject("Walk Test Session", typeof(LinkWalkSession));
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            if (File.Exists(Root + "/Textures/KenneyPrototype/CheckerGrid.png")) ApplyPrototypeGrid();
            AssetDatabase.SaveAssets();
            Selection.activeObject = player;
            if (SceneView.lastActiveSceneView != null)
                SceneView.lastActiveSceneView.LookAt(player.transform.position + Vector3.up, Quaternion.Euler(25, 0, 0), 9);
            Debug.Log("Walk test scene created: " + ScenePath);
        }

        private static AnimatorController ConfigureController(LinkWalkTuning profile)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath)
                ?? AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            if (!controller.parameters.Any(p => p.name == "IsMoving")) controller.AddParameter("IsMoving", AnimatorControllerParameterType.Bool);
            if (!controller.parameters.Any(p => p.name == "Speed")) controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            if (!controller.parameters.Any(p => p.name == "PlaybackRate")) controller.AddParameter("PlaybackRate", AnimatorControllerParameterType.Float);
            if (!controller.parameters.Any(p => p.name == "Turn")) controller.AddParameter("Turn", AnimatorControllerParameterType.Float);
            var machine = controller.layers[0].stateMachine;
            var idle = machine.states.Select(s => s.state).FirstOrDefault(s => s.name == "Idle") ?? machine.AddState("Idle", new Vector3(240, 80));
            var walk = machine.states.Select(s => s.state).FirstOrDefault(s => s.name == "Walk") ?? machine.AddState("Walk", new Vector3(480, 80));
            idle.motion = AssetDatabase.LoadAssetAtPath<AnimationClip>(LinkAssetPaths.Clips + "/Idle.anim");
            string treePath = LinkAssetPaths.Controllers + "/WalkRunBlend.asset";
            var tree = AssetDatabase.LoadAssetAtPath<BlendTree>(treePath);
            if (tree == null) { tree = new BlendTree { name = "Walk / Run" }; AssetDatabase.CreateAsset(tree, treePath); }
            tree.blendType = BlendTreeType.Simple1D;
            tree.blendParameter = "Speed";
            tree.useAutomaticThresholds = false;
            tree.children = new[] {
                new ChildMotion { motion = TurningTree("Walk"), threshold = profile.walkSpeed, timeScale = 1f },
                new ChildMotion { motion = TurningTree("Run"), threshold = profile.runSpeed, timeScale = 1f }
            };
            walk.motion = tree;
            walk.speedParameter = "PlaybackRate";
            walk.speedParameterActive = true;
            machine.defaultState = idle;
            Transition(idle, walk, true, profile.startBlendSeconds);
            Transition(walk, idle, false, profile.stopBlendSeconds);
            EditorUtility.SetDirty(tree);
            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static Motion TurningTree(string gait)
        {
            const string clips = LinkAssetPaths.Clips + "/";
            var straight = AssetDatabase.LoadAssetAtPath<AnimationClip>(clips + gait + ".anim");
            var left = AssetDatabase.LoadAssetAtPath<AnimationClip>(clips + gait + "TurnLeft.anim");
            var right = AssetDatabase.LoadAssetAtPath<AnimationClip>(clips + gait + "TurnRight.anim");
            string path = LinkAssetPaths.Controllers + "/" + gait + "TurningBlend.asset";
            var tree = AssetDatabase.LoadAssetAtPath<BlendTree>(path);
            if (tree == null) { tree = new BlendTree { name = gait + " / Turning" }; AssetDatabase.CreateAsset(tree, path); }
            tree.blendType = BlendTreeType.Simple1D;
            tree.blendParameter = "Turn";
            tree.useAutomaticThresholds = false;
            tree.children = new[] {
                new ChildMotion { motion = right, threshold = -1f, timeScale = 1f },
                new ChildMotion { motion = straight, threshold = 0f, timeScale = 1f },
                new ChildMotion { motion = left, threshold = 1f, timeScale = 1f }
            };
            EditorUtility.SetDirty(tree);
            return tree;
        }

        [MenuItem("Tools/Link/Apply movement tuning")]
        public static void ApplyMovementTuning()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Stop Play mode before applying Animator tuning.");
            var profile = AssetDatabase.LoadAssetAtPath<LinkWalkTuning>(TuningPath);
            if (profile == null) throw new InvalidOperationException("Walk profile was not found");
            ConfigureController(profile);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            Selection.activeObject = profile;
            Debug.Log("Movement tuning applied: Animator speed thresholds and start/stop transitions updated.", profile);
        }

        [MenuItem("Tools/Link/Apply movement tuning", true)]
        private static bool CanApplyMovementTuning() => !EditorApplication.isPlayingOrWillChangePlaymode;

        [MenuItem("Tools/Link/Refresh walk and run controls")]
        public static void RefreshWalkRunControls()
        {
            var profile = AssetDatabase.LoadAssetAtPath<LinkWalkTuning>(TuningPath);
            if (profile == null) throw new InvalidOperationException("Walk profile was not found");
            ConfigureController(profile);
            var scene = SceneManager.GetActiveScene();
            if (scene.path == ScenePath)
            {
                var keys = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<TextMeshProUGUI>(true))
                    .FirstOrDefault(t => t.name == "Keys");
                if (keys != null) keys.text = ControlsText;
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
        }

        public const string ControlsText = "WASD   Walk     SHIFT   Run\nLEFT STICK   Analog walk / run\nR   Reset     CLICK / RMB   Look\nESC   Release     WHEEL   Zoom";

        private static void Transition(AnimatorState from, AnimatorState to, bool moving, float duration)
        {
            var t = from.transitions.FirstOrDefault(x => x.destinationState == to) ?? from.AddTransition(to);
            t.hasExitTime = false;
            t.hasFixedDuration = true;
            t.duration = duration;
            t.conditions = new[] { new AnimatorCondition { mode = moving ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, parameter = "IsMoving" } };
        }

        private static Material Material(string name, Color color)
        {
            string path = Root + "/Materials/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", 0.08f);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static GameObject Cube(string name, Transform parent, Vector3 position, Vector3 scale, Material material, bool collider = true)
            => Primitive(name, PrimitiveType.Cube, parent, position, scale, material, collider);

        private static GameObject Primitive(string name, PrimitiveType type, Transform parent, Vector3 position, Vector3 scale, Material material, bool collider)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent);
            go.transform.position = position;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = material;
            if (!collider) UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        private static void Ramp(Transform parent, Vector3 position, float width, float length, float height)
        {
            string path = Root + "/Materials/RampMesh.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                mesh = new Mesh { name = "WalkTestRamp" };
                float x = width / 2;
                mesh.vertices = new[] { new Vector3(-x, 0, 0), new Vector3(x, 0, 0), new Vector3(-x, height, length), new Vector3(x, height, length), new Vector3(-x, 0, length), new Vector3(x, 0, length) };
                mesh.triangles = new[] { 0, 2, 1, 1, 2, 3, 0, 4, 2, 1, 3, 5, 2, 4, 3, 3, 4, 5, 0, 1, 4, 1, 5, 4 };
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                AssetDatabase.CreateAsset(mesh, path);
            }
            var go = new GameObject("GentleRamp", typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider));
            go.transform.SetParent(parent);
            go.transform.position = position;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = stone;
            go.GetComponent<MeshCollider>().sharedMesh = mesh;
        }

        private static void WorldLabel(string text, Vector3 position, Transform parent, float width)
        {
            var go = new GameObject(text, typeof(TextMeshPro));
            go.transform.SetParent(parent);
            go.transform.position = position;
            go.transform.rotation = Quaternion.Euler(90, 0, 0);
            var label = go.GetComponent<TextMeshPro>();
            label.font = TMP_Settings.defaultFontAsset;
            label.text = text;
            label.fontSize = 4;
            label.alignment = TextAlignmentOptions.Center;
            label.color = new Color(0.16f, 0.23f, 0.18f);
            label.rectTransform.sizeDelta = new Vector2(width * 4, 1);
        }

        private static void SetupLighting()
        {
            var sun = new GameObject("Sun", typeof(Light)).GetComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1, 0.98f, 0.95f);
            sun.intensity = 1.3f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(48, -32, 0);
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.70f, 0.75f, 0.82f);
            RenderSettings.ambientEquatorColor = new Color(0.55f, 0.58f, 0.62f);
            RenderSettings.ambientGroundColor = new Color(0.28f, 0.30f, 0.32f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.56f, 0.62f, 0.69f);
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 25;
            RenderSettings.fogEndDistance = 80;
            RenderSettings.skybox = null;
        }

        [MenuItem("Tools/Link/Apply checker grid appearance")]
        public static void ApplyPrototypeGrid()
        {
            if (SceneManager.GetActiveScene().path != ScenePath)
                throw new InvalidOperationException("Open the walk test scene before applying its appearance");
            var scene = SceneManager.GetActiveScene();
            var transforms = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToArray();
            foreach (var t in transforms.Where(t => t.name.StartsWith("Tree") || t.name == "DistantHill"
                || t.name == "WalkingLane" || t.name.StartsWith("LaneBorder") || t.name.StartsWith("Meter_")))
                if (t != null) UnityEngine.Object.DestroyImmediate(t.gameObject);
            var floor = transforms.First(t => t != null && (t.name == "Meadow" || t.name == "TestGround")).gameObject;
            floor.name = "TestGround";
            floor.transform.position = new Vector3(0, -0.188f, 0);
            const string texturePath = Root + "/Textures/KenneyPrototype/CheckerGrid.png";
            AssetDatabase.ImportAsset(texturePath, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(texturePath);
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.mipmapEnabled = true;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 8;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            string path = Root + "/Materials/CheckerGrid.mat";
            var grid = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (grid == null)
            {
                grid = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "CheckerGrid" };
                AssetDatabase.CreateAsset(grid, path);
            }
            grid.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath));
            grid.SetColor("_BaseColor", new Color(0.85f, 0.85f, 0.85f));
            grid.SetFloat("_Smoothness", 0.05f);
            grid.SetTextureScale("_BaseMap", new Vector2(floor.transform.lossyScale.x / 2, floor.transform.lossyScale.z / 2));
            floor.GetComponent<Renderer>().sharedMaterial = grid;
            EditorUtility.SetDirty(grid);
            var warm = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/WarmStone.mat");
            var dark = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/DarkStone.mat");
            if (warm != null) { warm.SetColor("_BaseColor", new Color(0.58f, 0.62f, 0.68f)); EditorUtility.SetDirty(warm); }
            if (dark != null) { dark.SetColor("_BaseColor", new Color(0.32f, 0.36f, 0.42f)); EditorUtility.SetDirty(dark); }
            foreach (var label in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<TextMeshPro>()))
                label.color = new Color(0.18f, 0.21f, 0.25f);
            RenderSettings.skybox = null;
            RenderSettings.ambientSkyColor = new Color(0.70f, 0.75f, 0.82f);
            RenderSettings.ambientEquatorColor = new Color(0.55f, 0.58f, 0.62f);
            RenderSettings.ambientGroundColor = new Color(0.28f, 0.30f, 0.32f);
            RenderSettings.fogColor = new Color(0.56f, 0.62f, 0.69f);
            if (RenderSettings.sun != null) { RenderSettings.sun.color = new Color(1, 0.98f, 0.95f); RenderSettings.sun.intensity = 1.3f; }
            var camera = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Camera>()).First();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = RenderSettings.fogColor;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
        }

        private static void SetupHud(LinkWalkMotor motor)
        {
            var root = new GameObject("Walk Test HUD", typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler), typeof(UnityEngine.UI.GraphicRaycaster));
            root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = root.GetComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 900);
            scaler.matchWidthOrHeight = 0.5f;
            var panel = new GameObject("Controls", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            panel.transform.SetParent(root.transform, false);
            var rect = panel.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(24, -24);
            rect.sizeDelta = new Vector2(380, 232);
            var background = panel.GetComponent<UnityEngine.UI.Image>();
            background.color = new Color(0.07f, 0.12f, 0.10f, 0.88f);
            background.raycastTarget = false;
            HudText("Title", "LINK / WALK TEST", panel.transform, 20, 16, 340, 35, 26, new Color(0.77f, 0.91f, 0.65f));
            var telemetry = HudText("Telemetry", "0.00 m/s  |  UNCAPPED", panel.transform, 20, 58, 340, 52, 19, Color.white);
            HudText("Keys", ControlsText, panel.transform, 20, 122, 340, 98, 16, new Color(0.8f, 0.85f, 0.81f));
            var hud = root.AddComponent<LinkWalkHud>();
            hud.player = motor;
            hud.telemetry = telemetry;
        }

        private static TMP_Text HudText(string name, string text, Transform parent, float x, float y, float width, float height, float size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
            var label = go.GetComponent<TextMeshProUGUI>();
            label.font = TMP_Settings.defaultFontAsset;
            label.text = text;
            label.fontSize = size;
            label.color = color;
            label.raycastTarget = false;
            return label;
        }

        private static void BackupDirtyScenes()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (!scene.isDirty || scene.rootCount == 0) continue;
                string folder = Root + "/Backups";
                Directory.CreateDirectory(folder);
                string path = folder + "/" + (string.IsNullOrEmpty(scene.name) ? "Untitled" : scene.name) + "_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss") + ".unity";
                EditorSceneManager.SaveScene(scene, path, true);
                Debug.Log("Preserved unsaved scene in " + path);
            }
        }
    }
}
