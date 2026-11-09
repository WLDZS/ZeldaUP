using System;
using System.Collections.Generic;
using System.Linq;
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
        private const float NodeWidth = 260f;
        private const float HeaderHeight = 30f, InfoHeight = 26f, RowHeight = 28f;
        private const float InputY = 1f + HeaderHeight + InfoHeight + RowHeight / 2f;
        private const float TransitionY = 1f + HeaderHeight + InfoHeight + RowHeight * 1.5f;
        private static readonly CustomStyleProperty<Color> SelectionColor = new CustomStyleProperty<Color>("--graph-selection-color");
        private static readonly CustomStyleProperty<Color> TextColor = new CustomStyleProperty<Color>("--graph-text-color");
        private static readonly CustomStyleProperty<Color> WarningColor = new CustomStyleProperty<Color>("--graph-warning-color");
        private static readonly CustomStyleProperty<Color> GridColor = new CustomStyleProperty<Color>("--graph-grid-color");
        private static readonly CustomStyleProperty<Color> EdgeColor = new CustomStyleProperty<Color>("--graph-edge-color");

        public event Action<string> NodeSelected;
        public event Action<string, int> TransitionSelected;
        public event Action<string, string> NodesConnected;
        public event Action<string, int, string> TransitionReconnected;
        public event Action<string, Rect> CompletionTargetRequested;
        public event Action<string, string> CompletionReconnected;
        public event Action<string, Vector2> NodeMoved;
        public event Action<string, Vector2> SkillDropped;
        public event Action<string> SkillOpened;

        private readonly VisualElement viewport, canvas;
        private Vector2 pan;
        private float zoom = 1f;
        private bool frameAllPending;
        private readonly Dictionary<string, Vector2> positions = new Dictionary<string, Vector2>(StringComparer.Ordinal);
        private readonly Dictionary<string, VisualElement> nodes = new Dictionary<string, VisualElement>(StringComparer.Ordinal);
        private readonly Dictionary<string, VisualElement> inputs = new Dictionary<string, VisualElement>(StringComparer.Ordinal);
        private readonly Dictionary<string, float> heights = new Dictionary<string, float>(StringComparer.Ordinal);
        private readonly HashSet<string> heads = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> skillNodes = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<Edge> edges = new List<Edge>();
        private string selectedNodeKey;
        private int selectedTransitionIndex = -1;
        private string connectionSource, entryNodeKey;
        private int connectionIndex = -1;
        private float connectionStartY;
        private VisualElement connectionPort;
        private Vector2 connectionEnd;
        private bool connectionDragging;
        private float duplicateRight, duplicateBottom;
        private Color selectionColor, textColor, warningColor, gridColor, edgeColor;

        private sealed class Edge
        {
            public string Source;
            public string Target;
            public int Index;
            public float SourceY;
            public bool Completion;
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

        private readonly struct EdgePath
        {
            public readonly Curve First, Middle, Last;
            public readonly int Count;

            public EdgePath(Curve curve) { First = Last = curve; Middle = default; Count = 1; }
            public EdgePath(Curve first, Curve middle, Curve last)
            { First = first; Middle = middle; Last = last; Count = 3; }

            public Curve Segment(int index) => index == 0 ? First : index == 1 ? Middle : Last;
        }

        public SkillGraphView()
        {
            AddToClassList("skill-graph-view");
            viewport = new VisualElement { name = "skill-graph-viewport", tooltip = "中键平移 · 滚轮缩放 · 左键拖动节点或连线" };
            viewport.AddToClassList("skill-graph-viewport");
            viewport.AddManipulator(new PanManipulator(this));
            viewport.RegisterCallback<GeometryChangedEvent>(_ =>
            {
                if (frameAllPending) FrameAll();
            });
            viewport.generateVisualContent += DrawGrid;
            viewport.RegisterCallback<CustomStyleResolvedEvent>(evt =>
            {
                evt.customStyle.TryGetValue(GridColor, out gridColor);
                viewport.MarkDirtyRepaint();
            });
            viewport.RegisterCallback<WheelEvent>(OnWheel, TrickleDown.TrickleDown);
            viewport.RegisterCallback<PointerDownEvent>(OnCanvasPointerDown);
            viewport.RegisterCallback<DragUpdatedEvent>(OnDragUpdated);
            viewport.RegisterCallback<DragPerformEvent>(OnDragPerform);
            canvas = new VisualElement { name = "skill-graph-canvas", usageHints = UsageHints.DynamicTransform };
            canvas.AddToClassList("skill-graph-canvas");
            canvas.generateVisualContent += DrawEdges;
            canvas.RegisterCallback<CustomStyleResolvedEvent>(OnCustomStyleResolved);
            canvas.style.transformOrigin = new TransformOrigin(Length.Percent(0), Length.Percent(0), 0);
            viewport.Add(canvas);
            Add(viewport);
            ResizeCanvas();
            UpdateViewTransform();
        }

        internal void FrameAll()
        {
            if (positions.Count == 0) return;
            Vector2 size = viewport.contentRect.size;
            if (!float.IsFinite(size.x) || !float.IsFinite(size.y) || size.x < 1f || size.y < 1f)
            {
                frameAllPending = true;
                return;
            }
            frameAllPending = false;
            Vector2 min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            Vector2 max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            foreach (var pair in positions)
            {
                min = Vector2.Min(min, pair.Value);
                max = Vector2.Max(max, pair.Value + new Vector2(NodeWidth, heights[pair.Key]));
            }
            Vector2 extent = max - min;
            zoom = Mathf.Clamp(Mathf.Min((size.x - 80f) / Mathf.Max(1f, extent.x),
                (size.y - 80f) / Mathf.Max(1f, extent.y)), .25f, 1f);
            pan = size * .5f - (min + max) * .5f * zoom;
            UpdateViewTransform();
        }

        private void OnWheel(WheelEvent evt)
        {
            if (panel.GetCapturingElement(PointerId.mousePointerId) != null) return;
            float next = Mathf.Clamp(zoom * Mathf.Exp(-evt.delta.y * .08f), .25f, 2f);
            if (next != zoom)
            {
                Vector2 mouse = viewport.WorldToLocal(evt.mousePosition);
                pan = mouse - (mouse - pan) * (next / zoom);
                zoom = next;
                UpdateViewTransform();
            }
            evt.StopPropagation();
        }

        private void UpdateViewTransform()
        {
            canvas.style.translate = new Translate(pan.x, pan.y);
            canvas.style.scale = new Scale(new Vector3(zoom, zoom, 1));
            canvas.MarkDirtyRepaint();
            viewport.MarkDirtyRepaint();
        }

        private void DrawGrid(MeshGenerationContext context)
        {
            Vector2 size = viewport.contentRect.size;
            if (size.x < 1 || size.y < 1) return;
            float spacing = 20f * zoom;
            while (spacing < 12f) spacing *= 5f;
            Color minor = gridColor; minor.a *= .06f;
            Color major = gridColor; major.a *= .12f;
            DrawGridLines(context.painter2D, size, spacing, minor);
            DrawGridLines(context.painter2D, size, spacing * 5f, major);
        }

        private void DrawGridLines(Painter2D painter, Vector2 size, float spacing, Color color)
        {
            painter.lineWidth = 1f;
            painter.strokeColor = color;
            painter.BeginPath();
            for (float x = Mathf.Repeat(pan.x, spacing); x < size.x; x += spacing)
            {
                painter.MoveTo(new Vector2(x, 0)); painter.LineTo(new Vector2(x, size.y));
            }
            for (float y = Mathf.Repeat(pan.y, spacing); y < size.y; y += spacing)
            {
                painter.MoveTo(new Vector2(0, y)); painter.LineTo(new Vector2(size.x, y));
            }
            painter.Stroke();
        }

        public void Bind(SkillGraphConfigData graph, IReadOnlyList<SkillNodeLayout> layouts,
            string selectedNodeKey, int selectedTransitionIndex = -1)
        {
            this.entryNodeKey = graph?.EntryNodeKey;
            this.selectedNodeKey = selectedNodeKey;
            this.selectedTransitionIndex = selectedTransitionIndex;
            canvas.Clear();
            positions.Clear();
            nodes.Clear();
            inputs.Clear();
            heights.Clear();
            heads.Clear();
            skillNodes.Clear();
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
                    heights.Add(key, GetNodeSize(node).y);
                    if (node.IsHead) heads.Add(key);
                    if (!string.IsNullOrEmpty(node.SkillKey)) skillNodes.Add(key);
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
                            if (transition != null)
                                edges.Add(new Edge { Source = source, Target = transition.ToNodeKey ?? "", Index = i,
                                    SourceY = TransitionY + i * RowHeight });
                        }
                    if (!string.IsNullOrEmpty(node.OnCompletedNodeKey)
                        && (skillNodes.Contains(node.OnCompletedNodeKey) || !positions.ContainsKey(node.OnCompletedNodeKey)))
                        edges.Add(new Edge { Source = source, Target = node.OnCompletedNodeKey, Index = -2,
                            Completion = true, SourceY = TransitionY + ((node.Transitions?.Count ?? 0) + 1) * RowHeight });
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
                    AddNode(node, graph);
                }
            }

            if (connectionSource != null && !positions.ContainsKey(connectionSource)) ClearConnection();
            ResizeCanvas();
            canvas.MarkDirtyRepaint();
        }

        internal static Vector2 DefaultPosition(int index) => new Vector2(60f + index * 380f, 120f);

        internal static Vector2 GetNodeSize(SkillNodeData node) => new Vector2(NodeWidth,
            2f + HeaderHeight + InfoHeight + RowHeight * (2 + (node?.Transitions?.Count ?? 0)
                + (HasCompletion(node) ? 1 : 0)));

        private static bool HasCompletion(SkillNodeData node) => node != null
            && (!string.IsNullOrEmpty(node.SkillKey) || !string.IsNullOrEmpty(node.OnCompletedNodeKey));

        private void AddDuplicateNode(SkillNodeData node, Vector2 position)
        {
            duplicateRight = Mathf.Max(duplicateRight, position.x + NodeWidth);
            duplicateBottom = Mathf.Max(duplicateBottom, position.y + GetNodeSize(node).y);
            var element = new Box { tooltip = "节点 Key 重复：" + node.Key + "。请先修正配置。" };
            element.AddToClassList("skill-graph-node");
            element.AddToClassList("duplicate");
            element.style.height = GetNodeSize(node).y;
            element.style.translate = new Translate(position.x, position.y);
            var title = new Label("重复的节点 Key");
            title.AddToClassList("skill-graph-node-title");
            var label = new Label(node.Key) { pickingMode = PickingMode.Ignore };
            label.AddToClassList("skill-graph-node-name");
            element.Add(title);
            element.Add(label);
            canvas.Add(element);
        }

        private void AddNode(SkillNodeData node, SkillGraphConfigData graph)
        {
            string key = node.Key ?? "";
            string NodeName(string target)
            {
                var definition = graph.Nodes.FirstOrDefault(value => value?.Key == target);
                return string.IsNullOrEmpty(definition?.DisplayName) ? target : definition.DisplayName;
            }
            var element = new Box { name = "skill-node", tooltip = key, usageHints = UsageHints.DynamicTransform };
            element.AddToClassList("skill-graph-node");
            if (selectedNodeKey == key && selectedTransitionIndex < 0) element.AddToClassList("selected");
            element.style.translate = new Translate(positions[key].x, positions[key].y);
            element.style.height = GetNodeSize(node).y;
            string title = string.IsNullOrEmpty(node.DisplayName) ? key : node.DisplayName;
            if (graph.EntryNodeKey == key) title += " · 入口";
            element.tooltip = title + "\n" + key;
            var header = new VisualElement(); header.AddToClassList("skill-graph-node-header");
            var titleLabel = new Label(title) { pickingMode = PickingMode.Ignore };
            titleLabel.AddToClassList("skill-graph-node-title"); header.Add(titleLabel);
            if (node.IsHead) { var badge = new Label("头") { tooltip = "连段起始节点", pickingMode = PickingMode.Ignore }; badge.AddToClassList("skill-graph-node-badge"); header.Add(badge); }
            if (node.IsTail) { var badge = new Label("尾") { tooltip = "连段结束节点", pickingMode = PickingMode.Ignore }; badge.AddToClassList("skill-graph-node-badge"); header.Add(badge); }
            element.Add(header);
            var info = new Label(string.IsNullOrEmpty(node.SkillKey) ? key + " · 空闲" : node.SkillKey);
            info.AddToClassList("skill-graph-node-info"); info.pickingMode = PickingMode.Ignore; element.Add(info);
            var inputRow = new VisualElement(); inputRow.AddToClassList("skill-graph-row");
            var input = new Label("●") { tooltip = "输入端口：连接转换" };
            input.AddToClassList("skill-graph-port"); input.AddManipulator(new PortManipulator(this, key, false, -1, InputY));
            inputRow.Add(input);
            var inputText = new Label("输入"); inputText.AddToClassList("skill-graph-row-text"); inputText.pickingMode = PickingMode.Ignore;
            inputRow.Add(inputText); element.Add(inputRow);
            if (node.Transitions != null)
                for (int i = 0; i < node.Transitions.Count; i++)
                {
                    int index = i;
                    var transition = node.Transitions[i];
                    string target = transition?.ToNodeKey ?? "";
                    bool missing = string.IsNullOrWhiteSpace(target) || !positions.ContainsKey(target);
                    var row = new VisualElement(); row.AddToClassList("skill-graph-row");
                    string name = transition?.Automatic == true ? "自动" : string.IsNullOrEmpty(transition?.Input) ? "未设置输入" : transition.Input;
                    var button = new Button(() => TransitionSelected?.Invoke(key, index))
                    { text = name + " → " + (missing ? "缺失: " : "") + (string.IsNullOrEmpty(target) ? "未设置" : NodeName(target)),
                        tooltip = NodeName(target) + " · " + target + "\n点击编辑转换，拖动右侧端口重连目标" };
                    button.AddToClassList("skill-graph-transition");
                    if (missing) button.AddToClassList("missing");
                    if (selectedNodeKey == key && selectedTransitionIndex == index) button.AddToClassList("selected");
                    row.Add(button);
                    var port = new Label("●") { tooltip = "拖到输入端口重连此转换" };
                    port.AddToClassList("skill-graph-port");
                    port.AddManipulator(new PortManipulator(this, key, true, index, TransitionY + index * RowHeight));
                    row.Add(port); element.Add(row);
                }
            var addRow = new VisualElement(); addRow.AddToClassList("skill-graph-row");
            var addText = new Label("新建转换"); addText.AddToClassList("skill-graph-row-text"); addText.pickingMode = PickingMode.Ignore;
            addRow.Add(addText);
            var output = new Label("●") { tooltip = "拖到输入端口新建转换" }; output.AddToClassList("skill-graph-port");
            output.AddManipulator(new PortManipulator(this, key, true, -1, TransitionY + (node.Transitions?.Count ?? 0) * RowHeight));
            addRow.Add(output); element.Add(addRow);
            if (HasCompletion(node))
            {
                string target = node.OnCompletedNodeKey ?? "";
                bool missing = !string.IsNullOrEmpty(target) && !positions.ContainsKey(target);
                var row = new VisualElement(); row.AddToClassList("skill-graph-row");
                var complete = new Button();
                complete.text = "完成 → " + (missing ? "缺失: " : "") + (string.IsNullOrEmpty(target) ? "无" : NodeName(target)) + " ▾";
                complete.tooltip = NodeName(target) + " · " + target + "\n选择完成目标，或拖动右侧端口重连";
                complete.clicked += () => CompletionTargetRequested?.Invoke(key, complete.worldBound);
                complete.AddToClassList("skill-graph-completion"); if (missing) complete.AddToClassList("missing");
                row.Add(complete);
                var port = new Label("●") { tooltip = "拖到输入端口设置完成目标" };
                port.AddToClassList("skill-graph-port");
                port.AddManipulator(new PortManipulator(this, key, true, -2, TransitionY + ((node.Transitions?.Count ?? 0) + 1) * RowHeight));
                row.Add(port); element.Add(row);
            }
            header.AddManipulator(new NodeManipulator(this, key, node.SkillKey, element));
            nodes.Add(key, element); inputs.Add(key, input); canvas.Add(element);
        }

        private void OnCustomStyleResolved(CustomStyleResolvedEvent evt)
        {
            Color fallback = canvas.resolvedStyle.color;
            textColor = evt.customStyle.TryGetValue(TextColor, out Color text) ? text : fallback;
            selectionColor = evt.customStyle.TryGetValue(SelectionColor, out Color selection) ? selection : fallback;
            warningColor = evt.customStyle.TryGetValue(WarningColor, out Color warning) ? warning : fallback;
            edgeColor = evt.customStyle.TryGetValue(EdgeColor, out Color edge) ? edge : textColor;
            canvas.MarkDirtyRepaint();
        }

        private EdgePath GetPath(Edge edge)
        {
            Vector2 source = positions[edge.Source];
            Vector2 target = default;
            bool targetExists = !string.IsNullOrWhiteSpace(edge.Target) && positions.TryGetValue(edge.Target, out target);
            if (!targetExists) target = source + new Vector2(270f, 0f);

            Vector2 from = source + new Vector2(NodeWidth - 11f, edge.SourceY);
            Vector2 to = target + new Vector2(11f, InputY);
            if (edge.Source != edge.Target && to.x > from.x + 30f)
            {
                float reach = Mathf.Clamp((to.x - from.x) * .45f, 24f, 140f);
                return new EdgePath(new Curve(from, from + new Vector2(reach, 0f), to - new Vector2(reach, 0f), to));
            }
            // Back links leave and enter horizontally, then travel outside both endpoint cards.
            float lane = edge.Completion ? 0f : (edge.Index % 4 + 1) * 6f;
            float clearance = 30f + lane;
            float targetHeight = targetExists ? heights[edge.Target] : InputY * 2f;
            float above = Mathf.Min(source.y, target.y) - clearance;
            float below = Mathf.Max(source.y + heights[edge.Source], target.y + targetHeight) + clearance;
            float bend = Mathf.Abs(from.y - above) + Mathf.Abs(to.y - above)
                < Mathf.Abs(from.y - below) + Mathf.Abs(to.y - below) ? above : below;
            float exit = Mathf.Max(source.x + NodeWidth, target.x + NodeWidth) + clearance;
            float enter = Mathf.Min(source.x, target.x) - clearance;
            var outerStart = new Vector2(exit - 14f, bend);
            var outerEnd = new Vector2(enter + 14f, bend);
            float span = (outerStart.x - outerEnd.x) / 3f;
            return new EdgePath(
                new Curve(from, new Vector2(exit, from.y), new Vector2(exit, bend), outerStart),
                new Curve(outerStart, outerStart - new Vector2(span, 0f), outerEnd + new Vector2(span, 0f), outerEnd),
                new Curve(outerEnd, new Vector2(enter, bend), new Vector2(enter, to.y), to));
        }

        private bool IsEdgeRelated(Edge edge) => !string.IsNullOrEmpty(selectedNodeKey)
            && (edge.Source == selectedNodeKey || edge.Target == selectedNodeKey);

        private bool IsEdgeVisible(Edge edge) =>
            (edge.Source != entryNodeKey && !heads.Contains(edge.Target))
            || IsEdgeRelated(edge);

        private int EdgeEmphasis(Edge edge)
        {
            if (selectedTransitionIndex >= 0)
                return edge.Source == selectedNodeKey && !edge.Completion && edge.Index == selectedTransitionIndex ? 2 : 0;
            return IsEdgeRelated(edge) ? 1 : 0;
        }

        private void DrawEdges(MeshGenerationContext context)
        {
            Painter2D painter = context.painter2D;
            float screenScale = Mathf.Lerp(.6f, 1f, Mathf.InverseLerp(.25f, 1f, zoom));
            painter.lineCap = LineCap.Round;
            painter.lineJoin = LineJoin.Round;
            // Keep contextual links behind incident links and the explicitly selected transition.
            for (int emphasis = 0; emphasis <= 2; emphasis++)
            foreach (Edge edge in edges)
            {
                if (!IsEdgeVisible(edge) || EdgeEmphasis(edge) != emphasis) continue;
                EdgePath path = GetPath(edge);
                bool missing = string.IsNullOrWhiteSpace(edge.Target) || !positions.ContainsKey(edge.Target);
                Color color = missing ? warningColor : emphasis > 0 ? selectionColor : edgeColor;
                color.a *= emphasis == 2 ? 1f : emphasis == 1 ? .8f : string.IsNullOrEmpty(selectedNodeKey) ? .38f : .14f;
                painter.lineWidth = (emphasis == 2 ? 2.2f : emphasis == 1 ? 1.5f : 1f) * screenScale / zoom;
                painter.strokeColor = color;
                painter.BeginPath();
                painter.MoveTo(path.First.Start);
                for (int segment = 0; segment < path.Count; segment++)
                {
                    Curve curve = path.Segment(segment);
                    painter.BezierCurveTo(curve.Control1, curve.Control2, curve.End);
                }
                painter.Stroke();
                Vector2 tip = path.Last.At(.85f);
                Vector2 direction = tip - path.Last.At(.81f);
                if (direction.sqrMagnitude > 0.001f)
                {
                    direction.Normalize();
                    Vector2 back = tip - direction * (6.5f * screenScale / zoom);
                    Vector2 side = new Vector2(-direction.y, direction.x) * (2.8f * screenScale / zoom);
                    painter.fillColor = color;
                    painter.BeginPath();
                    painter.MoveTo(tip);
                    painter.LineTo(back + side);
                    painter.LineTo(back - side);
                    painter.ClosePath();
                    painter.Fill();
                }
            }

            if (connectionSource != null && connectionDragging && positions.TryGetValue(connectionSource, out Vector2 position))
            {
                Vector2 start = position + new Vector2(NodeWidth - 11f, connectionStartY);
                painter.lineWidth = 2f / zoom;
                painter.strokeColor = selectionColor;
                painter.BeginPath();
                painter.MoveTo(start);
                painter.BezierCurveTo(start + new Vector2(75f, 0f), connectionEnd - new Vector2(75f, 0f), connectionEnd);
                painter.Stroke();
            }
        }

        private void OnCanvasPointerDown(PointerDownEvent evt)
        {
            if (evt.button != 0 || (evt.target != canvas && evt.target != viewport)) return;
            Vector2 point = canvas.WorldToLocal(evt.position);
            Edge closest = null;
            float closestDistance = 9f / zoom;
            for (int emphasis = 2; emphasis >= 0; emphasis--)
            foreach (Edge edge in edges)
            {
                if (!IsEdgeVisible(edge) || EdgeEmphasis(edge) != emphasis) continue;
                EdgePath path = GetPath(edge);
                for (int segment = 0; segment < path.Count; segment++)
                {
                    Curve curve = path.Segment(segment);
                    Vector2 previous = curve.Start;
                    for (int i = 1; i <= 24; i++)
                    {
                        Vector2 next = curve.At(i / 24f);
                        float distance = DistanceToSegment(point, previous, next);
                        if (distance < closestDistance) { closestDistance = distance; closest = edge; }
                        previous = next;
                    }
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
            SkillDropped?.Invoke(key, new Vector2(Mathf.Max(0f, point.x - NodeWidth / 2f), Mathf.Max(0f, point.y - InputY)));
            evt.StopPropagation();
        }

        private void SetNodePosition(string key, Vector2 position)
        {
            positions[key] = position;
            if (nodes.TryGetValue(key, out VisualElement element)) element.style.translate = new Translate(position.x, position.y);
            ResizeCanvas();
            canvas.MarkDirtyRepaint();
        }

        private void ResizeCanvas()
        {
            float width = Mathf.Max(1440f, duplicateRight + 240f);
            float height = Mathf.Max(760f, duplicateBottom + 240f);
            foreach (var pair in positions)
            {
                string key = pair.Key; Vector2 position = pair.Value;
                width = Mathf.Max(width, position.x + NodeWidth + 240f);
                height = Mathf.Max(height, position.y + heights[key] + 240f);
            }
            canvas.style.width = width;
            canvas.style.height = height;
        }

        private void StartConnection(string key, int index, float portY, VisualElement port, Vector2 worldPosition)
        {
            ClearConnection();
            connectionSource = key;
            connectionIndex = index;
            connectionStartY = portY;
            connectionPort = port;
            connectionEnd = canvas.WorldToLocal(worldPosition);
            connectionDragging = true;
            port.AddToClassList("connecting");
            canvas.MarkDirtyRepaint();
        }

        private void UpdateConnection(Vector2 worldPosition)
        {
            connectionEnd = canvas.WorldToLocal(worldPosition);
            canvas.MarkDirtyRepaint();
        }

        private void FinishConnection(Vector2 worldPosition, bool dragged)
        {
            string source = connectionSource; int index = connectionIndex;
            foreach (var input in inputs)
                if (input.Value.worldBound.Contains(worldPosition))
                {
                    ClearConnection();
                    if (index == -2) CompletionReconnected?.Invoke(source, input.Key);
                    else if (index < 0) NodesConnected?.Invoke(source, input.Key);
                    else TransitionReconnected?.Invoke(source, index, input.Key);
                    return;
                }
            connectionDragging = false;
            if (dragged) ClearConnection();
            canvas.MarkDirtyRepaint();
        }

        private void ConnectInput(string key)
        {
            if (connectionSource == null) return;
            string source = connectionSource; int index = connectionIndex;
            ClearConnection();
            if (index == -2) CompletionReconnected?.Invoke(source, key);
            else if (index < 0) NodesConnected?.Invoke(source, key);
            else TransitionReconnected?.Invoke(source, index, key);
        }

        private void ClearConnection()
        {
            connectionPort?.RemoveFromClassList("connecting");
            connectionPort = null;
            connectionSource = null;
            connectionIndex = -1;
            connectionDragging = false;
            canvas.MarkDirtyRepaint();
        }

        private sealed class PanManipulator : PointerManipulator
        {
            private readonly SkillGraphView view;
            private Vector2 pointerStart, panStart;
            private int pointerId;
            private bool active;

            public PanManipulator(SkillGraphView view) => this.view = view;

            protected override void RegisterCallbacksOnTarget()
            {
                target.RegisterCallback<PointerDownEvent>(Down, TrickleDown.TrickleDown);
                target.RegisterCallback<PointerMoveEvent>(Move, TrickleDown.TrickleDown);
                target.RegisterCallback<PointerUpEvent>(Up, TrickleDown.TrickleDown);
                target.RegisterCallback<PointerCaptureOutEvent>(CaptureOut);
                target.RegisterCallback<DetachFromPanelEvent>(Detach);
            }

            protected override void UnregisterCallbacksFromTarget()
            {
                Cancel();
                target.UnregisterCallback<PointerDownEvent>(Down, TrickleDown.TrickleDown);
                target.UnregisterCallback<PointerMoveEvent>(Move, TrickleDown.TrickleDown);
                target.UnregisterCallback<PointerUpEvent>(Up, TrickleDown.TrickleDown);
                target.UnregisterCallback<PointerCaptureOutEvent>(CaptureOut);
                target.UnregisterCallback<DetachFromPanelEvent>(Detach);
            }

            private void Down(PointerDownEvent evt)
            {
                if (active || evt.button != 2 || evt.pressedButtons != (1 << 2)) return;
                active = true;
                pointerId = evt.pointerId;
                pointerStart = evt.position;
                panStart = view.pan;
                target.CapturePointer(pointerId);
                evt.StopPropagation();
            }

            private void Move(PointerMoveEvent evt)
            {
                if (!active || !target.HasPointerCapture(evt.pointerId)) return;
                view.pan = panStart + ((Vector2)evt.position - pointerStart);
                view.UpdateViewTransform();
                evt.StopPropagation();
            }

            private void Up(PointerUpEvent evt)
            {
                if (!active || evt.button != 2 || evt.pointerId != pointerId) return;
                Cancel();
                evt.StopPropagation();
            }

            private void Cancel()
            {
                if (!active) return;
                active = false;
                if (target.HasPointerCapture(pointerId)) target.ReleasePointer(pointerId);
            }

            private void CaptureOut(PointerCaptureOutEvent evt) => active = false;
            private void Detach(DetachFromPanelEvent evt) => Cancel();
        }

        private sealed class NodeManipulator : PointerManipulator
        {
            private readonly SkillGraphView view;
            private readonly string key, skillKey;
            private readonly VisualElement node;
            private Vector2 pointerStart, nodeStart;
            private bool active, moved;

            public NodeManipulator(SkillGraphView view, string key, string skillKey, VisualElement node)
            {
                this.view = view;
                this.key = key;
                this.skillKey = skillKey;
                this.node = node;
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
                if (evt.button != 0 || active || evt.target is Button) return;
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
                node.BringToFront();
                evt.StopPropagation();
            }

            private void Move(PointerMoveEvent evt)
            {
                if (!active || !target.HasPointerCapture(evt.pointerId)) return;
                Vector2 delta = (Vector2)evt.position - pointerStart;
                if (delta.sqrMagnitude > 9f) moved = true;
                if (moved) view.SetNodePosition(key, new Vector2(Mathf.Max(0f, nodeStart.x + delta.x / view.zoom), Mathf.Max(0f, nodeStart.y + delta.y / view.zoom)));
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
                if (view.nodes.TryGetValue(key, out VisualElement current) && ReferenceEquals(current, node))
                    view.SetNodePosition(key, nodeStart);
            }
        }

        private sealed class PortManipulator : PointerManipulator
        {
            private readonly SkillGraphView view;
            private readonly string key;
            private readonly bool output;
            private readonly int index;
            private readonly float portY;
            private Vector2 start;
            private bool active;

            public PortManipulator(SkillGraphView view, string key, bool output, int index, float portY)
            {
                this.view = view;
                this.key = key;
                this.output = output;
                this.index = index;
                this.portY = portY;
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
                view.StartConnection(key, index, portY, target, start);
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
