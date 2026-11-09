using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using Zelda.Simulation.Configs;

namespace Zelda.Editor.Skills
{
    /// <summary>编辑整数 Tick 窗口；拖动期间只预览，释放时由窗口记录一次 Undo。</summary>
    internal sealed class SkillTimelineView : VisualElement
    {
        private const float LabelWidth = 120, RowHeight = 28, GroupHeight = 18, RulerHeight = 28;
        private static readonly CustomStyleProperty<Color> SelectionColor = new("--timeline-selection");
        private static readonly CustomStyleProperty<Color> ModuleColor = new("--timeline-module");
        private static readonly CustomStyleProperty<Color> GridColor = new("--timeline-grid");
        private Color selectionColor, moduleColor, gridColor;
        private IReadOnlyList<SkillModuleData> modules = Array.Empty<SkillModuleData>();
        private readonly List<(SkillModuleGroup Group, int ModuleIndex, float Y, int Ordinal)> rows = new();
        private readonly VisualElement trackLabels = new() { name = "timelineLabels", pickingMode = PickingMode.Ignore };
        private int duration = 1, skillDuration = 1, selected = -1;
        private int dragged = -1, pointerId, originalStart, originalEnd, previewStart, previewEnd, dragMode;
        private float pointerStart;
        private int playhead;
        private bool scrubbing;

        public event Action<int> ModuleSelected;
        public event Action<int, int, int> WindowChanged;
        public event Action<int> TickSelected;

        public SkillTimelineView()
        {
            AddToClassList("skill-timeline");
            trackLabels.AddToClassList("skill-timeline-labels");
            trackLabels.style.width = LabelWidth;
            Add(trackLabels);
            tooltip = "拖动标尺预览技能；拖动条带或两端调整窗口，时间吸附到整数 Tick。特效与音效条带均为完整播放范围，终点后停止。";
            generateVisualContent += Draw;
            RegisterCallback<CustomStyleResolvedEvent>(evt =>
            {
                selectionColor = evt.customStyle.TryGetValue(SelectionColor, out var selection) ? selection : resolvedStyle.color;
                moduleColor = evt.customStyle.TryGetValue(ModuleColor, out var module) ? module : resolvedStyle.color;
                gridColor = evt.customStyle.TryGetValue(GridColor, out var grid) ? grid : resolvedStyle.color;
                MarkDirtyRepaint();
            });
            RegisterCallback<PointerDownEvent>(OnPointerDown);
            RegisterCallback<PointerMoveEvent>(OnPointerMove);
            RegisterCallback<PointerUpEvent>(OnPointerUp);
            RegisterCallback<PointerCaptureOutEvent>(_ => { dragged = -1; scrubbing = false; MarkDirtyRepaint(); });
        }

        public void Bind(SkillConfigData config, int selectedIndex)
        {
            modules = config.Modules;
            skillDuration = Mathf.Max(1, config.DurationTicks);
            duration = SkillAudioWindow.PreviewDuration(config);
            selected = selectedIndex;
            rows.Clear();
            float y = RulerHeight;
            foreach (SkillModuleGroup group in SkillEditorWindow.ModuleGroups)
            {
                int ordinal = 0;
                for (int i = 0; i < modules.Count; i++)
                {
                    if (modules[i].GetGroup() != group) continue;
                    if (ordinal == 0) { rows.Add((group, -1, y, 0)); y += GroupHeight; }
                    rows.Add((group, i, y, ++ordinal)); y += RowHeight;
                }
            }
            style.height = Mathf.Max(RulerHeight + RowHeight, y);
            trackLabels.Clear();
            foreach (var row in rows)
            {
                var module = row.ModuleIndex < 0 ? null : modules[row.ModuleIndex];
                string title = module == null ? SkillEditorWindow.ModuleGroupName(row.Group) : SkillEditorWindow.ModuleName(module.Type);
                if (module != null && (module.Type == "Vfx" || module.Type == "Audio") && !string.IsNullOrEmpty(module.CueKey))
                    title += " · " + module.CueKey;
                var label = new Label(title) { pickingMode = PickingMode.Ignore };
                label.AddToClassList("skill-timeline-track-label");
                label.style.top = row.Y;
                label.style.height = row.ModuleIndex < 0 ? GroupHeight : RowHeight;
                trackLabels.Add(label);
            }
            MarkDirtyRepaint();
        }

