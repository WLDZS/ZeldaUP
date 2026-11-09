using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using Zelda.Simulation.Configs;

namespace Zelda.Editor.Skills
{
    /// <summary>按音频片段、音调及装备变体计算完整声音范围。</summary>
    public static class SkillAudioWindow
    {
        public static int PreviewDuration(SkillConfigData skill) => Math.Max(1, Math.Max(skill.DurationTicks,
            skill.Modules.Where(module => module.Type == "Audio").Select(module => module.EndTick).DefaultIfEmpty(0).Max()));

        public static CueBinding[] Bindings(ActorCueView view, string key)
        {
            if (view == null || view.Library == null) return Array.Empty<CueBinding>();
            var bindings = new List<CueBinding> { view.Library.Find(key) };
            using var serialized = new SerializedObject(view);
            var variants = serialized.FindProperty("variants");
            for (int i = 0; i < variants.arraySize; i++)
            {
                var variant = variants.GetArrayElementAtIndex(i);
                if (variant.FindPropertyRelative("CueKey").stringValue == key)
                    bindings.Add(view.Library.Find(variant.FindPropertyRelative("VariantKey").stringValue));
            }
            return bindings.Where(binding => binding?.AudioClips?.Any(clip => clip != null) == true).Distinct().ToArray();
        }

        public static int DurationTicks(ActorCueView view, string key)
        {
            var bindings = Bindings(view, key);
            if (bindings.Length == 0) throw new InvalidOperationException($"音效 {key} 没有可用片段或装备变体。");
            double duration = 0;
            foreach (var binding in bindings)
            {
                if (binding.Pitch <= 0f) throw new InvalidOperationException($"音效 {binding.Key} 的音调必须大于零。");
                foreach (var clip in binding.AudioClips.Where(clip => clip != null))
                {
                    if (clip.frequency <= 0 || clip.samples <= 0) throw new InvalidOperationException($"音效片段 {clip.name} 时长无效。");
                    duration = Math.Max(duration, (double)clip.samples / clip.frequency / binding.Pitch);
                }
            }
            return Math.Max(1, (int)Math.Ceiling(duration * 64));
        }
    }
}
