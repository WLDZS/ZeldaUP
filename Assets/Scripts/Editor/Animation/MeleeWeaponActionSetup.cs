using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// 将原 AS 的近战武器片段窗口接入现有控制器。只维护动画资源，不进入 Play 或修改场景。
/// 原帧与 BAEV 依据：work/research/MeleePickup20261109/Actions/OriginalActionContract.json。
/// </summary>
public static class MeleeWeaponActionSetup
{
    const string AnimationRoot = "Assets/GameAsset/Characters/Link/Animations/";
    const string SourceRoot = AnimationRoot + "Clips/WeaponTypes";
    const string GeneratedRoot = AnimationRoot + "Clips/MeleeActions";
    const float SourceFps = 30f;

    readonly struct Segment
    {
        public readonly string Source;
        public readonly float Start, End, Rate;
        public float Duration => (End - Start) / SourceFps / Rate;
        public Segment(string source, float start, float end, float rate = 1f)
        { Source = source; Start = start; End = end; Rate = rate; }
    }

    sealed class Action
    {
        public string Key, Template;
        public bool Loop, Moving;
        public Segment[] Segments;
        public Action(string key, string template, bool loop, bool moving, params Segment[] segments)
        { Key = key; Template = template; Loop = loop; Moving = moving; Segments = segments; }
    }

    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("请在编辑模式接入武器动作。");
        var set = AssetDatabase.LoadAssetAtPath<CharacterAnimSet>(AnimationRoot + "LinkAnimationSet.asset");
        var controller = (AnimatorController)set.BaseController;
        string controllerPath = AssetDatabase.GetAssetPath(controller);
        var bindings = set.SkillAnimations.ToList();
        var sourcePaths = AssetDatabase.FindAssets("t:AnimationClip", new[] { SourceRoot })
            .Select(AssetDatabase.GUIDToAssetPath)
            .ToDictionary(p => Path.GetFileNameWithoutExtension(p), StringComparer.Ordinal);
        foreach (string name in new[] { "Equip_Sword_Off_Natural", "Equip_Sword_On_Natural", "Equip_Sword_On_Run" })
            sourcePaths.Add(name, AnimationRoot + "Clips/OneHandSword/Equip/" + name + ".anim");
        sourcePaths.Add("Sword_Attack_Charge_Tired", AnimationRoot + "Clips/OneHandSword/Attack/Charged/Sword_Attack_Charge_Tired.anim");
        var sources = new Dictionary<string, AnimationClip>(StringComparer.Ordinal);
        var cooked = new Dictionary<string, AnimationClip>(StringComparer.Ordinal);
        Undo.RegisterCompleteObjectUndo(new UnityEngine.Object[] { set, controller }, "接入原版近战武器动作");
        EnsureFolder(GeneratedRoot);
        AddFloat("WeaponKind");
        EnsureLeftArmLayer();
        int drawUpperLayer = EnsureDrawUpperLayer();
        ValidateWeaponLayers();
        var spearMoving = BuildSpearMoving();

