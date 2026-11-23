using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Zelda.Core;
using Zelda.Editor.Catalogs;
using Zelda.Editor.Skills;
using Zelda.Simulation.Math;
using Zelda.Simulation.Configs;

namespace Zelda.Editor.BattleRoyale
{
    /// <summary>导入吃食与三段材料投掷片段，离线烘焙离手位置，不创建 Animator 动作状态或重建角色。</summary>
    public static class BattleRoyaleAnimationSetup
    {
        private const string AnimationRoot = "Assets/GameAsset/Characters/Link/Animations/";
        public const string MeatKey = "item_eat_meat";
        public const string StaminaKey = "item_eat_stamina";
        public const string ThrowKey = "item_throw";
        public const string ThrowPrepareKey = "item_throw_charge";
        public const string ThrowHoldKey = "item_throw_wait";

        [MenuItem("Tools/Zelda/大逃杀/导入吃食与材料投掷动作")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new InvalidOperationException("请在脚本编译完成的编辑模式导入动作。");
            string plan = Path.GetFullPath(Path.Combine(Application.dataPath,
                "../../output/BattleRoyaleItems/Actions/UnityImportPlan.json"));
#pragma warning disable CS0612, CS0618
            AdditionalCharacterAssets.RunFromPlan(plan);
            AdditionalCharacterAssets.RunFromPlan(Path.GetFullPath(Path.Combine(Application.dataPath,
                "../../output/Link/Animations/MaterialThrow/UnityImportPlan.json")));
#pragma warning restore CS0612, CS0618
            var set = AssetDatabase.LoadAssetAtPath<CharacterAnimSet>(AnimationRoot + "LinkAnimationSet.asset");
            var bindings = set.SkillAnimations.ToList();
            Undo.RegisterCompleteObjectUndo(set, "更新大逃杀动作配置");
            string[] keys = { MeatKey, StaminaKey, ThrowKey, ThrowPrepareKey, ThrowHoldKey };
            string[] names = { "Eat_BBQ", "Eat_OneHand_R", "BareHands_Throw_Throw", "BareHands_Throw_Charge", "BareHands_Throw_Charge_Wait" };
            for (int i = 0; i < keys.Length; i++)
            {
                string key = keys[i];
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(AnimationRoot + "Clips/" + (i >= 3 ? "MaterialThrow/" : "BattleRoyale/") + names[i] + ".anim");
                if (clip == null) throw new FileNotFoundException("动作导入计划没有生成指定Clip。", names[i]);
                var binding = new CharacterAnimSet.SkillAnimationBinding
                {
                    Key = key, Clip = clip,
                    Layer = i >= 2 ? 5 : 0, EntryBlendTime = i == 2 ? 0f : i >= 3 ? 6f / 30f : .06f,
                    Loop = i == 4,
                    LayerWeights = i < 2 ? Array.Empty<CharacterAnimSet.SkillLayerWeight>()
                        : set.WeaponLayerWeights.Select(layer => new CharacterAnimSet.SkillLayerWeight
                        { Layer = layer.Layer, Weight = layer.MotionLayer == 5 ? 1f : 0f }).ToArray()
                };
                int index = bindings.FindIndex(b => b.Key == key);
                if (index < 0) bindings.Add(binding); else bindings[index] = binding;
            }
            set.SkillAnimations = bindings.ToArray();
            // 复用现有完整上身槽；材料裸手姿态不受装备武器种类限制。
            for (int i = 0; i < set.WeaponLayerWeights.Length; i++)
                if (set.WeaponLayerWeights[i].MotionLayer == 5)
                    set.WeaponLayerWeights[i].Kinds = Array.Empty<WeaponKind>();
            set.ThrowAimEnabled = true;
            ConfigureThrowMovement(set);
            CharacterAnimSetEditor.SynchronizeClips(set);
            set.Validate();
            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssetIfDirty(set);
            BakeThrowRelease(set);
            foreach (string guid in AssetDatabase.FindAssets("t:SkillPreviewProfile"))
            {
                var profile = AssetDatabase.LoadAssetAtPath<SkillPreviewProfile>(AssetDatabase.GUIDToAssetPath(guid));
                if (profile.PreviewOnly || profile.ActorConfig == null || profile.AnimationSet != set) continue;
                if (EditorUtility.IsDirty(profile)) throw new InvalidOperationException("正式预览配置有未保存修改，请先保留并处理：" + profile.name);
                Debug.Log(SkillHitTrackBaker.Bake(profile));
            }
            Debug.Log("已更新材料投掷上身动作、方向步态与俯仰支点；共享方向和64Hz离手事件决定物品转移。移动/限角是明确的项目适配。");
        }

