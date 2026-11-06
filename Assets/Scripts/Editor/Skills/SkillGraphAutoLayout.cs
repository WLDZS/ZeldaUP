using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Zelda.Simulation.Configs;

namespace Zelda.Editor.Skills
{
    /// <summary>根据入口分支组织泳道；仅生成编辑器布局，不修改图定义。</summary>
    internal static class SkillGraphAutoLayout
    {
        public static List<SkillNodeLayout> Create(SkillGraphConfigData graph)
        {
            var result = new List<SkillNodeLayout>();
            if (graph?.Nodes == null) return result;
            var nodes = new Dictionary<string, SkillNodeData>(StringComparer.Ordinal);
            foreach (SkillNodeData node in graph.Nodes)
                if (node != null && !string.IsNullOrEmpty(node.Key) && !nodes.ContainsKey(node.Key)) nodes.Add(node.Key, node);
            if (nodes.Count == 0) return result;

            string entry = graph.EntryNodeKey;
            var roots = new List<string>();
            foreach (SkillNodeData node in graph.Nodes)
                if (node != null && node.IsHead && !string.IsNullOrEmpty(node.Key) && nodes.ContainsKey(node.Key) && !roots.Contains(node.Key))
                    roots.Add(node.Key);
            var rootSet = new HashSet<string>(roots, StringComparer.Ordinal);
            var branches = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            foreach (string root in roots)
            {
                var branch = new List<string>(); var seen = new HashSet<string>(StringComparer.Ordinal);
                var queue = new Queue<string>(); queue.Enqueue(root);
                while (queue.Count != 0)
                {
                    string key = queue.Dequeue();
                    if (!seen.Add(key) || key == entry || (key != root && rootSet.Contains(key)) || !nodes.TryGetValue(key, out SkillNodeData node)) continue;
                    branch.Add(key);
                    if (node.IsTail) continue;
                    if (node.Transitions != null)
                        foreach (SkillTransitionData edge in node.Transitions)
                            if (edge != null && !string.IsNullOrEmpty(edge.ToNodeKey)) queue.Enqueue(edge.ToNodeKey);
                    if (!string.IsNullOrEmpty(node.OnCompletedNodeKey)) queue.Enqueue(node.OnCompletedNodeKey);
                }
                branches.Add(root, branch);
            }
            // 入口不作为分支可达目标；多节点独立分支先排，跨链入口靠后。
            var occurrence = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var branch in branches.Values)
                foreach (string key in branch) occurrence[key] = occurrence.TryGetValue(key, out int count) ? count + 1 : 1;
            var orderedRoots = roots.OrderByDescending(root => branches[root].Count(key => occurrence[key] == 1)).ToArray();
            var placed = new HashSet<string>(StringComparer.Ordinal);
            float startX = 40f;
            if (entry != null && nodes.TryGetValue(entry, out SkillNodeData start))
            {
                result.Add(new SkillNodeLayout { Key = entry, Position = new Vector2(40f, 40f) });
                placed.Add(entry); startX += SkillGraphView.GetNodeSize(start).x + 100f;
            }
            float y = 40f;
            foreach (string root in orderedRoots)
            {
                float x = startX, height = 0f; bool any = false;
                foreach (string key in branches[root])
                {
                    if (!placed.Add(key)) continue;
                    SkillNodeData node = nodes[key]; Vector2 size = SkillGraphView.GetNodeSize(node);
                    result.Add(new SkillNodeLayout { Key = key, Position = new Vector2(x, y) });
                    x += size.x + 100f; height = Mathf.Max(height, size.y); any = true;
                }
                if (any) y += height + 90f;
            }
            // 无入口或不可达节点也能编辑；每节点只出现一次。
            foreach (SkillNodeData node in graph.Nodes)
            {
                if (node == null || string.IsNullOrEmpty(node.Key) || !nodes.ContainsKey(node.Key) || !placed.Add(node.Key)) continue;
                result.Add(new SkillNodeLayout { Key = node.Key, Position = new Vector2(startX, y) });
                y += SkillGraphView.GetNodeSize(node).y + 90f;
            }
            return result;
        }
    }
}
