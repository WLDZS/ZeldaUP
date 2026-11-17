using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Zelda.Editor.Skills;
using Zelda.Simulation.Math;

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
                    Layer = 0, EntryBlendTime = i == 2 ? 0f : i >= 3 ? 6f / 30f : .06f,
                    Loop = i == 4, LayerWeights = Array.Empty<CharacterAnimSet.SkillLayerWeight>()
                };
                int index = bindings.FindIndex(b => b.Key == key);
                if (index < 0) bindings.Add(binding); else bindings[index] = binding;
            }
            set.SkillAnimations = bindings.ToArray();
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
            Debug.Log("已更新吃食及材料投掷准备/等待/投出片段，并离线烘焙64Hz离手位置；共享状态决定物品转移。");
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
                animator.enabled = false;
                int releaseTicks = Mathf.CeilToInt(4f / 30f * 64f);
                // 与客户端在离手Tick采样的相位一致；不把运行时浮点骨骼反馈进模拟。
                set.SkillAnimations.Single(b => b.Key == ThrowKey).Clip.SampleAnimation(animator.gameObject, releaseTicks / 64f);
                Vector3 offset = model.transform.InverseTransformPoint(hand.position);
                string path = Path.GetFullPath(Path.Combine(Application.dataPath,
                    "../../LockstepServer/shared/Resources/Configs/Actors/Player.json"));
                var player = JObject.Parse(File.ReadAllText(path));
                var inventory = (JObject)player["Components"].Single(c => (string)c["Type"] == "InventoryComp")["Inventory"];
                inventory["Throw"] = new JObject
                {
                    ["PrepareTicks"] = 20, ["ReleaseTicks"] = releaseTicks, ["DurationTicks"] = 62,
                    ["ReleaseXRaw"] = Fix64.FromFloat(offset.x).RawValue,
                    ["ReleaseYRaw"] = Fix64.FromFloat(offset.y).RawValue,
                    ["ReleaseZRaw"] = Fix64.FromFloat(offset.z).RawValue
                };
                File.WriteAllText(path, player.ToString(Formatting.Indented) + "\n");
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