        private static void ConfigureThrowMovement(CharacterAnimSet set)
        {
            var controller = (AnimatorController)set.BaseController;
            string path = AssetDatabase.GetAssetPath(controller);
            var state = controller.layers[0].stateMachine.states.Select(s => s.state)
                .Single(s => controller.layers[0].name + "." + s.name == set.MovingState);
            Undo.RegisterCompleteObjectUndo(controller, "接入投掷方向步态");
            foreach (string name in new[] { "ThrowMoveBlend", "ThrowMoveAngle" })
            {
                var parameter = controller.parameters.FirstOrDefault(p => p.name == name);
                if (parameter == null) controller.AddParameter(name, AnimatorControllerParameterType.Float);
                else if (parameter.type != AnimatorControllerParameterType.Float)
                    throw new InvalidDataException("投掷移动参数应为Float：" + name);
            }
            var existing = state.motion as BlendTree;
            Motion normal = existing != null && existing.name == "ThrowLocomotion" ? existing.children[0].motion : state.motion;
            var directional = Tree("ThrowDirectionalSpeed", "Speed",
                Child(Direction("Walk", set.WalkReferenceSpeed), set.WalkReferenceSpeed),
                Child(Direction("Run", set.RunReferenceSpeed), set.RunReferenceSpeed));
            Undo.RegisterCompleteObjectUndo(state, "接入投掷方向步态");
            state.motion = Tree("ThrowLocomotion", "ThrowMoveBlend", Child(normal, 0f), Child(directional, 1f));
            EditorUtility.SetDirty(state);
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssetIfDirty(controller);

            BlendTree Direction(string gait, float referenceSpeed)
            {
                string[] directions = { "B", "L", "F", "R", "B" };
                var children = new ChildMotion[5];
                for (int i = 0; i < directions.Length; i++)
                {
                    string name = "Nml_Lockon_" + gait + "_" + directions[i];
                    var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(AnimationRoot + "Clips/OneHandSword/Shared/LockOn/" + name + ".anim");
                    if (clip == null) throw new FileNotFoundException("已导入的原方向移动Clip不存在。", name);
                    string infoPath = Path.GetFullPath(Path.Combine(Application.dataPath,
                        "../../output/Link/Animations/OneHandSword/" + name + "RootMotionInfo.json"));
                    var info = JObject.Parse(File.ReadAllText(infoPath));
                    float sourceSpeed = info.Value<float>("max_source_horizontal_root_range_meters") / info.Value<float>("duration_seconds");
                    if (!(sourceSpeed > 0f)) throw new InvalidDataException("方向步态缺少有效原步幅：" + name);
                    children[i] = Child(clip, -180f + i * 90f, referenceSpeed / sourceSpeed);
                }
                return Tree("ThrowDirectional" + gait, "ThrowMoveAngle", children);
            }

            BlendTree Tree(string name, string parameter, params ChildMotion[] children)
            {
                var tree = AssetDatabase.LoadAllAssetsAtPath(path).OfType<BlendTree>().SingleOrDefault(t => t.name == name);
                if (tree == null)
                {
                    tree = new BlendTree { name = name };
                    AssetDatabase.AddObjectToAsset(tree, controller);
                    Undo.RegisterCreatedObjectUndo(tree, "新增投掷移动混合树");
                }
                else Undo.RegisterCompleteObjectUndo(tree, "更新投掷移动混合树");
                tree.blendType = BlendTreeType.Simple1D;
                tree.blendParameter = parameter;
                tree.useAutomaticThresholds = false;
                tree.children = children;
                EditorUtility.SetDirty(tree);
                return tree;
            }

            ChildMotion Child(Motion motion, float threshold, float speed = 1f) => new ChildMotion
            { motion = motion, threshold = threshold, timeScale = speed };
        }