        foreach (Action action in Actions())
        {
            var original = bindings.Single(b => b.Key == action.Template);
            var binding = original;
            binding.Key = action.Key;
            binding.WeaponKind = action.Key.StartsWith("lsword_", StringComparison.Ordinal)
                ? Zelda.Simulation.Configs.WeaponKind.TwoHanded : action.Key.StartsWith("spear_", StringComparison.Ordinal)
                ? Zelda.Simulation.Configs.WeaponKind.Spear : Zelda.Simulation.Configs.WeaponKind.OneHanded;
            binding.Clip = ActionClip(action);
            binding.ClipEndNormalized = 1f;
            binding.Loop = action.Loop;
            binding.EntryBlendTime = action.Template.StartsWith("sword_charge", StringComparison.Ordinal) ? .1f : original.EntryBlendTime;
            if (action.Key.StartsWith("lsword_charge_start", StringComparison.Ordinal)) binding.EntryBlendTime = 4f / SourceFps;
            if (action.Key == "lsword_charge_spin") binding.EntryBlendTime = 0f;
            binding.MovingState = binding.AfterMovingState = "";
            binding.MovingLayer = 0;
            binding.MovingLoopCycles = binding.AfterMovingLoopCycles = binding.MovingInputThreshold = 0f;
            binding.MovingEntryBlendTime = 0f;
            binding.ExitUpperState = "";
            binding.ExitUpperLayer = 0;
            binding.LayerWeights = Array.Empty<CharacterAnimSet.SkillLayerWeight>();
            AddFloat("SkillTime_" + action.Key);
            binding.State = AddState(original.Layer, "Skill_" + action.Key, binding.Clip,
                State(original.State), "SkillTime_" + action.Key);

            if (action.Key.EndsWith("_draw", StringComparison.Ordinal) || action.Key.EndsWith("_draw_run", StringComparison.Ordinal))
            {
                string family = action.Key.StartsWith("sword_", StringComparison.Ordinal) ? "Sword"
                    : action.Key.StartsWith("lsword_", StringComparison.Ordinal) ? "Lsword" : "Spear";
                binding.MovingLayer = drawUpperLayer;
                binding.MovingEntryBlendTime = 6f / SourceFps;
                binding.LayerWeights = set.WeaponLayerWeights.Select(w => new CharacterAnimSet.SkillLayerWeight
                { Layer = w.Layer, Weight = w.Layer == "WeaponDrawUpper" ? 1f : 0f }).ToArray();
                var drawMotion = Tree("Melee" + family + "DrawAmount", "WeaponMoveAmount",
                    Child(Source("Equip_" + family + "_On_Natural"), .5f),
                    Child(Source("Equip_" + family + "_On_Run"), .99f));
                binding.MovingState = AddState(binding.MovingLayer, "Skill_" + action.Key + "_Moving",
                    drawMotion, State(original.MovingState), "SkillTime_" + action.Key, false);
            }
            if (action.Moving)
            {
                AddFloat("SkillMoveTime_" + action.Key);
                bool start = action.Key.StartsWith("spear_charge_start", StringComparison.Ordinal);
                binding.MovingLayer = 0;
                binding.MovingInputThreshold = .05f;
                binding.MovingLoopCycles = start ? 2.5f : 4f;
                binding.MovingState = AddState(0, "Skill_" + action.Key + "_Moving", spearMoving,
                    State(original.MovingState), "SkillMoveTime_" + action.Key);
                if (start)
                {
                    AddFloat("SkillAfterMoveTime_" + action.Key);
                    binding.AfterMovingLoopCycles = .625f;
                    binding.AfterMovingState = AddState(0, "Skill_" + action.Key + "_AfterMove", Source("Spear_Charge_Wait"),
                        State(original.AfterMovingState), "SkillAfterMoveTime_" + action.Key);
                }
            }
            int existing = bindings.FindIndex(b => b.Key == action.Key);
            if (existing < 0) bindings.Add(binding);
            else bindings[existing] = binding;
        }

        foreach (string key in new[] { "sword_draw", "sword_draw_run", "lsword_draw", "lsword_draw_run", "spear_draw", "spear_draw_run" })
        {
            int index = bindings.FindIndex(b => b.Key == key);
            var binding = bindings[index];
            if (binding.Layer != 0) continue;
            binding.ExitUpperLayer = drawUpperLayer;
            binding.ExitUpperState = AddState(drawUpperLayer, "Exit_" + key, binding.Clip,
                State(binding.State), "SkillTime_" + key, false);
            bindings[index] = binding;
        }

        WrapHolding(set.WeaponIdleState, false);
        WrapHolding(set.WeaponMovingState, true);
        SynchronizeWeaponMotions();
        set.SkillAnimations = bindings.ToArray();
        CharacterAnimSetEditor.SynchronizeClips(set);
        set.Validate();
        EditorUtility.SetDirty(set);
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssetIfDirty(controller);
        AssetDatabase.SaveAssetIfDirty(set);
        Debug.Log($"近战动作接入完成：{Actions().Length} 个动画绑定，WeaponKind=0/1/2；生成片段位于 {GeneratedRoot}。请随后烘焙命中挂点。");

        AnimationClip Source(string name)
        {
            if (sources.TryGetValue(name, out var cached)) return cached;
            if (!sourcePaths.TryGetValue(name, out string path))
                throw new InvalidDataException("缺少已导入的原版片段：" + name);
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            sources.Add(name, clip);
            return clip;
        }

