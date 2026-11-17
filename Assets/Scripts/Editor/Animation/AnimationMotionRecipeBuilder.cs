using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>把实际使用的一维动作混合固化为运行时数据，不生成 Animator 动作状态。</summary>
public static class AnimationMotionRecipeBuilder
{
    public static CharacterAnimSet.MotionRecipe Clip(AnimationClip clip) => new CharacterAnimSet.MotionRecipe
    {
        Nodes = new[] { new CharacterAnimSet.MotionNode { Clip = clip } }
    };

    public static CharacterAnimSet.MotionRecipe Blend(string parameter,
        params (float Threshold, CharacterAnimSet.MotionRecipe Motion)[] children)
    {
        var nodes = new List<CharacterAnimSet.MotionNode> { default };
        var links = new CharacterAnimSet.MotionChild[children.Length];
        for (int i = 0; i < children.Length; i++)
        {
            int offset = nodes.Count;
            if (!children[i].Motion.HasMotion) throw new InvalidOperationException("混合子节点没有动作。");
            links[i] = new CharacterAnimSet.MotionChild { Node = offset, Threshold = children[i].Threshold };
            foreach (var source in children[i].Motion.Nodes)
            {
                var node = source;
                if (source.Children != null)
                    node.Children = source.Children.Select(child => new CharacterAnimSet.MotionChild
                    { Node = child.Node + offset, Threshold = child.Threshold }).ToArray();
                nodes.Add(node);
            }
        }
        nodes[0] = new CharacterAnimSet.MotionNode { BlendParameter = parameter, Children = links };
        return new CharacterAnimSet.MotionRecipe { Nodes = nodes.ToArray() };
    }

    public static CharacterAnimSet.MotionRecipe FromMotion(Motion motion)
    {
        if (motion is AnimationClip clip) return Clip(clip);
        if (!(motion is BlendTree tree) || tree.blendType != BlendTreeType.Simple1D)
            throw new InvalidOperationException("动作迁移只支持片段和当前使用的 Simple1D 混合：" + (motion != null ? motion.name : "空动作"));
        foreach (var child in tree.children)
            if (child.timeScale != 1f || child.cycleOffset != 0f || child.mirror)
                throw new InvalidOperationException("动作混合包含尚未使用的倍率、偏移或镜像：" + tree.name);
        return Blend(tree.blendParameter, tree.children.Select(child => (child.threshold, FromMotion(child.motion))).ToArray());
    }
}
