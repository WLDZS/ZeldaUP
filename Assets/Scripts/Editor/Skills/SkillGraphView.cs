using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using Zelda.Simulation.Configs;

namespace Zelda.Editor.Skills
{
    [Serializable]
    internal sealed class SkillNodeLayout
    {
        public string Key = "";
        public Vector2 Position = Vector2.zero;
    }

    /// <summary>连携图的编辑视图；所有配置和布局修改由窗口处理。</summary>
    internal sealed class SkillGraphView : VisualElement
    {
        public const string SkillDragKey = "Zelda.SkillKey";
        private const float NodeWidth = 180f;
        private const float NodeHeight = 82f;
        private const float PortY = 53f;
        private const float EdgeLabelWidth = 92f;
        private static readonly CustomStyleProperty<Color> SelectionColor = new CustomStyleProperty<Color>("--graph-selection-color");
        private static readonly CustomStyleProperty<Color> TextColor = new CustomStyleProperty<Color>("--graph-text-color");
        private static readonly CustomStyleProperty<Color> DisabledColor = new CustomStyleProperty<Color>("--graph-disabled-color");
        private static readonly CustomStyleProperty<Color> WarningColor = new CustomStyleProperty<Color>("--graph-warning-color");

        public event Action<string> NodeSelected;
        public event Action<string, int> TransitionSelected;
        public event Action<string, string> NodesConnected;
        public event Action<string, Vector2> NodeMoved;
        public event Action<string, Vector2> SkillDropped;
        public event Action<string> SkillOpened;

        private readonly VisualElement canvas;
        private readonly Dictionary<string, Vector2> positions = new Dictionary<string, Vector2>(StringComparer.Ordinal);
        private readonly Dictionary<string, VisualElement> nodes = new Dictionary<string, VisualElement>(StringComparer.Ordinal);
        private readonly Dictionary<string, VisualElement> inputs = new Dictionary<string, VisualElement>(StringComparer.Ordinal);
        private readonly Dictionary<string, VisualElement> outputs = new Dictionary<string, VisualElement>(StringComparer.Ordinal);
        private readonly List<Edge> edges = new List<Edge>();
        private string selectedNodeKey;
        private int selectedTransitionIndex = -1;
        private string connectionSource;
        private Vector2 connectionEnd;
        private bool connectionDragging;
        private float duplicateRight, duplicateBottom;
        private Color selectionColor, textColor, disabledColor, warningColor;

        private sealed class Edge
        {
            public string Source;
            public string Target;
            public int Index;
            public bool Completion;
            public Button Label;
        }

        private readonly struct Curve
        {
            public readonly Vector2 Start, Control1, Control2, End;

            public Curve(Vector2 start, Vector2 control1, Vector2 control2, Vector2 end)
            {
                Start = start;
                Control1 = control1;
                Control2 = control2;
                End = end;
            }

            public Vector2 At(float t)
            {
                float u = 1f - t;
                return u * u * u * Start + 3f * u * u * t * Control1
                    + 3f * u * t * t * Control2 + t * t * t * End;
            }
        }

        public SkillGraphView()
        {
            AddToClassList("skill-graph-view");
            var scroll = new ScrollView(ScrollViewMode.VerticalAndHorizontal);
            scroll.AddToClassList("skill-graph-scroll");
            canvas = new VisualElement { name = "skill-graph-canvas" };
            canvas.AddToClassList("skill-graph-canvas");
            canvas.generateVisualContent += DrawEdges;
            canvas.RegisterCallback<CustomStyleResolvedEvent>(OnCustomStyleResolved);
            canvas.RegisterCallback<PointerDownEvent>(OnCanvasPointerDown);
            canvas.RegisterCallback<DragUpdatedEvent>(OnDragUpdated);
            canvas.RegisterCallback<DragPerformEvent>(OnDragPerform);
            scroll.Add(canvas);
            Add(scroll);
            ResizeCanvas();
        }

