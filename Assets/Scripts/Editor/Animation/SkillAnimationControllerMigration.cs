using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>从一次性旧映射清单固化动作配方，移除正式控制器中的动作状态。</summary>
public static class SkillAnimationControllerMigration
{
    public static string Migrate(string manifestPath)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
            throw new InvalidOperationException("请在脚本编译完成的编辑模式迁移动画。");
        var manifest = JObject.Parse(File.ReadAllText(manifestPath));
        var set = AssetDatabase.LoadAssetAtPath<CharacterAnimSet>((string)manifest["AnimationSet"]);
        var controller = (AnimatorController)set.BaseController;
        string controllerPath = AssetDatabase.GetAssetPath(controller);
        if (controllerPath != (string)manifest["Controller"]) throw new InvalidOperationException("迁移清单与基础控制器不一致。");

        var states = new Dictionary<string, (AnimatorState State, AnimatorStateMachine Machine, int Layer)>(StringComparer.Ordinal);
        var machines = new HashSet<AnimatorStateMachine>();
        for (int i = 0; i < controller.layers.Length; i++) Collect(controller.layers[i].stateMachine, controller.layers[i].name, i);
        var mappings = manifest["BindingStates"].ToDictionary(row => (string)row["Key"], StringComparer.Ordinal);
        var actionPaths = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in mappings.Values)
            foreach (string field in new[] { "State", "MovingState", "AfterMovingState", "ExitUpperState" })
                if (!string.IsNullOrEmpty((string)row[field])) actionPaths.Add((string)row[field]);
        string[] orphanPaths = manifest["OrphanActionStates"].Values<string>().ToArray();
        var beforeCounts = Counts();
        if (actionPaths.All(path => !states.ContainsKey(path)) && orphanPaths.All(path => !states.ContainsKey(path)))
        {
            set.Validate();
            return Report(0, 0, Array.Empty<string>(), true);
        }
        foreach (string path in actionPaths.Concat(orphanPaths))
            if (!states.ContainsKey(path)) throw new InvalidOperationException("旧动作状态不完整，不能执行迁移：" + path);

        var actions = new HashSet<AnimatorState>(actionPaths.Concat(orphanPaths).Select(path => states[path].State));
        var transitions = Transitions().ToArray();
        foreach (string path in orphanPaths)
        {
            var orphan = states[path].State;
            if (orphan.transitions.Length != 0 || machines.Any(machine => machine.defaultState == orphan)
                || transitions.Any(transition => transition.destinationState == orphan))
                throw new InvalidOperationException("历史动作仍被控制器引用，不能移除：" + path);
        }
        if (machines.Any(machine => actions.Contains(machine.defaultState))
            || transitions.Any(transition => transition.destinationState != null && actions.Contains(transition.destinationState)))
            throw new InvalidOperationException("控制器仍有指向动作状态的自动转换。");
        foreach (string path in new[] { set.IdleState, set.MovingState, set.RisingState, set.FallingState,
            set.WeaponEmptyState, set.WeaponIdleState, set.WeaponMovingState })
            if (!string.IsNullOrEmpty(path) && (!states.ContainsKey(path) || actions.Contains(states[path].State)))
                throw new InvalidOperationException("迁移会影响恢复或持武器姿态状态：" + path);

        var bindings = set.SkillAnimations.ToArray();
        for (int i = 0; i < bindings.Length; i++)
        {
            var binding = bindings[i];
            var row = mappings[binding.Key];
            var primary = ReadState((string)row["State"], (int)row["Layer"]);
            if (!(primary.motion is AnimationClip clip) || clip != binding.Clip)
                throw new InvalidOperationException("主动作必须直接引用原配置片段：" + binding.Key);
            string moving = (string)row["MovingState"], after = (string)row["AfterMovingState"], upper = (string)row["ExitUpperState"];
            binding.MovingMotion = string.IsNullOrEmpty(moving) ? default
                : AnimationMotionRecipeBuilder.FromMotion(ReadState(moving, (int)row["MovingLayer"]).motion);
            binding.AfterMovingMotion = string.IsNullOrEmpty(after) ? default
                : AnimationMotionRecipeBuilder.FromMotion(ReadState(after, (int)row["Layer"]).motion);
            binding.ExitUpperBody = !string.IsNullOrEmpty(upper);
            if (binding.ExitUpperBody)
            {
                var exit = ReadState(upper, (int)row["ExitUpperLayer"]);
                if (exit.motion != primary.motion || exit.timeParameter != primary.timeParameter)
                    throw new InvalidOperationException("退出上身必须使用主片段与同一相位：" + binding.Key);
            }
            bindings[i] = binding;
        }
        var weights = set.WeaponLayerWeights.ToArray();
        var layers = controller.layers;
        for (int i = 0; i < weights.Length; i++)
        {
            int index = Array.FindIndex(layers, layer => layer.name == weights[i].Layer);
            if (index < 0) throw new InvalidOperationException("武器层不存在：" + weights[i].Layer);
            var weight = weights[i];
            weight.Mask = layers[index].avatarMask;
            weight.Additive = layers[index].blendingMode == AnimatorLayerBlendingMode.Additive;
            while (layers[index].syncedLayerIndex >= 0) index = layers[index].syncedLayerIndex;
            weight.MotionLayer = index;
            weights[i] = weight;
        }
        var actionTrees = new HashSet<BlendTree>();
        foreach (var state in actions) Trees(state.motion, actionTrees);
        var obsoleteParameters = new HashSet<string>(StringComparer.Ordinal);
        foreach (var state in actions)
        {
            if (state.timeParameterActive) obsoleteParameters.Add(state.timeParameter);
            if (state.speedParameterActive) obsoleteParameters.Add(state.speedParameter);
        }
        foreach (var tree in actionTrees) obsoleteParameters.Add(tree.blendParameter);

        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("将技能动画迁移为片段直播放");
        Undo.RegisterCompleteObjectUndo(AssetDatabase.LoadAllAssetsAtPath(controllerPath).Concat(new UnityEngine.Object[] { set }).ToArray(),
            "将技能动画迁移为片段直播放");
        set.SkillAnimations = bindings;
        set.WeaponLayerWeights = weights;
        // 同步层保存按源状态索引的覆盖引用；删状态时一并清掉对应条目，保留其余姿态覆盖。
        var serializedController = new SerializedObject(controller);
        var serializedLayers = serializedController.FindProperty("m_AnimatorLayers");
        for (int i = 0; i < serializedLayers.arraySize; i++)
        {
            var motions = serializedLayers.GetArrayElementAtIndex(i).FindPropertyRelative("m_Motions");
            for (int j = motions.arraySize - 1; j >= 0; j--)
                if (actions.Contains(motions.GetArrayElementAtIndex(j).FindPropertyRelative("m_State").objectReferenceValue as AnimatorState))
                    motions.DeleteArrayElementAtIndex(j);
        }
        serializedController.ApplyModifiedProperties();
        foreach (string path in actionPaths.Concat(orphanPaths))
        {
            var entry = states[path];
            entry.Machine.RemoveState(entry.State);
            EditorUtility.SetDirty(entry.Machine);
        }
        var retainedTrees = new HashSet<BlendTree>();
        var retainedStates = machines.SelectMany(machine => machine.states).Select(child => child.state).ToArray();
        foreach (var state in retainedStates) Trees(state.motion, retainedTrees);
        foreach (var layer in controller.layers.Where(layer => layer.syncedLayerIndex >= 0))
            foreach (var state in retainedStates) Trees(layer.GetOverrideMotion(state), retainedTrees);
        foreach (var tree in actionTrees)
            if (tree != null && !retainedTrees.Contains(tree))
            {
                Undo.DestroyObjectImmediate(tree);
            }
        var usedParameters = new HashSet<string>(Transitions().SelectMany(transition => transition.conditions).Select(condition => condition.parameter));
        foreach (var state in retainedStates)
        {
            if (state.timeParameterActive) usedParameters.Add(state.timeParameter);
            if (state.speedParameterActive) usedParameters.Add(state.speedParameter);
            if (state.mirrorParameterActive) usedParameters.Add(state.mirrorParameter);
            if (state.cycleOffsetParameterActive) usedParameters.Add(state.cycleOffsetParameter);
        }
        foreach (var tree in retainedTrees) usedParameters.Add(tree.blendParameter);
        var removedParameters = new List<string>();
        for (int i = controller.parameters.Length - 1; i >= 0; i--)
            if (obsoleteParameters.Contains(controller.parameters[i].name) && !usedParameters.Contains(controller.parameters[i].name))
            {
                removedParameters.Add(controller.parameters[i].name);
                controller.RemoveParameter(i);
            }
        CharacterAnimSetEditor.SynchronizeClips(set);
        set.Validate();
        EditorUtility.SetDirty(controller);
        EditorUtility.SetDirty(set);
        AssetDatabase.SaveAssetIfDirty(controller);
        AssetDatabase.SaveAssetIfDirty(set);
        Undo.CollapseUndoOperations(undoGroup);
        // RemoveState 也可能销毁其独占的树，按实际资产数量统计完整清理结果。
        return Report(actions.Count, beforeCounts.Value<int>("BlendTrees") - Counts().Value<int>("BlendTrees"), removedParameters, false);

        void Collect(AnimatorStateMachine machine, string path, int layer)
        {
            machines.Add(machine);
            foreach (var child in machine.states) states.Add(path + "." + child.state.name, (child.state, machine, layer));
            foreach (var child in machine.stateMachines) Collect(child.stateMachine, path + "." + child.stateMachine.name, layer);
        }
        AnimatorState ReadState(string path, int layer)
        {
            var entry = states[path];
            if (entry.Layer != layer || entry.State.speed != 0f || !entry.State.timeParameterActive || entry.State.speedParameterActive)
                throw new InvalidOperationException("动作层或手动相位配置不符：" + path);
            return entry.State;
        }
        IEnumerable<AnimatorTransitionBase> Transitions()
        {
            foreach (var machine in machines)
            {
                foreach (var transition in machine.anyStateTransitions) yield return transition;
                foreach (var transition in machine.entryTransitions) yield return transition;
                foreach (var child in machine.states)
                    foreach (var transition in child.state.transitions) yield return transition;
                foreach (var child in machine.stateMachines)
                    foreach (var transition in machine.GetStateMachineTransitions(child.stateMachine)) yield return transition;
            }
        }
        JObject Counts() => new JObject
        {
            ["States"] = machines.Sum(machine => machine.states.Length),
            ["Transitions"] = Transitions().Count(),
            ["BlendTrees"] = AssetDatabase.LoadAllAssetsAtPath(controllerPath).OfType<BlendTree>().Count(),
            ["Layers"] = controller.layers.Length,
            ["Parameters"] = controller.parameters.Length,
            ["Bindings"] = set.SkillAnimations.Length
        };
        string Report(int removedStates, int removedTrees, IEnumerable<string> removedParameters, bool alreadyMigrated) => new JObject
        {
            ["AnimationSet"] = AssetDatabase.GetAssetPath(set), ["Controller"] = controllerPath,
            ["Before"] = beforeCounts, ["After"] = Counts(), ["RemovedStates"] = removedStates,
            ["RemovedBlendTrees"] = removedTrees, ["RemovedParameters"] = new JArray(removedParameters),
            ["AlreadyMigrated"] = alreadyMigrated
        }.ToString(Formatting.Indented);
    }

    static void Trees(Motion motion, HashSet<BlendTree> trees)
    {
        if (!(motion is BlendTree tree) || !trees.Add(tree)) return;
        foreach (var child in tree.children) Trees(child.motion, trees);
    }
}