        AnimationClip ActionClip(Action action)
        {
            var first = action.Segments[0];
            var source = Source(first.Source);
            if (action.Segments.Length == 1 && first.Start == 0f && first.Rate == 1f
                && Mathf.Abs(first.End / SourceFps - source.length) < .0001f) return source;
            string signature = string.Join("|", action.Segments.Select(s =>
                FormattableString.Invariant($"{s.Source}:{s.Start}:{s.End}:{s.Rate}")));
            if (cooked.TryGetValue(signature, out var existing)) return existing;
            var result = Bake(action.Key, action.Segments, action.Loop, Source);
            cooked.Add(signature, result);
            return result;
        }

        AnimatorState State(string path)
        {
            foreach (var layer in controller.layers)
            {
                if (!path.StartsWith(layer.name + ".", StringComparison.Ordinal)) continue;
                return layer.stateMachine.states.Select(s => s.state).Single(s => layer.name + "." + s.name == path);
            }
            throw new InvalidDataException("原有状态不存在：" + path);
        }

        string AddState(int layerIndex, string name, Motion motion, AnimatorState template, string phase, bool copyTransitions = true)
        {
            var layer = controller.layers[layerIndex];
            var machine = layer.stateMachine;
            Undo.RegisterCompleteObjectUndo(machine, "接入近战动作状态");
            var state = machine.states.Select(s => s.state).FirstOrDefault(s => s.name == name);
            if (state == null) state = machine.AddState(name, new Vector3(1600, machine.states.Length * 60));
            else Undo.RegisterCompleteObjectUndo(state, "更新近战动作状态");
            if (state != template)
            {
                foreach (var transition in state.transitions) state.RemoveTransition(transition);
                foreach (var transition in copyTransitions ? template.transitions : Array.Empty<AnimatorStateTransition>())
                {
                    var copy = transition.isExit ? state.AddExitTransition()
                        : transition.destinationStateMachine != null ? state.AddTransition(transition.destinationStateMachine)
                        : state.AddTransition(transition.destinationState);
                    EditorUtility.CopySerialized(transition, copy);
                }
            }
            state.motion = motion;
            state.speed = 0f;
            state.speedParameterActive = false;
            state.timeParameter = phase;
            state.timeParameterActive = true;
            state.writeDefaultValues = template.writeDefaultValues;
            EditorUtility.SetDirty(state);
            EditorUtility.SetDirty(machine);
            return layer.name + "." + state.name;
        }

        void AddFloat(string name)
        {
            var parameter = controller.parameters.FirstOrDefault(p => p.name == name);
            if (parameter == null) controller.AddParameter(name, AnimatorControllerParameterType.Float);
            else if (parameter.type != AnimatorControllerParameterType.Float)
                throw new InvalidDataException("动画参数必须为 Float：" + name);
        }

        BlendTree Tree(string name, string parameter, params ChildMotion[] children)
        {
            var tree = AssetDatabase.LoadAllAssetsAtPath(controllerPath).OfType<BlendTree>().SingleOrDefault(t => t.name == name);
            if (tree == null)
            {
                tree = new BlendTree { name = name };
                AssetDatabase.AddObjectToAsset(tree, controller);
                Undo.RegisterCreatedObjectUndo(tree, "新增近战混合树");
            }
            else Undo.RegisterCompleteObjectUndo(tree, "更新近战混合树");
            tree.blendType = BlendTreeType.Simple1D;
            tree.blendParameter = parameter;
            tree.useAutomaticThresholds = false;
            tree.children = children;
            EditorUtility.SetDirty(tree);
            return tree;
        }

        void WrapHolding(string path, bool moving)
        {
            var state = State(path);
            string name = "MeleeWeaponKind_" + (moving ? "Moving" : "Idle");
            var existing = state.motion as BlendTree;
            Motion original = existing != null && existing.name == name ? existing.children[0].motion : state.motion;
            Motion HeavyMotion(string family)
            {
                var idleClip = Source("A_Pose_" + family + "_Wait");
                return moving ? Tree("Melee" + family + "Move", "WeaponMoveAmount", Child(idleClip, .5f),
                    Child(Source(family + "_Move_Run_Upper"), 1f, 1.5f)) : idleClip;
            }
            Undo.RegisterCompleteObjectUndo(state, "接入持武器姿态");
            state.motion = Tree(name, "WeaponKind", Child(original, 0f), Child(HeavyMotion("Lsword"), 1f), Child(HeavyMotion("Spear"), 2f));
            EditorUtility.SetDirty(state);
        }

