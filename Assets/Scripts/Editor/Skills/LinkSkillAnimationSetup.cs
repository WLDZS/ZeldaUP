using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Zelda.Editor.Skills
{
    /// <summary>为 Link 配置单手剑动画、上身层和项目使用的收刀挂点；可重复执行。</summary>
    public static class LinkSkillAnimationSetup
    {
        private const string AnimationSetPath = "Assets/GameAsset/Characters/Link/Animations/LinkAnimationSet.asset";
        private const string ControllerPath = "Assets/GameAsset/Characters/Link/Animations/Controller/Link_Locomotion.controller";
        private const string MaskPath = "Assets/GameAsset/Characters/Link/Animations/Controller/Link_WeaponUpper.mask";
        private const string Spine1MaskPath = "Assets/GameAsset/Characters/Link/Animations/Controller/Link_WeaponSpine1.mask";
        private const string Spine2MaskPath = "Assets/GameAsset/Characters/Link/Animations/Controller/Link_WeaponSpine2.mask";
        private const string PlayerPrefabPath = "Assets/GameAsset/Characters/Link/Prefabs/LinkPlayer.prefab";
        private const string SwordPrefabPath = "Assets/GameAsset/Weapons/MasterSword/Prefabs/MasterSwordIntensify.prefab";
        private const string SheathPrefabPath = "Assets/GameAsset/Weapons/MasterSword/Prefabs/MasterSwordSheath.prefab";
        private const string AttackFolder = "Assets/GameAsset/Characters/Link/Animations/Clips/Attack/MasterSword";
        private const string SwordFolder = "Assets/GameAsset/Characters/Link/Animations/Clips/OneHandSword";
        private const string SkillActive = "IsSkillPlaying";
        private const string SkillResumeMoving = "SkillResumeMoving";
        private const string WeaponDrawn = "WeaponDrawn";
        private const string IsMoving = "IsMoving";
        private const string UpperLayer = "WeaponUpper";
        private const string Spine1Layer = "WeaponSpine1";
        private const string Spine2Layer = "WeaponSpine2";
        private const string WeaponMoveAmount = "WeaponMoveAmount";
        private const string SheathSocketName = "SwordSheathSocket";

        private readonly struct ClipSpec
        {
            public readonly string Key;
            public readonly AnimationClip Clip;
            public readonly int Layer;
            public readonly float End;

            public ClipSpec(string key, AnimationClip clip, int layer, float end = 1f)
            { Key = key; Clip = clip; Layer = layer; End = end; }
        }

        [MenuItem("Tools/Zelda/配置 Link 单手剑表现")]
        public static void Configure()
        {
            var settings = Required<CharacterAnimSet>(AnimationSetPath);
            var controller = Required<AnimatorController>(ControllerPath);
            var playerPrefab = Required<GameObject>(PlayerPrefabPath);
            var sword = Required<GameObject>(SwordPrefabPath);
            var sheath = Required<GameObject>(SheathPrefabPath);
            var naturalDraw = Required<AnimationClip>($"{SwordFolder}/Equip/Equip_Sword_On_Natural.anim");
            var runDraw = Required<AnimationClip>($"{SwordFolder}/Equip/Equip_Sword_On_Run.anim");
            var runSheath = Required<AnimationClip>($"{SwordFolder}/Equip/Equip_Sword_Off_Run.anim");
            var dashAttack = Required<AnimationClip>($"{SwordFolder}/Attack/Dash/Sword_Attack_Dash.anim");
            var holdIdle = Required<AnimationClip>($"{SwordFolder}/ReferencePose/A_Pose_Sword_Wait.anim");
            var holdRun = Required<AnimationClip>($"{SwordFolder}/MoveUpper/Sword_Move_Run_Upper.anim");
            var specs = new List<ClipSpec>();
            for (int i = 0; i < 4; i++)
                specs.Add(new ClipSpec($"sword_attack_{i + 1:00}", Required<AnimationClip>($"{AttackFolder}/Attack{i + 1:00}.anim"), 0));
            specs.Add(new ClipSpec("sword_draw", naturalDraw, 0));
            specs.Add(new ClipSpec("sword_draw_run", runDraw, 1, 12f / 32f));
            specs.Add(new ClipSpec("sword_sheath_run", runSheath, 1, 13f / 24f));
            specs.Add(new ClipSpec("sword_attack_run", dashAttack, 0));
            if (settings.BaseController != controller)
                throw new InvalidOperationException("Link 动画配置的基础控制器不是预期的 Link_Locomotion。");
            if (controller.layers.Length == 0 || controller.layers[0].stateMachine.defaultState == null)
                throw new InvalidOperationException("Link 动画控制器缺少基础层或默认状态。");
            ValidateLayers(controller);
            CheckParameter(controller, SkillActive, AnimatorControllerParameterType.Bool, required: false);
            CheckParameter(controller, SkillResumeMoving, AnimatorControllerParameterType.Bool, required: false);
            CheckParameter(controller, "IsGrounded", AnimatorControllerParameterType.Bool, required: true);
            CheckParameter(controller, "VerticalSpeed", AnimatorControllerParameterType.Float, required: true);
            foreach (ClipSpec spec in specs)
                CheckParameter(controller, "SkillTime_" + spec.Key, AnimatorControllerParameterType.Float, required: false);
            CheckParameter(controller, WeaponDrawn, AnimatorControllerParameterType.Bool, required: false);
            CheckParameter(controller, WeaponMoveAmount, AnimatorControllerParameterType.Float, required: false);
            CheckParameter(controller, IsMoving, AnimatorControllerParameterType.Bool, required: true);
            CheckParameter(controller, "PlaybackRate", AnimatorControllerParameterType.Float, required: true);
            var result = new Dictionary<string, CharacterAnimSet.SkillAnimationBinding>(StringComparer.Ordinal);
            foreach (var binding in settings.SkillAnimations ?? Array.Empty<CharacterAnimSet.SkillAnimationBinding>())
            {
                if (string.IsNullOrWhiteSpace(binding.Key)) throw new InvalidOperationException("已有技能动画绑定存在空 Key，请先修正。");
                result.Add(binding.Key, binding);
            }

            GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            try
            {
                var view = root.GetComponent<PlayerAnimView>();
                var animator = root.GetComponentInChildren<Animator>(true);
                if (view == null || animator == null) throw new InvalidOperationException("LinkPlayer 必须包含 PlayerAnimView 和 Animator。");
                Transform spine = animator.transform.Find("Link_Rig/Root/Skl_Root/Spine_1/Spine_2");
                Transform hand = FindUnique(animator.transform, "Weapon_R");
                Transform arm = FindUnique(animator.transform, "Clavicle_R");
                if (spine == null || hand == null || arm == null)
                    throw new InvalidOperationException("LinkPlayer 缺少 Spine_2、Clavicle_R 或 Weapon_R 骨骼。");
                var serializedView = new SerializedObject(view);
                if (serializedView.FindProperty("visualRoot").objectReferenceValue == null
                    || serializedView.FindProperty("leftToe").objectReferenceValue == null
                    || serializedView.FindProperty("rightToe").objectReferenceValue == null)
                    throw new InvalidOperationException("LinkPlayer 缺少已有动画节点绑定，无法配置单手剑动画。");

                Transform weapon = FindInstance(root.transform, sword);
                Transform sheathInstance = FindInstance(root.transform, sheath);
                Transform socket = spine.Find(SheathSocketName);
                if (socket == null)
                {
                    // 首帧握持位置仅作为本项目初值；原版剑鞘挂点尚未被证实。
                    Matrix4x4 pose = SampleSheathPose(playerPrefab, root.scene, naturalDraw);
                    socket = new GameObject(SheathSocketName).transform;
                    socket.SetParent(spine, false);
                    socket.localPosition = pose.GetColumn(3);
                    socket.localRotation = pose.rotation;
                    socket.localScale = pose.lossyScale;
                }
                var mask = ConfigureMask(animator.transform, socket, weapon, sheathInstance, MaskPath, "Link_WeaponUpper",
                    item => item == arm || item.IsChildOf(arm));
                var spine1Mask = ConfigureMask(animator.transform, socket, weapon, sheathInstance, Spine1MaskPath, "Link_WeaponSpine1",
                    item => item == spine.parent);
                var spine2Mask = ConfigureMask(animator.transform, socket, weapon, sheathInstance, Spine2MaskPath, "Link_WeaponSpine2",
                    item => item == spine);
                var machine = controller.layers[0].stateMachine;
                Undo.RecordObject(controller, "配置 Link 单手剑控制器");
                Undo.RecordObject(settings, "配置 Link 单手剑动画");
                Undo.RecordObject(machine, "配置 Link 单手剑状态");
                // 提取的 FadeFrame/FadeIn 映射到 Unity 秒数；并非原版唯一淡出时间的断言。
                settings.SkillExitBlendTime = 4f / 30f;
                settings.WeaponWaitBlendTime = 8f / 30f;
                settings.WeaponMoveBlendTime = 3f / 30f;
                EnsureParameter(controller, SkillActive, AnimatorControllerParameterType.Bool);
                EnsureParameter(controller, SkillResumeMoving, AnimatorControllerParameterType.Bool);
                EnsureParameter(controller, WeaponDrawn, AnimatorControllerParameterType.Bool);
                EnsureParameter(controller, WeaponMoveAmount, AnimatorControllerParameterType.Float);
                AnimatorControllerLayer upper = EnsureUpperLayer(controller, mask);
                EnsureSpineLayer(controller, Spine1Layer, 2, spine1Mask, 0.125f);
                EnsureSpineLayer(controller, Spine2Layer, 3, spine2Mask, 0.25f);
                AnimatorStateMachine upperMachine = upper.stateMachine;
                if (upperMachine.anyStateTransitions.Length != 0)
                    throw new InvalidOperationException("WeaponUpper 不能有 Any State 过渡，请先检查控制器。");
                ConfigureUpperStates(controller, upperMachine, holdIdle, holdRun, settings);

                AnimatorState walk = RequiredState(machine, "Walk");
                AnimatorState idle = RequiredState(machine, "Idle");
                AnimatorState jumpFall = RequiredState(machine, "JumpFallStart");
                AnimatorState fall = RequiredState(machine, "FallStart");

                foreach (ClipSpec spec in specs)
                {
                    AnimatorStateMachine stateMachine = spec.Layer == 0 ? machine : upperMachine;
                    string stateName = "Skill_" + spec.Key;
                    AnimatorState state = GetOrAddState(stateMachine, stateName, new Vector3(280 + specs.IndexOf(spec) * 210, 520, 0));
                    Undo.RecordObject(state, "配置 Link 技能状态");
                    state.motion = spec.Clip;
                    state.speed = 0f;
                    state.speedParameterActive = false;
                    string timeParameter = "SkillTime_" + spec.Key;
                    EnsureParameter(controller, timeParameter, AnimatorControllerParameterType.Float);
                    state.timeParameter = timeParameter;
                    state.timeParameterActive = true;
                    if (spec.Layer == 0)
                    {
                        ConfigureSkillExits(state, machine.defaultState, walk, idle, jumpFall, fall, settings.SkillExitBlendTime);
                    }
                    else if (state.transitions.Length != 0)
                        throw new InvalidOperationException($"上层技能状态 {stateName} 不应包含自动转换，请先检查控制器。");
                    EditorUtility.SetDirty(state);
                    result[spec.Key] = new CharacterAnimSet.SkillAnimationBinding
                    {
                        Key = spec.Key, State = controller.layers[spec.Layer].name + "." + stateName,
                        Clip = spec.Clip, Layer = spec.Layer, ClipEndNormalized = spec.End
                    };
                }
                foreach (AnimatorStateTransition transition in machine.anyStateTransitions)
                    if (transition.conditions.Any(condition => condition.parameter == "Jump")
                        && !transition.conditions.Any(condition => condition.parameter == SkillActive))
                    {
                        transition.AddCondition(AnimatorConditionMode.IfNot, 0f, SkillActive);
                        EditorUtility.SetDirty(transition);
                    }
                EditorUtility.SetDirty(controller);
                EditorUtility.SetDirty(machine);
                EditorUtility.SetDirty(upperMachine);
                AssetDatabase.SaveAssetIfDirty(mask);
                AssetDatabase.SaveAssetIfDirty(spine1Mask);
                AssetDatabase.SaveAssetIfDirty(spine2Mask);
                AssetDatabase.SaveAssetIfDirty(controller);
                settings.SkillAnimations = result.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => pair.Value).ToArray();
                CharacterAnimSetEditor.SynchronizeClips(settings);
                settings.Validate();

                if (weapon == null) weapon = ((GameObject)PrefabUtility.InstantiatePrefab(sword, root.scene)).transform;
                if (sheathInstance == null) sheathInstance = ((GameObject)PrefabUtility.InstantiatePrefab(sheath, root.scene)).transform;
                PlaceAtSocket(weapon, socket);
                PlaceAtSocket(sheathInstance, socket);
                serializedView.FindProperty("animator").objectReferenceValue = animator;
                serializedView.FindProperty("animationSet").objectReferenceValue = settings;
                serializedView.FindProperty("weapon").objectReferenceValue = weapon;
                serializedView.FindProperty("handSocket").objectReferenceValue = hand;
                serializedView.FindProperty("sheathSocket").objectReferenceValue = socket;
                serializedView.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(settings);
                PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
                AssetDatabase.SaveAssetIfDirty(settings);
                Debug.Log($"收刀挂点为项目适配：位置 {socket.localPosition}，旋转 {socket.localRotation.eulerAngles}，缩放 {socket.localScale}。", settings);
                Debug.Log("已配置 Link 单手剑动画、上身层及项目自定收刀挂点。", settings);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static AvatarMask ConfigureMask(Transform animatorRoot, Transform socket, Transform weapon, Transform sheath,
            string path, string name, Func<Transform, bool> isActive)
        {
            AvatarMask mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(path);
            if (mask == null)
            {
                mask = new AvatarMask { name = name };
                AssetDatabase.CreateAsset(mask, path);
            }
            else Undo.RecordObject(mask, "配置 Link 持剑上身遮罩");
            var transforms = animatorRoot.GetComponentsInChildren<Transform>(true).Where(value =>
                !IsWithin(value, socket) && !IsWithin(value, weapon) && !IsWithin(value, sheath)).ToArray();
            for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
                mask.SetHumanoidBodyPartActive((AvatarMaskBodyPart)i, false);
            mask.transformCount = transforms.Length;
            for (int i = 0; i < transforms.Length; i++)
            {
                Transform item = transforms[i];
                mask.SetTransformPath(i, AnimationUtility.CalculateTransformPath(item, animatorRoot));
                mask.SetTransformActive(i, isActive(item));
            }
            EditorUtility.SetDirty(mask);
            return mask;
        }

        private static bool IsWithin(Transform candidate, Transform root) => root != null && (candidate == root || candidate.IsChildOf(root));

        private static void ValidateLayers(AnimatorController controller)
        {
            var layers = controller.layers;
            string[] expected = { layers[0].name, UpperLayer, Spine1Layer, Spine2Layer };
            if (layers.Length > expected.Length)
                throw new InvalidOperationException("控制器包含额外动画层，请先检查后再配置持剑层。");
            for (int i = 1; i < layers.Length; i++)
                if (layers[i].name != expected[i] || (i == 1 && layers[i].syncedLayerIndex >= 0)
                    || (i > 1 && layers[i].syncedLayerIndex != 1))
                    throw new InvalidOperationException("持剑上身层及脊柱同步层的顺序或来源不符合配置约定。");
        }

        private static AnimatorControllerLayer EnsureUpperLayer(AnimatorController controller, AvatarMask mask)
        {
            int index = Array.FindIndex(controller.layers, layer => layer.name == UpperLayer);
            if (index < 0) { controller.AddLayer(UpperLayer); index = 1; }
            AnimatorControllerLayer[] layers = controller.layers;
            layers[index].avatarMask = mask;
            layers[index].defaultWeight = 1f;
            layers[index].blendingMode = AnimatorLayerBlendingMode.Override;
            controller.layers = layers;
            return controller.layers[index];
        }

        private static void EnsureSpineLayer(AnimatorController controller, string name, int expectedIndex, AvatarMask mask, float weight)
        {
            int index = Array.FindIndex(controller.layers, layer => layer.name == name);
            if (index < 0) { controller.AddLayer(name); index = controller.layers.Length - 1; }
            if (index != expectedIndex) throw new InvalidOperationException("脊柱同步层位置错误：" + name);
            AnimatorControllerLayer[] layers = controller.layers;
            layers[index].syncedLayerIndex = 1;
            layers[index].syncedLayerAffectsTiming = false;
            layers[index].avatarMask = mask;
            layers[index].defaultWeight = weight;
            layers[index].blendingMode = AnimatorLayerBlendingMode.Override;
            controller.layers = layers;
        }

        private static void ConfigureUpperStates(AnimatorController controller, AnimatorStateMachine machine, AnimationClip idleClip, AnimationClip runClip, CharacterAnimSet settings)
        {
            Undo.RecordObject(machine, "配置单手剑上身层");
            AnimatorState empty = GetOrAddState(machine, "Empty", new Vector3(180, 80, 0));
            AnimatorState idle = GetOrAddState(machine, "HoldIdle", new Vector3(450, 20, 0));
            AnimatorState run = GetOrAddState(machine, "HoldRun", new Vector3(450, 160, 0));
            machine.defaultState = empty;
            empty.motion = null;
            empty.writeDefaultValues = false;
            idle.motion = idleClip;
            idle.speed = 0f;
            idle.speedParameterActive = false;
            run.motion = ConfigureMoveBlend(controller, idleClip, runClip);
            run.speed = 1f;
            run.speedParameter = "PlaybackRate";
            run.speedParameterActive = true;
            ConfigureUpperTransition(empty, idle, settings.WeaponWaitBlendTime, (WeaponDrawn, true), (IsMoving, false));
            ConfigureUpperTransition(empty, run, settings.WeaponMoveBlendTime, (WeaponDrawn, true), (IsMoving, true));
            ConfigureUpperTransition(idle, empty, settings.WeaponWaitBlendTime, (WeaponDrawn, false));
            ConfigureUpperTransition(run, empty, settings.WeaponMoveBlendTime, (WeaponDrawn, false));
            ConfigureUpperTransition(idle, run, settings.WeaponMoveBlendTime, (WeaponDrawn, true), (IsMoving, true));
            ConfigureUpperTransition(run, idle, settings.WeaponWaitBlendTime, (WeaponDrawn, true), (IsMoving, false));
            EditorUtility.SetDirty(empty);
            EditorUtility.SetDirty(idle);
            EditorUtility.SetDirty(run);
            EditorUtility.SetDirty(machine);
        }

        private static BlendTree ConfigureMoveBlend(AnimatorController controller, AnimationClip idleClip, AnimationClip runClip)
        {
            const string name = "WeaponUpper_Move";
            BlendTree[] matches = AssetDatabase.LoadAllAssetsAtPath(ControllerPath).OfType<BlendTree>()
                .Where(value => value.name == name).ToArray();
            if (matches.Length > 1) throw new InvalidOperationException("控制器包含重复的持剑移动混合树。");
            BlendTree blend = matches.Length == 1 ? matches[0] : new BlendTree { name = name, hideFlags = HideFlags.HideInHierarchy };
            if (matches.Length == 0) AssetDatabase.AddObjectToAsset(blend, controller);
            else Undo.RecordObject(blend, "配置持剑移动混合树");
            blend.blendType = BlendTreeType.Simple1D;
            blend.blendParameter = WeaponMoveAmount;
            blend.useAutomaticThresholds = false;
            // 原版低/高分支区间分别为 0..0.99 和 0.5..1；重叠区间的插值公式尚未恢复。
            // Unity 以 0.5..1 混合，跑动子片段的 1.5 是已观察的 AS 倍率；PlaybackRate 是项目步幅适配。
            blend.children = new[]
            {
                // 此源片段所有曲线均为常量；保持姿势且避免 Unity 禁止的零速子片段。
                new ChildMotion { motion = idleClip, threshold = 0.5f, timeScale = 1f },
                new ChildMotion { motion = runClip, threshold = 1f, timeScale = 1.5f }
            };
            EditorUtility.SetDirty(blend);
            return blend;
        }

        private static void ConfigureUpperTransition(AnimatorState from, AnimatorState to, float duration, params (string Parameter, bool Value)[] conditions)
        {
            string name = "Zelda_" + from.name + "_" + to.name;
            AnimatorStateTransition transition = from.transitions.FirstOrDefault(value => value.name == name);
            if (transition == null) { transition = from.AddTransition(to); transition.name = name; }
            if (transition.destinationState != to) throw new InvalidOperationException("上身过渡名称与目标不一致：" + name);
            foreach (AnimatorCondition old in transition.conditions) transition.RemoveCondition(old);
            foreach (var condition in conditions)
                transition.AddCondition(condition.Value ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0f, condition.Parameter);
            ConfigureTransition(transition, duration);
            EditorUtility.SetDirty(transition);
        }

        private static void ConfigureTransition(AnimatorStateTransition transition, float duration)
        {
            transition.hasExitTime = false;
            transition.hasFixedDuration = true;
            transition.duration = duration;
            transition.canTransitionToSelf = false;
        }

        private static AnimatorState RequiredState(AnimatorStateMachine machine, string name)
        {
            AnimatorState[] matches = machine.states.Select(value => value.state).Where(value => value.name == name).ToArray();
            if (matches.Length != 1) throw new InvalidOperationException("控制器缺少唯一的动画状态：" + name);
            return matches[0];
        }

        private static void ConfigureSkillExits(AnimatorState state, AnimatorState oldDefault, AnimatorState walk,
            AnimatorState idle, AnimatorState jumpFall, AnimatorState fall, float duration)
        {
            string[] names = { "Zelda_SkillExit_Move", "Zelda_SkillExit_Idle", "Zelda_SkillExit_AirUp", "Zelda_SkillExit_Air" };
            foreach (AnimatorStateTransition transition in state.transitions)
            {
                if (names.Contains(transition.name)) continue;
                bool oldExit = string.IsNullOrEmpty(transition.name) && transition.destinationState == oldDefault
                    && transition.conditions.Length == 1 && transition.conditions[0].parameter == SkillActive
                    && transition.conditions[0].mode == AnimatorConditionMode.IfNot;
                if (oldExit) state.RemoveTransition(transition);
                else if (!transition.conditions.Any(condition => condition.parameter == SkillActive && condition.mode == AnimatorConditionMode.If))
                    throw new InvalidOperationException($"技能状态 {state.name} 有可能与退出路径冲突的自定义过渡，请先检查。 ");
            }
            ConfigureSkillExit(state, names[0], walk, duration, ("IsGrounded", AnimatorConditionMode.If, 0f), (SkillResumeMoving, AnimatorConditionMode.If, 0f));
            ConfigureSkillExit(state, names[1], idle, duration, ("IsGrounded", AnimatorConditionMode.If, 0f), (SkillResumeMoving, AnimatorConditionMode.IfNot, 0f));
            ConfigureSkillExit(state, names[2], jumpFall, duration, ("IsGrounded", AnimatorConditionMode.IfNot, 0f), ("VerticalSpeed", AnimatorConditionMode.Greater, 0f));
            // 上升分支优先；其余空中速度（包括零）走落下分支。
            ConfigureSkillExit(state, names[3], fall, duration, ("IsGrounded", AnimatorConditionMode.IfNot, 0f));
        }

        private static void ConfigureSkillExit(AnimatorState state, string name, AnimatorState destination, float duration,
            params (string Parameter, AnimatorConditionMode Mode, float Threshold)[] conditions)
        {
            AnimatorStateTransition[] matches = state.transitions.Where(value => value.name == name).ToArray();
            if (matches.Length > 1 || (matches.Length == 1 && matches[0].destinationState != destination))
                throw new InvalidOperationException("技能退出过渡名称重复或目标不一致：" + name);
            AnimatorStateTransition transition = matches.Length == 1 ? matches[0] : state.AddTransition(destination);
            transition.name = name;
            foreach (AnimatorCondition old in transition.conditions) transition.RemoveCondition(old);
            transition.AddCondition(AnimatorConditionMode.IfNot, 0f, SkillActive);
            foreach (var condition in conditions) transition.AddCondition(condition.Mode, condition.Threshold, condition.Parameter);
            ConfigureTransition(transition, duration);
            EditorUtility.SetDirty(transition);
        }

        private static AnimatorState GetOrAddState(AnimatorStateMachine machine, string name, Vector3 position)
        {
            AnimatorState[] matches = machine.states.Select(value => value.state).Where(value => value.name == name).ToArray();
            if (matches.Length > 1) throw new InvalidOperationException("控制器包含重复的动画状态：" + name);
            return matches.Length == 1 ? matches[0] : machine.AddState(name, position);
        }

        private static void CheckParameter(AnimatorController controller, string name, AnimatorControllerParameterType type, bool required)
        {
            AnimatorControllerParameter parameter = controller.parameters.FirstOrDefault(value => value.name == name);
            if ((parameter == null && required) || (parameter != null && parameter.type != type))
                throw new InvalidOperationException($"动画参数 {name} 缺失或类型不正确。");
        }

        private static void EnsureParameter(AnimatorController controller, string name, AnimatorControllerParameterType type)
        {
            if (!controller.parameters.Any(value => value.name == name)) controller.AddParameter(name, type);
        }

        private static Transform FindUnique(Transform root, string name)
        {
            Transform[] matches = root.GetComponentsInChildren<Transform>(true).Where(value => value.name == name).ToArray();
            return matches.Length == 1 ? matches[0] : null;
        }

        private static Transform FindInstance(Transform root, GameObject asset)
        {
            Transform[] matches = root.GetComponentsInChildren<Transform>(true)
                .Where(value => PrefabUtility.GetCorrespondingObjectFromSource(value.gameObject) == asset).ToArray();
            if (matches.Length > 1) throw new InvalidOperationException("预制体中存在重复武器对象：" + asset.name);
            return matches.Length == 0 ? null : matches[0];
        }

        private static Matrix4x4 SampleSheathPose(GameObject playerPrefab, UnityEngine.SceneManagement.Scene previewScene, AnimationClip drawClip)
        {
            GameObject sample = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab, previewScene);
            try
            {
                Animator animator = sample.GetComponentInChildren<Animator>(true);
                if (animator == null) throw new InvalidOperationException("拔刀姿态采样缺少 Animator。");
                animator.enabled = false;
                drawClip.SampleAnimation(animator.gameObject, 0f);
                Transform spine = animator.transform.Find("Link_Rig/Root/Skl_Root/Spine_1/Spine_2");
                Transform hand = FindUnique(animator.transform, "Weapon_R");
                if (spine == null || hand == null) throw new InvalidOperationException("拔刀姿态采样缺少挂点骨骼。");
                return spine.worldToLocalMatrix * hand.localToWorldMatrix;
            }
            finally { UnityEngine.Object.DestroyImmediate(sample); }
        }

        private static void PlaceAtSocket(Transform instance, Transform socket)
        {
            instance.SetParent(socket, false);
            instance.localPosition = Vector3.zero;
            instance.localRotation = Quaternion.identity;
            instance.localScale = Vector3.one;
        }

        private static T Required<T>(string path) where T : UnityEngine.Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new InvalidOperationException("缺少资源：" + path);
    }
}