        public void Bind(SkillGraphConfigData graph, IReadOnlyList<SkillNodeLayout> layouts,
            string selectedNodeKey, int selectedTransitionIndex = -1)
        {
            this.selectedNodeKey = selectedNodeKey;
            this.selectedTransitionIndex = selectedTransitionIndex;
            canvas.Clear();
            positions.Clear();
            nodes.Clear();
            inputs.Clear();
            outputs.Clear();
            edges.Clear();
            duplicateRight = duplicateBottom = 0f;

            if (graph?.Nodes != null)
            {
                for (int index = 0; index < graph.Nodes.Count; index++)
                {
                    SkillNodeData node = graph.Nodes[index];
                    if (node == null) continue;
                    string key = node.Key ?? "";
                    // The validator reports duplicate keys; the canvas can only identify the first.
                    if (positions.ContainsKey(key)) continue;
                    Vector2 position = DefaultPosition(index);
                    if (layouts != null)
                        foreach (SkillNodeLayout layout in layouts)
                            if (layout != null && layout.Key == key) { position = layout.Position; break; }
                    positions.Add(key, position);
                }

                var visited = new HashSet<string>(StringComparer.Ordinal);
                foreach (SkillNodeData node in graph.Nodes)
                {
                    if (node == null || !positions.ContainsKey(node.Key ?? "")) continue;
                    string source = node.Key ?? "";
                    if (!visited.Add(source)) continue;
                    if (node.Transitions != null)
                        for (int i = 0; i < node.Transitions.Count; i++)
                        {
                            SkillTransitionData transition = node.Transitions[i];
                            if (transition == null) continue;
                            AddEdge(source, transition.ToNodeKey ?? "", i, false, transition.Input);
                        }
                    if (!string.IsNullOrEmpty(node.OnCompletedNodeKey))
                        AddEdge(source, node.OnCompletedNodeKey, -1, true, null);
                }

                var displayed = new HashSet<string>(StringComparer.Ordinal);
                for (int index = 0; index < graph.Nodes.Count; index++)
                {
                    SkillNodeData node = graph.Nodes[index];
                    if (node == null) continue;
                    if (!displayed.Add(node.Key ?? ""))
                    {
                        AddDuplicateNode(node, DefaultPosition(index));
                        continue;
                    }
                    AddNode(node, graph.EntryNodeKey);
                }
            }

            if (connectionSource != null && !positions.ContainsKey(connectionSource)) ClearConnection();
            UpdateEdgeLabels();
            ResizeCanvas();
            canvas.MarkDirtyRepaint();
        }

        internal static Vector2 DefaultPosition(int index) => new Vector2(60f + index * 300f, 120f);

        private void AddDuplicateNode(SkillNodeData node, Vector2 position)
        {
            duplicateRight = Mathf.Max(duplicateRight, position.x + NodeWidth);
            duplicateBottom = Mathf.Max(duplicateBottom, position.y + NodeHeight);
            var element = new Box { tooltip = "节点 Key 重复：" + node.Key + "。请先修正配置。" };
            element.AddToClassList("skill-graph-node");
            element.AddToClassList("duplicate");
            element.style.translate = new Translate(position.x, position.y);
            var title = new Label("重复的节点 Key");
            title.AddToClassList("skill-graph-node-title");
            var label = new Label(node.Key) { pickingMode = PickingMode.Ignore };
            label.AddToClassList("skill-graph-node-name");
            element.Add(title);
            element.Add(label);
            canvas.Add(element);
        }

