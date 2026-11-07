using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Zelda.Simulation.Actors;
using Zelda.Simulation.Components;
using Zelda.Simulation.Snapshots;

/// <summary>有效伤害触发一次短闪色；不改变共享材质、生命或受击动作。</summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(110)]
public sealed class HitFlashView : ActorView, IDisposable
{
    /// <summary>同 Tick 合并闪色，保留未确认身份供回滚和确认去重。</summary>
    public sealed class DamageState
    {
        private readonly HashSet<long> displayed = new HashSet<long>();
        private long baseline, confirmedFrame, confirmedDamage;
        private bool awaitingSnapshot;

        public void Reset(long frame)
        {
            displayed.Clear();
            baseline = confirmedFrame = frame;
            confirmedDamage = 0;
            awaitingSnapshot = frame == long.MaxValue;
        }

        public void AwaitSnapshot() => awaitingSnapshot = true;

        private void SetSnapshotBaseline(long frame)
        {
            baseline = confirmedFrame = frame;
            // B 后原目标帧输入仍会重演，同一批未确认伤害的已显示记录也保留。
            displayed.RemoveWhere(value => value <= frame);
            awaitingSnapshot = false;
        }

        public void Confirm(long frame, long damageFrame)
        {
            if (awaitingSnapshot) SetSnapshotBaseline(frame);
            if (frame < confirmedFrame) return;
            confirmedFrame = frame;
            confirmedDamage = damageFrame;
        }

        public bool Observe(long damageFrame, long visibleFrame, bool local)
        {
            if (awaitingSnapshot) return false;
            bool changed = Mark(damageFrame);
            // 自己的伤害可能已在深回滚中结束，确认记录仍可补一次短闪色。
            if (local) changed |= Mark(confirmedDamage);
            long released = Math.Min(confirmedFrame, visibleFrame);
            displayed.RemoveWhere(frame => frame < released && frame != damageFrame && frame != confirmedDamage);
            return changed;
        }

        private bool Mark(long frame) => frame > baseline && displayed.Add(frame);
    }

    // 原版 PlayerGameParam：DamageColor 的 A 为强度，24 个 30Hz 时间单位淡出。
    [SerializeField, ColorUsage(true), InspectorName("受伤闪色（A 为强度）")]
    private Color flashColor = new Color(1f, 0.15f, 0.1f, 0.5f);
    [SerializeField, Min(0.01f), InspectorName("闪色时长（秒）")]
    private float duration = 0.8f;

    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int LegacyColor = Shader.PropertyToID("_Color");
    private readonly List<(Renderer Renderer, int Index, int Property, Color Color)> colors
        = new List<(Renderer, int, int, Color)>();
    private MaterialPropertyBlock properties;
    private readonly CombatStateComp confirmedState = new CombatStateComp();
    private readonly DamageState damage = new DamageState();
    private CombatStateComp combat;
    private float remaining;
    private bool flashing;

    public override void Init(ActorBase actor)
    {
        Dispose();
        base.Init(actor);
        properties ??= new MaterialPropertyBlock();
        combat = actor.Components.Get<CombatStateComp>();
        damage.Reset(actor.World.Frame);
        foreach (Renderer renderer in GetComponentsInChildren<Renderer>(true))
        {
            Material[] materials = renderer.sharedMaterials;
            for (int index = 0; index < materials.Length; index++)
            {
                Material material = materials[index];
                if (material == null) continue;
                int property = material.HasProperty(BaseColor) ? BaseColor : LegacyColor;
                if (!material.HasProperty(property)) continue;
                renderer.GetPropertyBlock(properties, index);
                Color color = properties.HasColor(property) ? properties.GetColor(property) : material.GetColor(property);
                colors.Add((renderer, index, property, color));
            }
        }
    }

    public void RecordConfirmed(long frame, ActorSnapshot snapshot)
    {
        foreach (CompSnapshot component in snapshot.Components)
        {
            if (component.Type != nameof(CombatStateComp)) continue;
            using (var stream = new MemoryStream(component.Data, false))
            using (var reader = new BinaryReader(stream)) confirmedState.ReadSnapshot(reader);
            damage.Confirm(frame, confirmedState.LastDamageFrame);
            return;
        }
    }

    /// <summary>完整快照恢复时等待新确认基准，避免把旧伤害当成新命中。</summary>
    public void ResetHistory()
    {
        RestoreColors();
        damage.AwaitSnapshot();
    }

    private void Update()
    {
        if (combat == null) return;
        long frame = Timeline != null ? Timeline.Current.LastDamageFrame : combat.LastDamageFrame;
        long visibleFrame = Timeline != null ? Timeline.ReferenceFrame : Actor.World.Frame;
        bool local = Actor.Id == Actor.World.LocalActorId;
        if (damage.Observe(frame, visibleFrame, local)) remaining = duration;
        if (remaining <= 0f)
        {
            if (flashing) RestoreColors();
            return;
        }

        float amount = flashColor.a * Mathf.Clamp01(remaining / duration);
        foreach (var entry in colors)
        {
            if (entry.Renderer == null) continue;
            entry.Renderer.GetPropertyBlock(properties, entry.Index);
            Color color = Color.Lerp(entry.Color, flashColor, amount);
            color.a = entry.Color.a;
            properties.SetColor(entry.Property, color);
            entry.Renderer.SetPropertyBlock(properties, entry.Index);
        }
        flashing = true;
        remaining = Mathf.Max(0f, remaining - Time.unscaledDeltaTime);
    }

    private void RestoreColors()
    {
        if (flashing)
            foreach (var entry in colors)
            {
                if (entry.Renderer == null) continue;
                entry.Renderer.GetPropertyBlock(properties, entry.Index);
                properties.SetColor(entry.Property, entry.Color);
                entry.Renderer.SetPropertyBlock(properties, entry.Index);
            }
        remaining = 0f;
        flashing = false;
    }

    private void OnDisable() => RestoreColors();
    private void OnDestroy() => Dispose();
    public void Dispose()
    {
        RestoreColors();
        colors.Clear();
        combat = null;
    }
}