        Motion BuildSpearMoving()
        {
            const float period = .4f;
            var upper = Source("Spear_Charge_Wait");
            var result = new Dictionary<string, AnimationClip>(StringComparer.Ordinal);
            foreach (string direction in new[] { "N", "F", "B", "L", "R" })
            {
                var lower = AssetDatabase.LoadAssetAtPath<AnimationClip>(AnimationRoot + "Clips/OneHandSword/Shared/ChargeMovement/Charge_Move_" + direction + ".anim");
                if (lower == null || Mathf.Abs(lower.length - period) > .0001f || Mathf.Abs(upper.length - 1.6f) > .0001f)
                    throw new InvalidDataException("原版长枪蓄力移动周期不符：" + direction);
                var clip = Target("spear_charge_move_" + direction, out bool created);
                var curveBindings = AnimationUtility.GetCurveBindings(lower).Union(AnimationUtility.GetCurveBindings(upper)).ToArray();
                var curves = new AnimationCurve[curveBindings.Length];
                for (int b = 0; b < curveBindings.Length; b++)
                {
                    var binding = curveBindings[b];
                    bool useUpper = UpperBody(binding.path);
                    var sourceCurve = AnimationUtility.GetEditorCurve(useUpper ? upper : lower, binding);
                    if (sourceCurve == null) throw new InvalidDataException("原版上下身曲线不完整：" + binding.path);
                    bool rootPosition = binding.type == typeof(Transform) && (binding.path == "Link_Rig" || binding.path == "Link_Rig/Root")
                        && binding.propertyName.StartsWith("m_LocalPosition.", StringComparison.Ordinal);
                    curves[b] = LinearCurve(Enumerable.Range(0, 25).Select(frame =>
                    {
                        float time = frame / 60f;
                        return new Keyframe(time, sourceCurve.Evaluate(rootPosition ? 0f : time * (useUpper ? 4f : 1f)));
                    }).ToArray());
                }
                AnimationUtility.SetEditorCurves(clip, curveBindings, curves);
                Finish(clip, true, created);
                result.Add(direction, clip);
            }
            var directions = Tree("SpearChargeMoveDirection", "SkillMoveAngle", Child(result["B"], -180f), Child(result["R"], -90f),
                Child(result["F"], 0f), Child(result["L"], 90f), Child(result["B"], 180f));
            return Tree("SpearChargeMoveAmount", "SkillMoveAmount", Child(result["N"], .05f), Child(directions, .9f));
        }

        void ValidateWeaponLayers()
        {
            // 原 AS 两臂与单手右臂的差异由独立左臂层表达，不改变已接受的单手遮罩。
            foreach (var expected in new[] { ("WeaponUpper", 1f), ("WeaponSpine1", .125f), ("WeaponSpine2", .25f) })
            {
                var weight = set.WeaponLayerWeights.Single(w => w.Layer == expected.Item1);
                var layer = controller.layers.Single(l => l.name == expected.Item1);
                if (weight.HoldWeight != expected.Item2 || layer.avatarMask == null)
                    throw new InvalidDataException("现有持武器遮罩/权重与原版契约不符：" + expected.Item1);
            }
            foreach (string name in new[] { "WeaponUpper", "WeaponLeft" })
            {
                var mask = controller.layers.Single(l => l.name == name).avatarMask;
                bool left = name == "WeaponLeft";
                for (int i = 0; i < mask.transformCount; i++)
                {
                    string path = mask.GetTransformPath(i);
                    bool expected = path.Split('/').Contains(left ? "Clavicle_L" : "Clavicle_R");
                    if (mask.GetTransformActive(i) != expected)
                        throw new InvalidDataException("武器手臂遮罩与原骨组不符：" + name + " / " + path);
                }
            }
        }

        void SynchronizeWeaponMotions()
        {
            // syncedLayerIndex只共享状态拓扑；Motion仍须显式写入同步层的覆盖表。
            // 直接更新覆盖引用，避免SetStateEffectiveMotion销毁主层共享的BlendTree。
            var layers = controller.layers;
            var configured = new HashSet<string>(set.WeaponLayerWeights.Select(w => w.Layer), StringComparer.Ordinal);
            for (int i = 0; i < layers.Length; i++)
            {
                if (!configured.Contains(layers[i].name) || layers[i].syncedLayerIndex < 0) continue;
                int source = layers[i].syncedLayerIndex;
                while (layers[source].syncedLayerIndex >= 0) source = layers[source].syncedLayerIndex;
                foreach (var child in layers[source].stateMachine.states)
                    layers[i].SetOverrideMotion(child.state, child.state.motion);
            }
            controller.layers = layers;
        }