        private void AddNode(SkillNodeData node, string entryNodeKey)
        {
            string key = node.Key ?? "";
            var element = new Box { name = "skill-node", tooltip = key, usageHints = UsageHints.DynamicTransform };
            element.AddToClassList("skill-graph-node");
            if (selectedNodeKey == key && selectedTransitionIndex < 0) element.AddToClassList("selected");
            element.style.translate = new Translate(positions[key].x, positions[key].y);

            string title = string.IsNullOrEmpty(node.DisplayName) ? key : node.DisplayName;
            if (entryNodeKey == key) title += " · 入口";
            var header = new Label(title);
            header.AddToClassList("skill-graph-node-title");
            element.Add(header);
            var content = new VisualElement();
            content.AddToClassList("skill-graph-node-content");
            var input = new Label("●") { tooltip = "输入端口：连接一条转换线" };
            input.AddToClassList("skill-graph-port");
            input.AddManipulator(new PortManipulator(this, key, false));
            var body = new Label(string.IsNullOrEmpty(node.SkillKey) ? key + " · 空闲" : key + "\n" + node.SkillKey);
            body.AddToClassList("skill-graph-node-name");
            body.pickingMode = PickingMode.Ignore;
            var output = new Label("●") { tooltip = "输出端口：拖到目标或依次点击两个端口" };
            output.AddToClassList("skill-graph-port");
            if (connectionSource == key) output.AddToClassList("connecting");
            output.AddManipulator(new PortManipulator(this, key, true));
            content.Add(input);
            content.Add(body);
            content.Add(output);
            element.Add(content);
            element.AddManipulator(new NodeManipulator(this, key, node.SkillKey));

            nodes.Add(key, element);
            inputs.Add(key, input);
            outputs.Add(key, output);
            canvas.Add(element);
        }

        private void OnCustomStyleResolved(CustomStyleResolvedEvent evt)
        {
            Color fallback = canvas.resolvedStyle.color;
            textColor = evt.customStyle.TryGetValue(TextColor, out Color text) ? text : fallback;
            selectionColor = evt.customStyle.TryGetValue(SelectionColor, out Color selection) ? selection : fallback;
            disabledColor = evt.customStyle.TryGetValue(DisabledColor, out Color disabled) ? disabled : fallback;
            warningColor = evt.customStyle.TryGetValue(WarningColor, out Color warning) ? warning : fallback;
            canvas.MarkDirtyRepaint();
        }

        private void AddEdge(string source, string target, int index, bool completion, string input)
        {
            var edge = new Edge { Source = source, Target = target, Index = index, Completion = completion };
            edges.Add(edge);
            // Completion is a separate rule; selecting the curve opens its source node.
            if (completion) return;
            bool missing = string.IsNullOrWhiteSpace(target) || !positions.ContainsKey(target);
            bool selected = source == selectedNodeKey && index == selectedTransitionIndex;
            string label = string.IsNullOrEmpty(input) ? "输入未设置" : input;
            edge.Label = new Button(() => TransitionSelected?.Invoke(source, index))
            {
                text = (missing ? "缺失 · " : selected ? "● " : "") + label,
                tooltip = source + " → " + (string.IsNullOrEmpty(target) ? "（未设置）" : target)
                    + (missing ? "（目标节点不存在，点击编辑转换规则）" : "（点击编辑转换规则）"),
                usageHints = UsageHints.DynamicTransform
            };
            edge.Label.AddToClassList("skill-graph-edge");
            canvas.Add(edge.Label);
        }

        private void UpdateEdgeLabels()
        {
            foreach (Edge edge in edges)
            {
                if (edge.Label == null) continue;
                Vector2 midpoint = GetCurve(edge).At(0.5f);
                edge.Label.style.translate = new Translate(midpoint.x - EdgeLabelWidth * 0.5f, midpoint.y - 10f);
            }
        }

        private Curve GetCurve(Edge edge)
        {
            Vector2 source = positions[edge.Source];
            Vector2 target = default;
            bool targetExists = !string.IsNullOrWhiteSpace(edge.Target) && positions.TryGetValue(edge.Target, out target);
            if (!targetExists) target = source + new Vector2(270f, 0f);

            if (edge.Completion)
            {
                Vector2 start = source + new Vector2(NodeWidth / 2f, NodeHeight);
                Vector2 end = target + new Vector2(NodeWidth / 2f, NodeHeight);
                float bottom = Mathf.Max(start.y, end.y) + 70f + Mathf.Abs(start.x - end.x) * 0.08f;
                return new Curve(start, new Vector2(start.x, bottom), new Vector2(end.x, bottom), end);
            }

            Vector2 from = source + new Vector2(NodeWidth, PortY);
            Vector2 to = target + new Vector2(0f, PortY);
            // Separate labels for parallel edges (the Bézier midpoint moves 3/4 of this distance).
            float lane = edge.Index * 36f;
            if (edge.Source == edge.Target)
                return new Curve(from, from + new Vector2(90f, 120f + lane),
                    to + new Vector2(-90f, 120f + lane), to);
            if (to.x > from.x + 30f)
            {
                float reach = Mathf.Max(55f, (to.x - from.x) * 0.5f);
                return new Curve(from, from + new Vector2(reach, lane), to + new Vector2(-reach, lane), to);
            }
            float bend = Mathf.Max(from.y, to.y) + 100f + lane;
            return new Curve(from, new Vector2(from.x + 85f, bend), new Vector2(to.x - 85f, bend), to);
        }

