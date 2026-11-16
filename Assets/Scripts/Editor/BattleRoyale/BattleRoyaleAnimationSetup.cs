using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Zelda.Editor.Skills;

namespace Zelda.Editor.BattleRoyale
{
    /// <summary>把三个定向原片段追加到现有Animator与动画配置，不重建角色或旧技能图。</summary>
    public static class BattleRoyaleAnimationSetup
    {
        private const string AnimationRoot = "Assets/GameAsset/Characters/Link/Animations/";
        public const string MeatKey = "item_eat_meat";
        public const string StaminaKey = "item_eat_stamina";
        public const string ThrowKey = "item_throw";

        [MenuItem("Tools/Zelda/大逃杀/导入吃食与投掷动作")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new InvalidOperationException("请在脚本编译完成的编辑模式导入动作。");
            string plan = Path.GetFullPath(Path.Combine(Application.dataPath,
                "../../output/BattleRoyaleItems/Actions/UnityImportPlan.json"));
#pragma warning disable CS0612, CS0618
            AdditionalCharacterAssets.RunFromPlan(plan);
#pragma warning restore CS0612, CS0618
            var set = AssetDatabase.LoadAssetAtPath<CharacterAnimSet>(AnimationRoot + "LinkAnimationSet.asset");
            var controller = (AnimatorController)set.BaseController;
            var bindings = set.SkillAnimations.ToList();
            var machine = controller.layers[0].stateMachine;
            string templatePath = bindings.Single(b => b.Key == "sword_attack_01").State;
            var template = machine.states.Select(s => s.state).Single(s => controller.layers[0].name + "." + s.name == templatePath);
            string[] keys = { MeatKey, StaminaKey, ThrowKey };
            string[] names = { "Eat_BBQ", "Eat_OneHand_R", "BareHands_Throw_Throw" };
            for (int i = 0; i < keys.Length; i++)
            {
                string key = keys[i];
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(AnimationRoot + "Clips/BattleRoyale/" + names[i] + ".anim");
                if (clip == null) throw new FileNotFoundException("动作导入计划没有生成指定Clip。", names[i]);
                string phase = "SkillTime_" + key;
                if (!controller.parameters.Any(p => p.name == phase)) controller.AddParameter(phase, AnimatorControllerParameterType.Float);
                var state = machine.states.Select(s => s.state).SingleOrDefault(s => s.name == key)
                    ?? machine.AddState(key, new Vector3(2000, i * 100));
                foreach (AnimatorStateTransition transition in state.transitions) state.RemoveTransition(transition);
                foreach (AnimatorStateTransition transition in template.transitions)
                {
                    var copy = transition.isExit ? state.AddExitTransition()
                        : transition.destinationStateMachine != null ? state.AddTransition(transition.destinationStateMachine)
                        : state.AddTransition(transition.destinationState);
                    EditorUtility.CopySerialized(transition, copy);
                }
                state.motion = clip;
                state.speed = 0f;
                state.speedParameterActive = false;
                state.writeDefaultValues = template.writeDefaultValues;
                state.timeParameter = phase;
                state.timeParameterActive = true;
                var binding = new CharacterAnimSet.SkillAnimationBinding
                {
                    Key = key, State = controller.layers[0].name + "." + key, Clip = clip,
                    Layer = 0, EntryBlendTime = 0.06f, LayerWeights = Array.Empty<CharacterAnimSet.SkillLayerWeight>()
                };
                int index = bindings.FindIndex(b => b.Key == key);
                if (index < 0) bindings.Add(binding); else bindings[index] = binding;
                EditorUtility.SetDirty(state);
                EditorUtility.SetDirty(machine);
            }
            set.SkillAnimations = bindings.ToArray();
            CharacterAnimSetEditor.SynchronizeClips(set);
            set.Validate();
            EditorUtility.SetDirty(set);
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssetIfDirty(set);
            AssetDatabase.SaveAssetIfDirty(controller);
            foreach (string guid in AssetDatabase.FindAssets("t:SkillPreviewProfile"))
            {
                var profile = AssetDatabase.LoadAssetAtPath<SkillPreviewProfile>(AssetDatabase.GUIDToAssetPath(guid));
                if (profile.PreviewOnly || profile.ActorConfig == null || profile.AnimationSet != set) continue;
                if (EditorUtility.IsDirty(profile)) throw new InvalidOperationException("正式预览配置有未保存修改，请先保留并处理：" + profile.name);
                Debug.Log(SkillHitTrackBaker.Bake(profile));
            }
            Debug.Log("已追加原吃食/投掷三动作；播放相位和逻辑使用/投掷时机由C表现接线及共享模拟决定。");
        }
    }
}