        void EnsureLeftArmLayer()
        {
            const string name = "WeaponLeft";
            const string path = AnimationRoot + "Controller/Link_WeaponLeft.mask";
            var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(path);
            if (mask == null)
            {
                mask = UnityEngine.Object.Instantiate(controller.layers.Single(l => l.name == set.WeaponLayer).avatarMask);
                mask.name = "Link_WeaponLeft";
                AssetDatabase.CreateAsset(mask, path);
                Undo.RegisterCreatedObjectUndo(mask, "补齐双手武器左臂遮罩");
            }
            else Undo.RegisterCompleteObjectUndo(mask, "更新双手武器左臂遮罩");
            for (int i = 0; i < mask.transformCount; i++)
                mask.SetTransformActive(i, mask.GetTransformPath(i).Split('/').Contains("Clavicle_L"));
            EditorUtility.SetDirty(mask);
            AssetDatabase.SaveAssetIfDirty(mask);
            if (!controller.layers.Any(l => l.name == name)) controller.AddLayer(name);
            var layers = controller.layers;
            var index = Array.FindIndex(layers, l => l.name == name);
            layers[index].avatarMask = mask;
            layers[index].syncedLayerIndex = Array.FindIndex(layers, l => l.name == set.WeaponLayer);
            layers[index].syncedLayerAffectsTiming = false;
            layers[index].defaultWeight = 0f;
            layers[index].blendingMode = AnimatorLayerBlendingMode.Override;
            controller.layers = layers;
            var weights = set.WeaponLayerWeights.ToList();
            var binding = new CharacterAnimSet.WeaponLayerWeight
            {
                Layer = name, HoldWeight = 1f, SkillWeight = 1f,
                Kinds = new[] { Zelda.Simulation.Configs.WeaponKind.TwoHanded, Zelda.Simulation.Configs.WeaponKind.Spear }
            };
            int configured = weights.FindIndex(w => w.Layer == name);
            if (configured < 0) weights.Add(binding); else weights[configured] = binding;
            set.WeaponLayerWeights = weights.ToArray();
        }