        private void DrawEdges(MeshGenerationContext context)
        {
            Painter2D painter = context.painter2D;
            foreach (Edge edge in edges)
            {
                Curve curve = GetCurve(edge);
                bool selected = !edge.Completion && edge.Source == selectedNodeKey && edge.Index == selectedTransitionIndex;
                bool missing = string.IsNullOrWhiteSpace(edge.Target) || !positions.ContainsKey(edge.Target);
                painter.lineWidth = selected ? 3f : edge.Completion ? 1.5f : 2f;
                painter.strokeColor = missing ? warningColor : edge.Completion ? disabledColor : selected ? selectionColor : textColor;
                painter.BeginPath();
                painter.MoveTo(curve.Start);
                painter.BezierCurveTo(curve.Control1, curve.Control2, curve.End);
                painter.Stroke();
                Vector2 tip = curve.At(0.9f);
                Vector2 direction = tip - curve.At(0.86f);
                if (direction.sqrMagnitude > 0.001f)
                {
                    direction.Normalize();
                    Vector2 back = tip - direction * 9f;
                    Vector2 side = new Vector2(-direction.y, direction.x) * 4f;
                    painter.BeginPath();
                    painter.MoveTo(back + side);
                    painter.LineTo(tip);
                    painter.LineTo(back - side);
                    painter.Stroke();
                }
            }

            if (connectionSource != null && connectionDragging && positions.TryGetValue(connectionSource, out Vector2 position))
            {
                Vector2 start = position + new Vector2(NodeWidth, PortY);
                painter.lineWidth = 2f;
                painter.strokeColor = selectionColor;
                painter.BeginPath();
                painter.MoveTo(start);
                painter.BezierCurveTo(start + new Vector2(75f, 0f), connectionEnd - new Vector2(75f, 0f), connectionEnd);
                painter.Stroke();
            }
        }

        private void OnCanvasPointerDown(PointerDownEvent evt)
        {
            if (evt.button != 0 || evt.target != canvas) return;
            Vector2 point = canvas.WorldToLocal(evt.position);
            Edge closest = null;
            float closestDistance = 9f;
            foreach (Edge edge in edges)
            {
                Curve curve = GetCurve(edge);
                Vector2 previous = curve.Start;
                for (int i = 1; i <= 24; i++)
                {
                    Vector2 next = curve.At(i / 24f);
                    float distance = DistanceToSegment(point, previous, next);
                    if (distance < closestDistance) { closestDistance = distance; closest = edge; }
                    previous = next;
                }
            }
            if (closest != null)
            {
                ClearConnection();
                if (closest.Completion) NodeSelected?.Invoke(closest.Source);
                else TransitionSelected?.Invoke(closest.Source, closest.Index);
                evt.StopPropagation();
            }
            else ClearConnection();
        }

        private static float DistanceToSegment(Vector2 point, Vector2 start, Vector2 end)
        {
            Vector2 line = end - start;
            float lengthSquared = line.sqrMagnitude;
            if (lengthSquared == 0f) return Vector2.Distance(point, start);
            float t = Mathf.Clamp01(Vector2.Dot(point - start, line) / lengthSquared);
            return Vector2.Distance(point, start + line * t);
        }