        public void Select(int index) { selected = index; MarkDirtyRepaint(); }
        public void SetPlayhead(int tick) { playhead = Mathf.Clamp(tick, 0, duration); MarkDirtyRepaint(); }
        private void Scrub(float x)
        {
            SetPlayhead(Mathf.RoundToInt((x - LabelWidth) / TrackWidth * duration));
            TickSelected?.Invoke(playhead);
        }
        private float TrackWidth => Mathf.Max(1, contentRect.width - LabelWidth - 12);
        private float X(int tick) => LabelWidth + (float)tick / duration * TrackWidth;

        private void Draw(MeshGenerationContext context)
        {
            if (contentRect.width <= LabelWidth || contentRect.height < 1) return;
            var painter = context.painter2D;
            Color text = resolvedStyle.color;
            float fontSize = Mathf.Max(12, resolvedStyle.fontSize);
            float drawFontSize = fontSize * scaledPixelsPerPoint;
            float tickSpacing = Mathf.Max(48, duration.ToString().Length * fontSize * .6f + 16);
            int step = Mathf.Max(1, Mathf.CeilToInt(duration / Mathf.Max(1, TrackWidth / tickSpacing)));
            painter.lineWidth = 1;
            void DrawTick(int tick, bool label)
            {
                float x = X(tick);
                painter.strokeColor = gridColor;
                painter.BeginPath(); painter.MoveTo(new Vector2(x, RulerHeight - 4));
                painter.LineTo(new Vector2(x, contentRect.height)); painter.Stroke();
                if (!label) return;
                string value = tick.ToString();
                float width = value.Length * fontSize * .6f;
                float left = Mathf.Clamp(x - width * .5f, LabelWidth, Mathf.Max(LabelWidth, contentRect.width - width));
                context.DrawText(value, new Vector2(left, (RulerHeight - fontSize) * .5f), drawFontSize, text, null);
            }
            for (int tick = 0; tick < duration; tick += step)
            {
                DrawTick(tick, tick == 0 || X(duration) - X(tick) >= tickSpacing);
                if (duration - tick <= step) break;
            }
            DrawTick(duration, true);
            if (skillDuration < duration)
            {
                float x = X(skillDuration);
                painter.lineWidth = 2;
                painter.strokeColor = moduleColor;
                painter.BeginPath(); painter.MoveTo(new Vector2(x, RulerHeight));
                painter.LineTo(new Vector2(x, contentRect.height)); painter.Stroke();
                float labelX = Mathf.Clamp(x + 4, LabelWidth, Mathf.Max(LabelWidth, contentRect.width - fontSize * 4));
                context.DrawText("动作结束", new Vector2(labelX, RulerHeight + 2), drawFontSize, text, null);
                painter.lineWidth = 1;
            }
            context.DrawText("Tick", new Vector2(8, (RulerHeight - fontSize) * .5f), drawFontSize, text, null);
            foreach (var row in rows)
            {
                float y = row.Y;
                int i = row.ModuleIndex;
                if (i < 0)
                {
                    painter.strokeColor = gridColor;
                    painter.BeginPath(); painter.MoveTo(new Vector2(0, y + GroupHeight - 1));
                    painter.LineTo(new Vector2(contentRect.width, y + GroupHeight - 1)); painter.Stroke();
                    continue;
                }
                var module = modules[i];
                int start = dragged == i ? previewStart : module.StartTick;
                int end = dragged == i ? previewEnd : module.EndTick;
                float left = X(Mathf.Clamp(start, 0, duration)), right = X(Mathf.Clamp(end, 0, duration));
                float barHeight = RowHeight - 8, top = y + (RowHeight - barHeight) * .5f;
                Color color = module.Type switch
                {
                    "Vfx" => Color.Lerp(moduleColor, selectionColor, .6f),
                    "Audio" => Color.Lerp(moduleColor, selectionColor, .3f),
                    _ => moduleColor
                };
                painter.fillColor = i == selected ? selectionColor : color;
                painter.BeginPath(); painter.MoveTo(new Vector2(left, top));
                painter.LineTo(new Vector2(Mathf.Max(left + 2, right), top));
                painter.LineTo(new Vector2(Mathf.Max(left + 2, right), top + barHeight));
                painter.LineTo(new Vector2(left, top + barHeight)); painter.ClosePath(); painter.Fill();
            }
            painter.strokeColor = selectionColor;
            painter.lineWidth = 2;
            painter.BeginPath(); painter.MoveTo(new Vector2(X(playhead), 0));
            painter.LineTo(new Vector2(X(playhead), contentRect.height)); painter.Stroke();
        }

