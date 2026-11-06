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
        private const float LabelWidth = 85, RowHeight = 36, RulerHeight = 28;
        private static readonly CustomStyleProperty<Color> SelectionColor = new("--timeline-selection");
        private static readonly CustomStyleProperty<Color> ModuleColor = new("--timeline-module");
        private static readonly CustomStyleProperty<Color> GridColor = new("--timeline-grid");
        private Color selectionColor, moduleColor, gridColor;
        private IReadOnlyList<SkillModuleData> modules = Array.Empty<SkillModuleData>();
        private int duration = 1, selected = -1;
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
            tooltip = "拖动标尺预览技能；拖动条带或两端调整窗口，时间吸附到整数 Tick。";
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
            duration = Mathf.Max(1, config.DurationTicks);
            selected = selectedIndex;
            // 行数决定自绘画布高度；视觉样式仍由 USS 管理。
            style.height = RulerHeight + Mathf.Max(1, modules.Count) * RowHeight;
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
            float fontSize = resolvedStyle.fontSize;
            int step = Mathf.Max(1, Mathf.CeilToInt(duration / Mathf.Max(1, TrackWidth / 55)));
            painter.lineWidth = 1;
            for (int tick = 0; tick <= duration; tick += step)
            {
                float x = X(tick);
                painter.strokeColor = gridColor;
                painter.BeginPath(); painter.MoveTo(new Vector2(x, RulerHeight - 4));
                painter.LineTo(new Vector2(x, contentRect.height)); painter.Stroke();
                context.DrawText(tick.ToString(), new Vector2(x - 3, 4), fontSize, text, null);
                if (duration - tick < step) break;
            }
            context.DrawText("Tick", new Vector2(8, 4), fontSize, text, null);
            for (int i = 0; i < modules.Count; i++)
            {
                var module = modules[i];
                int start = dragged == i ? previewStart : module.StartTick;
                int end = dragged == i ? previewEnd : module.EndTick;
                float y = RulerHeight + i * RowHeight;
                context.DrawText(module.Type + " " + (i + 1), new Vector2(8, y + 7), fontSize, text, null);
                float left = X(Mathf.Clamp(start, 0, duration)), right = X(Mathf.Clamp(end, 0, duration));
                painter.fillColor = i == selected ? selectionColor : moduleColor;
                painter.BeginPath(); painter.MoveTo(new Vector2(left, y + 5));
                painter.LineTo(new Vector2(Mathf.Max(left + 2, right), y + 5));
                painter.LineTo(new Vector2(Mathf.Max(left + 2, right), y + 27));
                painter.LineTo(new Vector2(left, y + 27)); painter.ClosePath(); painter.Fill();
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
            int index = Mathf.FloorToInt((evt.localPosition.y - RulerHeight) / RowHeight);
            if (index < 0 || index >= modules.Count) return;
            selected = index;
            ModuleSelected?.Invoke(index);
            var module = modules[index];
            float x = evt.localPosition.x, startX = X(module.StartTick), endX = X(module.EndTick);
            if (module.StartTick < 0 || module.EndTick > duration || module.StartTick >= module.EndTick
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
            if (dragMode < 0) previewStart = Mathf.Clamp(originalStart + delta, 0, originalEnd - 1);
            else if (dragMode > 0) previewEnd = Mathf.Clamp(originalEnd + delta, originalStart + 1, duration);
            else
            {
                delta = Mathf.Clamp(delta, -originalStart, duration - originalEnd);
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