        private void OnDragUpdated(DragUpdatedEvent evt)
        {
            if (!(DragAndDrop.GetGenericData(SkillDragKey) is string key) || string.IsNullOrEmpty(key)) return;
            DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
            evt.StopPropagation();
        }

        private void OnDragPerform(DragPerformEvent evt)
        {
            if (!(DragAndDrop.GetGenericData(SkillDragKey) is string key) || string.IsNullOrEmpty(key)) return;
            Vector2 point = canvas.WorldToLocal(evt.mousePosition);
            DragAndDrop.AcceptDrag();
            DragAndDrop.SetGenericData(SkillDragKey, null);
            SkillDropped?.Invoke(key, new Vector2(Mathf.Max(0f, point.x - NodeWidth / 2f), Mathf.Max(0f, point.y - NodeHeight / 2f)));
            evt.StopPropagation();
        }

        private void SetNodePosition(string key, Vector2 position)
        {
            positions[key] = position;
            if (nodes.TryGetValue(key, out VisualElement element)) element.style.translate = new Translate(position.x, position.y);
            UpdateEdgeLabels();
            ResizeCanvas();
            canvas.MarkDirtyRepaint();
        }

        private void ResizeCanvas()
        {
            float width = Mathf.Max(1440f, duplicateRight + 240f);
            float height = Mathf.Max(760f, duplicateBottom + 240f);
            foreach (Vector2 position in positions.Values)
            {
                width = Mathf.Max(width, position.x + NodeWidth + 240f);
                height = Mathf.Max(height, position.y + NodeHeight + 240f);
            }
            canvas.style.width = width;
            canvas.style.height = height;
        }

        private void StartConnection(string key, Vector2 worldPosition)
        {
            ClearConnection();
            connectionSource = key;
            connectionEnd = canvas.WorldToLocal(worldPosition);
            connectionDragging = true;
            if (outputs.TryGetValue(key, out VisualElement output)) output.AddToClassList("connecting");
            canvas.MarkDirtyRepaint();
        }

        private void UpdateConnection(Vector2 worldPosition)
        {
            connectionEnd = canvas.WorldToLocal(worldPosition);
            canvas.MarkDirtyRepaint();
        }

        private void FinishConnection(Vector2 worldPosition, bool dragged)
        {
            string source = connectionSource;
            foreach (var input in inputs)
                if (input.Value.worldBound.Contains(worldPosition))
                {
                    ClearConnection();
                    NodesConnected?.Invoke(source, input.Key);
                    return;
                }
            connectionDragging = false;
            if (dragged) ClearConnection();
            canvas.MarkDirtyRepaint();
        }

        private void ConnectInput(string key)
        {
            if (connectionSource == null) return;
            string source = connectionSource;
            ClearConnection();
            NodesConnected?.Invoke(source, key);
        }

        private void ClearConnection()
        {
            if (connectionSource != null && outputs.TryGetValue(connectionSource, out VisualElement output))
                output.RemoveFromClassList("connecting");
            connectionSource = null;
            connectionDragging = false;
            canvas.MarkDirtyRepaint();
        }

        private sealed class NodeManipulator : PointerManipulator
        {
            private readonly SkillGraphView view;
            private readonly string key, skillKey;
            private Vector2 pointerStart, nodeStart;
            private bool active, moved;

            public NodeManipulator(SkillGraphView view, string key, string skillKey)
            {
                this.view = view;
                this.key = key;
                this.skillKey = skillKey;
            }

            protected override void RegisterCallbacksOnTarget()
            {
                target.RegisterCallback<PointerDownEvent>(Down);
                target.RegisterCallback<PointerMoveEvent>(Move);
                target.RegisterCallback<PointerUpEvent>(Up);
                target.RegisterCallback<PointerCaptureOutEvent>(CaptureOut);
            }

            protected override void UnregisterCallbacksFromTarget()
            {
                target.UnregisterCallback<PointerDownEvent>(Down);
                target.UnregisterCallback<PointerMoveEvent>(Move);
                target.UnregisterCallback<PointerUpEvent>(Up);
                target.UnregisterCallback<PointerCaptureOutEvent>(CaptureOut);
            }