        private void OnPointerDown(PointerDownEvent evt)
        {
            if (evt.button != 0) return;
            if (evt.localPosition.y < RulerHeight && evt.localPosition.x >= LabelWidth)
            {
                scrubbing = true; pointerId = evt.pointerId;
                this.CapturePointer(pointerId); Scrub(evt.localPosition.x); evt.StopPropagation(); return;
            }
            int index = -1;
            foreach (var row in rows)
                if (row.ModuleIndex >= 0 && evt.localPosition.y >= row.Y && evt.localPosition.y < row.Y + RowHeight)
                { index = row.ModuleIndex; break; }
            if (index < 0 || index >= modules.Count) return;
            selected = index;
            ModuleSelected?.Invoke(index);
            var module = modules[index];
            float x = evt.localPosition.x, startX = X(module.StartTick), endX = X(module.EndTick);
            if (module.StartTick < 0 || module.StartTick >= skillDuration || module.EndTick > duration
                || (module.Type != "Audio" && module.EndTick > skillDuration) || module.StartTick >= module.EndTick
                || x < startX - 6 || x > endX + 6) { MarkDirtyRepaint(); return; }
            dragged = index; pointerId = evt.pointerId; pointerStart = x;
            originalStart = previewStart = module.StartTick; originalEnd = previewEnd = module.EndTick;
            dragMode = Mathf.Abs(x - startX) < 6 ? -1 : Mathf.Abs(x - endX) < 6 ? 1 : 0;
            this.CapturePointer(pointerId);
            evt.StopPropagation();
            MarkDirtyRepaint();
        }

        private void OnPointerMove(PointerMoveEvent evt)
        {
            if (scrubbing && evt.pointerId == pointerId) { Scrub(evt.localPosition.x); evt.StopPropagation(); return; }
            if (dragged < 0 || evt.pointerId != pointerId) return;
            int delta = Mathf.RoundToInt((evt.localPosition.x - pointerStart) / TrackWidth * duration);
            bool audio = modules[dragged].Type == "Audio";
            int maxEnd = audio ? duration : skillDuration;
            if (dragMode < 0) previewStart = Mathf.Clamp(originalStart + delta, 0, Mathf.Min(originalEnd - 1, skillDuration - 1));
            else if (dragMode > 0) previewEnd = Mathf.Clamp(originalEnd + delta, originalStart + 1, maxEnd);
            else
            {
                delta = Mathf.Clamp(delta, -originalStart, Mathf.Min(maxEnd - originalEnd, skillDuration - 1 - originalStart));
                previewStart = originalStart + delta; previewEnd = originalEnd + delta;
            }
            MarkDirtyRepaint();
            evt.StopPropagation();
        }

        private void OnPointerUp(PointerUpEvent evt)
        {
            if (scrubbing && evt.pointerId == pointerId)
            {
                Scrub(evt.localPosition.x); scrubbing = false; this.ReleasePointer(pointerId); evt.StopPropagation(); return;
            }
            if (dragged < 0 || evt.pointerId != pointerId) return;
            int index = dragged, start = previewStart, end = previewEnd;
            dragged = -1;
            this.ReleasePointer(pointerId);
            if (start != originalStart || end != originalEnd) WindowChanged?.Invoke(index, start, end);
            MarkDirtyRepaint();
            evt.StopPropagation();
        }
    }
}
