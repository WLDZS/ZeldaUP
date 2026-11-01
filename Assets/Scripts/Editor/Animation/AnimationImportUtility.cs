using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>角色动画导入共用的曲线压缩与骨架路径匹配。</summary>
public static class AnimationImportUtility
{
    public static void ReduceConstantCurves(AnimationClip clip)
    {
        var bindings = new List<EditorCurveBinding>();
        var curves = new List<AnimationCurve>();
        foreach (var binding in AnimationUtility.GetCurveBindings(clip))
        {
            var curve = AnimationUtility.GetEditorCurve(clip, binding);
            var keys = curve.keys;
            if (keys.Length <= 2 || keys.Max(k => k.value) - keys.Min(k => k.value) > 1e-6f) continue;
            float value = curve.Evaluate(0);
            var constant = new AnimationCurve(new Keyframe(0, value), new Keyframe(clip.length, value))
                { preWrapMode = curve.preWrapMode, postWrapMode = curve.postWrapMode };
            for (int frame = 0; frame <= Mathf.RoundToInt(clip.length * clip.frameRate); frame++)
                if (Mathf.Abs(curve.Evaluate(frame / clip.frameRate) - constant.Evaluate(frame / clip.frameRate)) > 1e-6f)
                    throw new InvalidDataException("Constant curve reduction changed the animation: " + clip.name);
            bindings.Add(binding);
            curves.Add(constant);
        }
        AnimationUtility.SetEditorCurves(clip, bindings.ToArray(), curves.ToArray());
    }

    public static void MatchBindingRoot(AnimationClip clip, GameObject root, bool includeInactive)
    {
        var bindings = AnimationUtility.GetCurveBindings(clip).Where(b => b.type == typeof(Transform)).ToArray();
        bool Matches(string path) => string.IsNullOrEmpty(path) || root.transform.Find(path) != null;
        if (bindings.All(b => Matches(b.path))) return;
        var first = bindings.First(b => !Matches(b.path));
        var paths = root.GetComponentsInChildren<Transform>(includeInactive)
            .Select(t => AnimationUtility.CalculateTransformPath(t, root.transform));
        foreach (string candidate in paths.Where(p => p.EndsWith("/" + first.path, StringComparison.Ordinal)))
        {
            string prefix = candidate.Substring(0, candidate.Length - first.path.Length);
            string Map(string original) => original.Length == 0 ? prefix.TrimEnd('/') : prefix + original;
            if (!bindings.All(b => Matches(Map(b.path)))) continue;
            var curves = bindings.Select(b => AnimationUtility.GetEditorCurve(clip, b)).ToArray();
            AnimationUtility.SetEditorCurves(clip, bindings, new AnimationCurve[bindings.Length]);
            var mapped = bindings.Select(b => { b.path = Map(b.path); return b; }).ToArray();
            AnimationUtility.SetEditorCurves(clip, mapped, curves);
            return;
        }
        throw new InvalidDataException("Animation binding paths do not match the shared rig: " + clip.name + " / " + first.path);
    }
}