            private void Down(PointerDownEvent evt)
            {
                if (evt.button != 0 || active) return;
                if (evt.clickCount == 2 && !string.IsNullOrEmpty(skillKey))
                {
                    view.ClearConnection();
                    view.SkillOpened?.Invoke(skillKey);
                    evt.StopPropagation();
                    return;
                }
                pointerStart = evt.position;
                nodeStart = view.positions[key];
                active = true;
                moved = false;
                target.CapturePointer(evt.pointerId);
                target.BringToFront();
                evt.StopPropagation();
            }

            private void Move(PointerMoveEvent evt)
            {
                if (!active || !target.HasPointerCapture(evt.pointerId)) return;
                Vector2 delta = (Vector2)evt.position - pointerStart;
                if (delta.sqrMagnitude > 9f) moved = true;
                if (moved) view.SetNodePosition(key, new Vector2(Mathf.Max(0f, nodeStart.x + delta.x), Mathf.Max(0f, nodeStart.y + delta.y)));
                evt.StopPropagation();
            }

            private void Up(PointerUpEvent evt)
            {
                if (!active || evt.button != 0 || !target.HasPointerCapture(evt.pointerId)) return;
                active = false;
                target.ReleasePointer(evt.pointerId);
                view.ClearConnection();
                if (moved) view.NodeMoved?.Invoke(key, view.positions[key]);
                else view.NodeSelected?.Invoke(key);
                evt.StopPropagation();
            }

            private void CaptureOut(PointerCaptureOutEvent evt)
            {
                if (!active) return;
                active = false;
                // A parent callback can rebuild the canvas while this old node is being detached.
                if (view.nodes.TryGetValue(key, out VisualElement current) && ReferenceEquals(current, target))
                    view.SetNodePosition(key, nodeStart);
            }
        }

        private sealed class PortManipulator : PointerManipulator
        {
            private readonly SkillGraphView view;
            private readonly string key;
            private readonly bool output;
            private Vector2 start;
            private bool active;

            public PortManipulator(SkillGraphView view, string key, bool output)
            {
                this.view = view;
                this.key = key;
                this.output = output;
            }

            protected override void RegisterCallbacksOnTarget()
            {
                target.RegisterCallback<PointerDownEvent>(Down);
                target.RegisterCallback<PointerMoveEvent>(Move);
                target.RegisterCallback<PointerUpEvent>(Up);
                target.RegisterCallback<PointerCaptureOutEvent>(CaptureOut);
            }

            protected override void UnregisterCallbacksFromTarget()
            {
                target.UnregisterCallback<PointerDownEvent>(Down);
                target.UnregisterCallback<PointerMoveEvent>(Move);
                target.UnregisterCallback<PointerUpEvent>(Up);
                target.UnregisterCallback<PointerCaptureOutEvent>(CaptureOut);
            }

            private void Down(PointerDownEvent evt)
            {
                if (evt.button != 0) return;
                if (!output)
                {
                    view.ConnectInput(key);
                    evt.StopPropagation();
                    return;
                }
                start = evt.position;
                active = true;
                target.CapturePointer(evt.pointerId);
                view.StartConnection(key, start);
                evt.StopPropagation();
            }

            private void Move(PointerMoveEvent evt)
            {
                if (!active || !target.HasPointerCapture(evt.pointerId)) return;
                view.UpdateConnection(evt.position);
                evt.StopPropagation();
            }

            private void Up(PointerUpEvent evt)
            {
                if (!active || evt.button != 0 || !target.HasPointerCapture(evt.pointerId)) return;
                active = false;
                target.ReleasePointer(evt.pointerId);
                Vector2 end = evt.position;
                view.FinishConnection(end, (end - start).sqrMagnitude > 9f);
                evt.StopPropagation();
            }

            private void CaptureOut(PointerCaptureOutEvent evt)
            {
                if (!active) return;
                active = false;
                view.ClearConnection();
            }
        }
    }
}