        int EnsureDrawUpperLayer()
        {
            const string name = "WeaponDrawUpper";
            const string path = AnimationRoot + "Controller/Link_WeaponDrawUpper.mask";
            var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(path);
            if (mask == null)
            {
                mask = UnityEngine.Object.Instantiate(controller.layers.Single(l => l.name == set.WeaponLayer).avatarMask);
                mask.name = "Link_WeaponDrawUpper";
                AssetDatabase.CreateAsset(mask, path);
                Undo.RegisterCreatedObjectUndo(mask, "接入原拔刀上半身遮罩");
            }
            else Undo.RegisterCompleteObjectUndo(mask, "更新原拔刀上半身遮罩");
            // 原partial Upper：Spine_1/2子树纳入，Root与Face_Root子树排除。
            for (int i = 0; i < mask.transformCount; i++)
            {
                var bones = mask.GetTransformPath(i).Split('/');
                mask.SetTransformActive(i, bones.Contains("Spine_1") && !bones.Contains("Face_Root"));
            }
            EditorUtility.SetDirty(mask); AssetDatabase.SaveAssetIfDirty(mask);
            if (!controller.layers.Any(l => l.name == name)) controller.AddLayer(name);
            var layers = controller.layers;
            int index = Array.FindIndex(layers, l => l.name == name);
            layers[index].avatarMask = mask;
            layers[index].defaultWeight = 0f;
            layers[index].syncedLayerIndex = -1;
            layers[index].blendingMode = AnimatorLayerBlendingMode.Override;
            if (layers[index].stateMachine.states.Length == 0)
                layers[index].stateMachine.defaultState = layers[index].stateMachine.AddState("Empty");
            controller.layers = layers;
            var weights = set.WeaponLayerWeights.ToList();
            var binding = new CharacterAnimSet.WeaponLayerWeight
            {
                Layer = name, HoldWeight = 0f, SkillWeight = 0f,
                Kinds = new[] { Zelda.Simulation.Configs.WeaponKind.OneHanded, Zelda.Simulation.Configs.WeaponKind.TwoHanded, Zelda.Simulation.Configs.WeaponKind.Spear }
            };
            int configured = weights.FindIndex(w => w.Layer == name);
            if (configured < 0) weights.Add(binding); else weights[configured] = binding;
            set.WeaponLayerWeights = weights.ToArray();
            return index;
        }
    }

    static AnimationClip Bake(string name, Segment[] segments, bool loop, Func<string, AnimationClip> source)
    {
        var clip = Target(name, out bool created);
        var sourceClips = segments.Select(s => source(s.Source)).ToArray();
        var bindings = sourceClips.SelectMany(AnimationUtility.GetCurveBindings).Distinct().ToArray();
        var curves = new AnimationCurve[bindings.Length];
        for (int b = 0; b < bindings.Length; b++)
        {
            var keys = new List<Keyframe>();
            float offset = 0f;
            for (int s = 0; s < segments.Length; s++)
            {
                var segment = segments[s];
                var curve = AnimationUtility.GetEditorCurve(sourceClips[s], bindings[b]);
                if (curve == null) throw new InvalidDataException("拼接片段骨架曲线不一致：" + name + " / " + bindings[b].path);
                int intervals = Mathf.CeilToInt(segment.Duration * 60f);
                for (int frame = 0; frame <= intervals; frame++)
                {
                    if (frame == intervals && s + 1 < segments.Length) continue;
                    float time = Mathf.Min(frame / 60f, segment.Duration);
                    keys.Add(new Keyframe(offset + time, curve.Evaluate(segment.Start / SourceFps + time * segment.Rate)));
                }
                offset += segment.Duration;
            }
            curves[b] = LinearCurve(keys.ToArray());
        }
        AnimationUtility.SetEditorCurves(clip, bindings, curves);
        Finish(clip, loop, created);
        return clip;
    }

    static AnimationClip Target(string name, out bool created)
    {
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(GeneratedRoot + "/" + name + ".anim");
        created = clip == null;
        if (created) clip = new AnimationClip();
        else Undo.RegisterCompleteObjectUndo(clip, "更新原版动作窗口");
        clip.ClearCurves();
        clip.name = name;
        clip.frameRate = 60f;
        clip.legacy = false;
        return clip;
    }

    static void Finish(AnimationClip clip, bool loop, bool created)
    {
        AnimationImportUtility.ReduceConstantCurves(clip);
        clip.EnsureQuaternionContinuity();
        AnimationUtility.SetAnimationEvents(clip, Array.Empty<AnimationEvent>());
        clip.wrapMode = loop ? WrapMode.Loop : WrapMode.Once;
        var settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = loop;
        settings.loopBlend = false;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        if (created)
        {
            AssetDatabase.CreateAsset(clip, GeneratedRoot + "/" + clip.name + ".anim");
            Undo.RegisterCreatedObjectUndo(clip, "生成原版动作窗口");
        }
        EditorUtility.SetDirty(clip);
        AssetDatabase.SaveAssetIfDirty(clip);
    }

    static AnimationCurve LinearCurve(Keyframe[] keys)
    {
        var curve = new AnimationCurve(keys);
        for (int i = 0; i < curve.length; i++)
        {
            AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
            AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
        }
        return curve;
    }

    static bool UpperBody(string path)
    {
        // 原 AS「上半身」继承权重：Spine_1=1，其余显式根=0。
        var bones = path.Split('/');
        for (int i = bones.Length - 1; i >= 0; i--)
        {
            if (bones[i] == "Spine_1") return true;
            if (bones[i] == "Root" || bones[i] == "Pod_A" || bones[i] == "Waist" || bones[i] == "Weapon_Root") return false;
        }
        return false;
    }

    static ChildMotion Child(Motion motion, float threshold, float speed = 1f)
        => new ChildMotion { motion = motion, threshold = threshold, timeScale = speed };

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    static Action[] Actions() => new[]
    {
        new Action("sword_draw", "sword_draw", false, false, new Segment("Equip_Sword_On_Natural", 0f, 32f, 1f)),
        new Action("sword_draw_run", "sword_draw", false, false, new Segment("Equip_Sword_On_Natural", 0f, 32f, 1f)),
        new Action("sword_sheath", "sword_draw", false, false, new Segment("Equip_Sword_Off_Natural", 0f, 13f, 1f)),
        new Action("lsword_draw", "sword_draw", false, false, new Segment("Equip_Lsword_On_Natural", 0f, 32f, 1f)),
        new Action("lsword_draw_run", "sword_draw", false, false, new Segment("Equip_Lsword_On_Natural", 0f, 32f, 1f)),
        new Action("lsword_sheath", "sword_draw", false, false, new Segment("Equip_Lsword_Off_Natural", 0f, 13f, 1f)),
        new Action("lsword_sheath_run", "sword_sheath_run", false, false, new Segment("Equip_Lsword_Off_Run", 0f, 13f, 1f)),
        new Action("spear_draw", "sword_draw", false, false, new Segment("Equip_Spear_On_Natural", 0f, 32f, 1f)),
        new Action("spear_draw_run", "sword_draw", false, false, new Segment("Equip_Spear_On_Natural", 0f, 32f, 1f)),
        new Action("spear_sheath", "sword_draw", false, false, new Segment("Equip_Spear_Off_Natural", 0f, 13f, 1f)),
        new Action("spear_sheath_run", "sword_sheath_run", false, false, new Segment("Equip_Spear_Off_Run", 0f, 13f, 1f)),
        new Action("lsword_attack_01", "sword_attack_01", false, false, new Segment("Lsword_Attack_S1", 9f, 60f, 1f)),
        new Action("lsword_attack_02", "sword_attack_01", false, false, new Segment("Lsword_Attack_SF", 0f, 60f, 1f)),
        new Action("lsword_attack_run", "sword_attack_run", false, false, new Segment("Lsword_Attack_Dash", 0f, 42f, 1f)),
        new Action("spear_attack_01", "sword_attack_01", false, false, new Segment("Spear_Attack_S1", 0f, 21f, 1f)),
        new Action("spear_attack_02", "sword_attack_01", false, false, new Segment("Spear_Attack_S2", 0f, 21f, 1f)),
        new Action("spear_attack_03", "sword_attack_01", false, false, new Segment("Spear_Attack_S2", 0f, 21f, 1f)),
        new Action("spear_attack_04", "sword_attack_01", false, false, new Segment("Spear_Attack_S2", 0f, 21f, 1f)),
        new Action("spear_attack_05", "sword_attack_01", false, false, new Segment("Spear_Attack_SF", 0f, 41f, 1f)),
        new Action("spear_attack_run", "sword_attack_run", false, false, new Segment("Spear_Attack_Dash", 0f, 42f, 1f)),
        // AS 2404 使用完整单手疲劳片段：66 源帧，64 Hz 技能向上取整为 141 Tick。
        new Action("sword_charge_tired", "sword_charge_release", false, false, new Segment("Sword_Attack_Charge_Tired", 0f, 66f, 1f)),
        new Action("lsword_charge_start", "sword_charge_start", false, false, new Segment("Lsword_Charge", 0f, 60f, 1f), new Segment("Lsword_Charge_Wait", 0f, 2f, 1f)),
        new Action("lsword_charge_start_attack_02", "sword_charge_start", false, false, new Segment("Lsword_Charge", 0f, 60f, 1f), new Segment("Lsword_Charge_Wait", 0f, 2f, 1f)),
        new Action("lsword_charge_spin", "sword_charge_wait", true, false, new Segment("Lsword_Charge_Wait", 2f, 12f, 1f), new Segment("Lsword_Charge_Wait", 0f, 2f, 1f)),
        new Action("lsword_charge_finish", "sword_charge_release", false, false, new Segment("Lsword_Attack_Charge", 0f, 45f, 1f)),
        new Action("lsword_charge_tired", "sword_charge_release", false, false, new Segment("Lsword_Attack_Charge_Tired", 22f, 75f, 1f)),
        new Action("spear_charge_start", "sword_charge_start", false, true, new Segment("Spear_Charge", 0f, 30f, 1f)),
        new Action("spear_charge_start_attack_02", "sword_charge_start", false, true, new Segment("Spear_Charge_S2", 0f, 30f, 1f)),
        new Action("spear_charge_start_attack_03", "sword_charge_start", false, true, new Segment("Spear_Charge_S2", 0f, 30f, 1f)),
        new Action("spear_charge_start_attack_04", "sword_charge_start", false, true, new Segment("Spear_Charge_S2", 0f, 30f, 1f)),
        new Action("spear_charge_start_attack_05", "sword_charge_start", false, true, new Segment("Spear_Charge_SF", 0f, 30f, 1f)),
        new Action("spear_charge_wait", "sword_charge_wait", true, true, new Segment("Spear_Charge_Wait", 0f, 48f, 1f)),
        new Action("spear_charge_wait_sf", "sword_charge_wait", true, true, new Segment("Spear_Charge_Wait", 0f, 48f, 1f)),
        new Action("spear_charge_rush_1", "sword_charge_release", false, false, new Segment("Spear_Attack_Charge_Rush", 0f, 4f, 1f), new Segment("Spear_Attack_S1", 0f, 5f, 1f), new Segment("Spear_Attack_Just_Rush2", 0f, 5f, 1f), new Segment("Spear_Attack_S1", 0f, 5f, 1f), new Segment("Spear_Attack_Just_Rush2", 0f, 5f, 1f)),
        new Action("spear_charge_rush_2", "sword_charge_release", false, false, new Segment("Spear_Attack_Charge_Rush", 0f, 4f, 1f), new Segment("Spear_Attack_S1", 0f, 5f, 1f), new Segment("Spear_Attack_Just_Rush2", 0f, 5f, 1f), new Segment("Spear_Attack_S1", 0f, 5f, 1f), new Segment("Spear_Attack_Just_Rush2", 0f, 5f, 1f), new Segment("Spear_Attack_S1", 0f, 5f, 1f), new Segment("Spear_Attack_Just_Rush2", 0f, 5f, 1f), new Segment("Spear_Attack_S1", 0f, 5f, 1f), new Segment("Spear_Attack_Just_Rush2", 0f, 5f, 1f)),
        new Action("spear_charge_rush_3", "sword_charge_release", false, false, new Segment("Spear_Attack_Charge_Rush", 0f, 4f, 1f), new Segment("Spear_Attack_S1", 0f, 5f, 1f), new Segment("Spear_Attack_Just_Rush2", 0f, 5f, 1f), new Segment("Spear_Attack_S1", 0f, 5f, 1f), new Segment("Spear_Attack_Just_Rush2", 0f, 5f, 1f), new Segment("Spear_Attack_S1", 0f, 5f, 1f), new Segment("Spear_Attack_Just_Rush2", 0f, 5f, 1f), new Segment("Spear_Attack_S1", 0f, 5f, 1f), new Segment("Spear_Attack_Just_Rush2", 0f, 5f, 1f), new Segment("Spear_Attack_S1", 0f, 5f, 1f), new Segment("Spear_Attack_Just_Rush2", 0f, 5f, 1f), new Segment("Spear_Attack_S1", 0f, 5f, 1f), new Segment("Spear_Attack_Just_Rush2", 0f, 5f, 1f)),
        new Action("spear_charge_finish", "sword_charge_release", false, false, new Segment("Spear_Attack_SF", 0f, 41f, 1f)),
        // AS 2394/2501 的空体力分支依次使用 14..19、20..60，共 45 源帧（96 Tick）。
        new Action("spear_charge_tired", "spear_charge_finish", false, false, new Segment("Spear_Attack_Charge_Tired", 14f, 19f, 1f), new Segment("Spear_Attack_Charge_Tired", 20f, 60f, 1f)),
        new Action("lsword_jump_start", "sword_jump_start", false, false, new Segment("Lsword_Attack_Jump", 0f, 16f, 1f)),
        new Action("lsword_jump_dive", "sword_jump_dive", false, false, new Segment("Lsword_Attack_Jump", 17f, 39f, 1f)),
        new Action("lsword_jump_loop", "sword_jump_loop", true, false, new Segment("Lsword_Attack_Jump_Loop", 0f, 24f, 1f)),
        new Action("lsword_jump_land", "sword_jump_land", false, false, new Segment("Lsword_Attack_Jump_Land", 0f, 30f, 1f)),
        new Action("spear_jump_start", "sword_jump_start", false, false, new Segment("Spear_Attack_Jump_D30", 2f, 11f, 1f)),
        new Action("spear_jump_dive", "sword_jump_dive", false, false, new Segment("Spear_Attack_Jump_D30", 12f, 35f, 2f)),
        new Action("spear_jump_land", "sword_jump_land", false, false, new Segment("Spear_Attack_Jump_F_Ed", 0f, 32f, 1f)),
    };
}