        private static void BakeThrowRelease(CharacterAnimSet set)
        {
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/GameAsset/Characters/Link/Prefabs/LinkPlayer.prefab");
                var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                foreach (var behaviour in model.GetComponentsInChildren<MonoBehaviour>(true)) behaviour.enabled = false;
                var view = model.GetComponentInChildren<PlayerAnimView>(true);
                var serialized = new SerializedObject(view);
                var animator = (Animator)serialized.FindProperty("animator").objectReferenceValue;
                var hand = (Transform)serialized.FindProperty("handSocket").objectReferenceValue;
                var leftToe = (Transform)serialized.FindProperty("leftToe").objectReferenceValue;
                var rightToe = (Transform)serialized.FindProperty("rightToe").objectReferenceValue;
                var spine = model.GetComponentsInChildren<Transform>(true).Single(bone => bone.name == set.ThrowAimBone);
                int tickRate = RootProc.FixedTickRate;
                int releaseTicks = Mathf.CeilToInt(4f / 30f * tickRate);
                // 与客户端使用同一遮罩和离手相位；底层使用静止基准，避免全身片段改写根骨骼。
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                using var playback = new AnimatorPlayer(animator, set, leftToe, rightToe);
                float releaseSeconds = releaseTicks / (float)tickRate;
                float prepareSeconds = set.ResolveClip(set.SkillAnimations.Single(b => b.Key == ThrowPrepareKey).Clip).length;
                float clipSeconds = set.ResolveClip(set.SkillAnimations.Single(b => b.Key == ThrowKey).Clip).length;
                playback.ApplyPose(new PlayerAnimState.Frame(false, 0f, 1f, 0f, Quaternion.identity),
                    default, new AnimatorPlayer.ActionPose(ThrowKey, releaseSeconds / clipSeconds), 0f, throwing: true, snap: true);
                playback.Evaluate(0f);
                Vector3 offset = model.transform.InverseTransformPoint(hand.position);
                Vector3 pivot = model.transform.InverseTransformPoint(spine.position);
                string path = Path.Combine(ConfigBuildProcessor.ConfigDirectory, "Actors/Player.json");
                var player = JObject.Parse(File.ReadAllText(path));
                var inventory = (JObject)player["Components"].Single(c => (string)c["Type"] == "InventoryComp")["Inventory"];
                var action = inventory["Throw"]?.ToObject<ItemThrowConfig>() ?? new ItemThrowConfig();
                action.PrepareTicks = Mathf.CeilToInt(prepareSeconds * tickRate);
                action.ReleaseTicks = releaseTicks;
                action.DurationTicks = Mathf.CeilToInt(clipSeconds * tickRate);
                action.ReleaseXRaw = Fix64.FromFloat(offset.x).RawValue;
                action.ReleaseYRaw = Fix64.FromFloat(offset.y).RawValue;
                action.ReleaseZRaw = Fix64.FromFloat(offset.z).RawValue;
                action.ReleasePivotXRaw = Fix64.FromFloat(pivot.x).RawValue;
                action.ReleasePivotYRaw = Fix64.FromFloat(pivot.y).RawValue;
                action.ReleasePivotZRaw = Fix64.FromFloat(pivot.z).RawValue;
                // 缺省限角来自唯一共享配置30°/65°；重跑生成保留已明确调整的项目限角。
                action.Validate();
                inventory["Throw"] = JObject.FromObject(action);
                File.WriteAllText(path, player.ToString(Formatting.Indented) + "\n");
                AssetDatabase.ImportAsset(FileUtil.GetLogicalPath(path), ImportAssetOptions.ForceSynchronousImport);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
