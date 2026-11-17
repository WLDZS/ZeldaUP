using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

/// <summary>同一动作层的片段采样与连续切招混合；只保存仍参与显示的播放节点。</summary>
internal sealed class ConfiguredActionTrack
{
    private sealed class Motion
    {
        private readonly PlayableGraph graph;
        private readonly CharacterAnimSet settings;
        private readonly AnimationClip source;
        private readonly CharacterAnimSet.MotionRecipe recipe;
        private readonly Playable[] nodes;
        private readonly AnimationClip[] clips;
        private float phase, amount, angle, weaponAmount;

        public Playable Output => nodes[0];

        public Motion(PlayableGraph graph, CharacterAnimSet settings, AnimationClip clip, CharacterAnimSet.MotionRecipe recipe)
        {
            this.graph = graph;
            this.settings = settings;
            source = clip;
            this.recipe = recipe;
            int count = recipe.HasMotion ? recipe.Nodes.Length : 1;
            nodes = new Playable[count];
            clips = new AnimationClip[count];
            for (int i = 0; i < count; i++)
            {
                AnimationClip original = recipe.HasMotion ? recipe.Nodes[i].Clip : clip;
                if (original != null)
                {
                    clips[i] = settings.ResolveClip(original);
                    var playable = AnimationClipPlayable.Create(graph, clips[i]);
                    playable.SetSpeed(0d);
                    playable.SetApplyFootIK(false);
                    playable.SetApplyPlayableIK(false);
                    nodes[i] = playable;
                }
                else nodes[i] = AnimationMixerPlayable.Create(graph, recipe.Nodes[i].Children.Length);
            }
            if (recipe.HasMotion)
                for (int i = 0; i < count; i++)
                    if (clips[i] == null)
                        for (int c = 0; c < recipe.Nodes[i].Children.Length; c++)
                            graph.Connect(nodes[recipe.Nodes[i].Children[c].Node], 0, nodes[i], c);
        }

        public void Sample(float phase, float amount, float angle, float weaponAmount)
        {
            this.phase = phase; this.amount = amount; this.angle = angle; this.weaponAmount = weaponAmount;
            for (int i = 0; i < nodes.Length; i++)
            {
                if (clips[i] != null)
                {
                    nodes[i].SetTime((double)phase * clips[i].length);
                    continue;
                }
                var node = recipe.Nodes[i];
                float value = node.BlendParameter == "SkillMoveAmount" ? amount
                    : node.BlendParameter == "SkillMoveAngle" ? angle : weaponAmount;
                var children = node.Children;
                for (int c = 0; c < children.Length; c++) nodes[i].SetInputWeight(c, 0f);
                if (value <= children[0].Threshold) nodes[i].SetInputWeight(0, 1f);
                else if (value >= children[children.Length - 1].Threshold) nodes[i].SetInputWeight(children.Length - 1, 1f);
                else
                    for (int c = 1; c < children.Length; c++)
                        if (value < children[c].Threshold)
                        {
                            float weight = Mathf.InverseLerp(children[c - 1].Threshold, children[c].Threshold, value);
                            nodes[i].SetInputWeight(c - 1, 1f - weight);
                            nodes[i].SetInputWeight(c, weight);
                            break;
                        }
            }
        }

        public Motion Copy()
        {
            var result = new Motion(graph, settings, source, recipe);
            result.Sample(phase, amount, angle, weaponAmount);
            return result;
        }

        public void UpdateParameters(float amount, float angle, float weaponAmount)
        {
            Sample(phase, amount, angle, weaponAmount);
        }

        public void Destroy()
        {
            for (int i = nodes.Length - 1; i >= 0; i--) graph.DestroyPlayable(nodes[i]);
        }
    }

    private sealed class Entry
    {
        public Motion Motion;
        public float Weight, From, Elapsed, Duration;
        public bool Fading, Exiting;
    }

    private readonly PlayableGraph graph;
    private readonly CharacterAnimSet settings;
    private readonly List<Entry> entries = new List<Entry>();
    private readonly AnimationMixerPlayable mixer;
    private Entry current;
    private int outputCount;

    public Playable Output => mixer;
    public bool HasPose => entries.Count != 0;
    public float Coverage { get; private set; }

    public ConfiguredActionTrack(PlayableGraph graph, CharacterAnimSet settings)
    {
        this.graph = graph;
        this.settings = settings;
        mixer = AnimationMixerPlayable.Create(graph, 0);
    }

    public int ReserveOutput()
    {
        int port = outputCount++;
        mixer.SetOutputCount(outputCount);
        return port;
    }

    public void Play(AnimationClip clip, CharacterAnimSet.MotionRecipe recipe, float blendTime, bool snap, float sourceCoverage)
    {
        bool immediate = snap || blendTime <= 0f;
        if (immediate) Clear();
        sourceCoverage = entries.Count == 0 ? 0f : Mathf.Clamp01(sourceCoverage);
        foreach (var entry in entries)
        {
            // 再次切招不能延长更早片段的退出寿命，否则连续打断会永久保留旧子图。
            float remaining = entry.Fading && entry.Exiting ? entry.Duration - entry.Elapsed : blendTime;
            entry.From = entry.Weight * sourceCoverage;
            entry.Duration = Mathf.Min(remaining, blendTime);
            entry.Elapsed = 0f;
            entry.Fading = entry.Exiting = true;
        }
        current = new Entry
        {
            Motion = new Motion(graph, settings, clip, recipe), Weight = immediate ? 1f : 0f,
            Duration = blendTime, Fading = !immediate
        };
        entries.Add(current);
        mixer.SetInputCount(entries.Count);
        graph.Connect(current.Motion.Output, 0, mixer, entries.Count - 1);
        mixer.SetInputWeight(entries.Count - 1, current.Weight);
        Coverage = immediate ? 1f : sourceCoverage;
    }

    public void Sample(float phase, float amount, float angle, float weaponAmount)
    {
        current.Motion.Sample(phase, amount, angle, weaponAmount);
    }

    public void UpdateParameters(float amount, float angle, float weaponAmount)
    {
        foreach (var entry in entries) entry.Motion.UpdateParameters(amount, angle, weaponAmount);
    }

    public void CopyPoseFrom(ConfiguredActionTrack source)
    {
        Clear();
        foreach (var entry in source.entries)
        {
            var copy = new Entry { Motion = entry.Motion.Copy(), Weight = entry.Weight };
            entries.Add(copy);
            if (entry == source.current) current = copy;
        }
        mixer.SetInputCount(entries.Count);
        for (int i = 0; i < entries.Count; i++)
        {
            graph.Connect(entries[i].Motion.Output, 0, mixer, i);
            mixer.SetInputWeight(i, entries[i].Weight);
        }
        Coverage = source.Coverage;
    }

    public void Advance(float deltaTime)
    {
        bool reconnect = false;
        float total = 0f;
        for (int i = entries.Count - 1; i >= 0; i--)
        {
            var entry = entries[i];
            if (entry.Fading)
            {
                entry.Elapsed += Mathf.Max(0f, deltaTime);
                float t = entry.Duration <= 0f ? 1f : Mathf.Clamp01(entry.Elapsed / entry.Duration);
                entry.Weight = entry.Exiting ? entry.From * (1f - t) : t;
                if (t >= 1f && !entry.Exiting) entry.Fading = false;
            }
            if (entry != current && entry.Fading && (entry.Elapsed >= entry.Duration || entry.Weight < 0.0001f))
            {
                graph.Disconnect(mixer, i);
                entry.Motion.Destroy();
                entries.RemoveAt(i);
                reconnect = true;
            }
            else total += entry.Weight;
        }
        if (reconnect)
        {
            for (int i = 0; i < mixer.GetInputCount(); i++) graph.Disconnect(mixer, i);
            mixer.SetInputCount(entries.Count);
            for (int i = 0; i < entries.Count; i++) graph.Connect(entries[i].Motion.Output, 0, mixer, i);
        }
        Coverage = Mathf.Clamp01(total);
        for (int i = 0; i < entries.Count; i++)
        {
            entries[i].Weight = total > 0f ? entries[i].Weight / total : entries[i] == current ? 1f : 0f;
            mixer.SetInputWeight(i, entries[i].Weight);
        }
    }

    public void Clear()
    {
        for (int i = 0; i < entries.Count; i++) graph.Disconnect(mixer, i);
        foreach (var entry in entries) entry.Motion.Destroy();
        entries.Clear();
        mixer.SetInputCount(0);
        current = null;
        Coverage = 0f;
    }
}
