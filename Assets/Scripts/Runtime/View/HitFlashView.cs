using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Zelda.Simulation.Actors;
using Zelda.Simulation.Components;
using Zelda.Simulation.Snapshots;

/// <summary>伤害与低血量闪红、击倒保护闪白；不改变共享材质资产或模拟状态。</summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(110)]
public sealed class HitFlashView : ActorView, IConfirmedActorView, IResettableActorView, IDisposable
{
    /// <summary>同 Tick 合并闪色，保留未确认身份供回滚和确认去重。</summary>
    public sealed class DamageState
    {
        private readonly HashSet<long> displayed = new HashSet<long>();
        private long baseline, confirmedFrame, confirmedDamage;
        private bool awaitingSnapshot;
        public bool IsAwaitingSnapshot => awaitingSnapshot;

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
    [SerializeField, Min(0.01f), InspectorName("低血量闪色周期（秒）")]
    private float lowHealthInterval = 2f;
    [SerializeField, Min(0.05f), InspectorName("无敌闪白周期（秒）")]
    private float invulnerabilityFlashInterval = 0.8f;
    [SerializeField, Range(0f, 1f), InspectorName("无敌闪白强度")]
    private float invulnerabilityFlashStrength = 1f;

    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int LegacyColor = Shader.PropertyToID("_Color");
    private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
    private static readonly int EmissionMap = Shader.PropertyToID("_EmissionMap");
    private readonly List<(Renderer Renderer, int Index, int Property, Color Color,
        bool HasEmission, Color Emission, bool EmissionEnabled)> colors
        = new List<(Renderer, int, int, Color, bool, Color, bool)>();
    private readonly List<(Renderer Renderer, Material[] Materials)> originalMaterials = new List<(Renderer, Material[])>();
    private readonly Dictionary<Material, Material> emissionMaterials = new Dictionary<Material, Material>();
    private MaterialPropertyBlock properties;
    private readonly CombatStateComp confirmedState = new CombatStateComp();
    private readonly DamageState damage = new DamageState();
    private CombatStateComp combat;
    private float remaining;
    private float lowHealthElapsed;
    private float invulnerabilityElapsed;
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
            Material[] replacements = null;
            for (int index = 0; index < materials.Length; index++)
            {
                Material material = materials[index];
                if (material == null) continue;
                int property = material.HasProperty(BaseColor) ? BaseColor : LegacyColor;
                if (!material.HasProperty(property)) continue;
                renderer.GetPropertyBlock(properties, index);
                Color color = properties.HasColor(property) ? properties.GetColor(property) : material.GetColor(property);
                bool hasEmission = material.HasProperty(EmissionColor) && material.HasProperty(EmissionMap);
                Color emission = hasEmission
                    ? properties.HasColor(EmissionColor) ? properties.GetColor(EmissionColor) : material.GetColor(EmissionColor)
                    : Color.black;
                bool emissionEnabled = hasEmission && material.IsKeywordEnabled("_EMISSION");
                colors.Add((renderer, index, property, color, hasEmission, emission, emissionEnabled));
                if (!hasEmission) continue;
                if (!emissionMaterials.TryGetValue(material, out Material copy))
                {
                    copy = new Material(material) { hideFlags = HideFlags.DontSave };
                    if (!emissionEnabled) copy.SetTexture(EmissionMap, Texture2D.whiteTexture);
                    copy.EnableKeyword("_EMISSION");
                    emissionMaterials.Add(material, copy);
                }
                replacements ??= (Material[])materials.Clone();
                replacements[index] = copy;
                // 原材质未开启发光时，旧颜色参数不会贡献亮度。
                properties.SetColor(EmissionColor, emissionEnabled ? emission : Color.black);
                renderer.SetPropertyBlock(properties, index);
            }
            if (replacements == null) continue;
            originalMaterials.Add((renderer, materials));
            renderer.sharedMaterials = replacements;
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
    public void ResetPresentation()
    {
        RestoreColors();
        lowHealthElapsed = 0f;
        invulnerabilityElapsed = 0f;
        damage.AwaitSnapshot();
    }

    private void Update()
    {
        if (combat == null || damage.IsAwaitingSnapshot) return;
        long frame = Timeline != null ? Timeline.Current.LastDamageFrame : combat.LastDamageFrame;
        long visibleFrame = Timeline != null ? Timeline.ReferenceFrame : Actor.World.Frame;
        bool local = Actor.Id == Actor.World.LocalActorId;
        if (damage.Observe(frame, visibleFrame, local)) remaining = duration;
        bool lowHealth = Timeline != null ? Timeline.Current.IsLowHealth : combat.IsLowHealth;
        if (!lowHealth) lowHealthElapsed = 0f;
        float lowHealthAmount = lowHealth ? Mathf.Clamp01(1f - lowHealthElapsed / duration) : 0f;
        float amount = flashColor.a * Mathf.Max(Mathf.Clamp01(remaining / duration), lowHealthAmount);
        remaining = Mathf.Max(0f, remaining - Time.unscaledDeltaTime);
        if (lowHealth)
            lowHealthElapsed = (lowHealthElapsed + Time.unscaledDeltaTime) % Mathf.Max(lowHealthInterval, duration);
        bool invulnerable = Timeline != null ? Timeline.Current.IsInvulnerable : combat.IsInvulnerable;
        if (!invulnerable) invulnerabilityElapsed = 0f;
        float whiteAmount = invulnerable ? invulnerabilityFlashStrength
            * (0.5f - 0.5f * Mathf.Cos(invulnerabilityElapsed / invulnerabilityFlashInterval * Mathf.PI * 2f)) : 0f;
        if (invulnerable)
            invulnerabilityElapsed = (invulnerabilityElapsed + Time.unscaledDeltaTime) % invulnerabilityFlashInterval;
        // 整段无敌期间优先显示柔和白色脉冲，从底色平滑淡入再淡出。
        if ((invulnerable ? whiteAmount : amount) <= 0f)
        {
            if (flashing) RestoreColors();
            return;
        }

        foreach (var entry in colors)
        {
            if (entry.Renderer == null) continue;
            entry.Renderer.GetPropertyBlock(properties, entry.Index);
            Color color = invulnerable
                ? Color.Lerp(entry.Color, entry.HasEmission ? Color.black : new Color(4f, 4f, 4f, 1f), whiteAmount)
                : Color.Lerp(entry.Color, flashColor, amount);
            color.a = entry.Color.a;
            properties.SetColor(entry.Property, color);
            if (entry.HasEmission)
                properties.SetColor(EmissionColor, Color.Lerp(entry.EmissionEnabled ? entry.Emission : Color.black,
                    Color.white, whiteAmount));
            entry.Renderer.SetPropertyBlock(properties, entry.Index);
        }
        flashing = true;
    }

    private void RestoreColors()
    {
        if (flashing)
            foreach (var entry in colors)
            {
                if (entry.Renderer == null) continue;
                entry.Renderer.GetPropertyBlock(properties, entry.Index);
                properties.SetColor(entry.Property, entry.Color);
                if (entry.HasEmission)
                    properties.SetColor(EmissionColor, entry.EmissionEnabled ? entry.Emission : Color.black);
                entry.Renderer.SetPropertyBlock(properties, entry.Index);
            }
        remaining = 0f;
        flashing = false;
    }

    private void OnDisable()
    {
        RestoreColors();
        lowHealthElapsed = 0f;
        invulnerabilityElapsed = 0f;
    }
    private void OnDestroy() => Dispose();
    public void Dispose()
    {
        RestoreColors();
        lowHealthElapsed = 0f;
        invulnerabilityElapsed = 0f;
        foreach (var entry in originalMaterials)
            if (entry.Renderer != null) entry.Renderer.sharedMaterials = entry.Materials;
        foreach (var entry in colors)
        {
            if (entry.Renderer == null || !entry.HasEmission) continue;
            entry.Renderer.GetPropertyBlock(properties, entry.Index);
            properties.SetColor(EmissionColor, entry.Emission);
            entry.Renderer.SetPropertyBlock(properties, entry.Index);
        }
        foreach (Material material in emissionMaterials.Values)
        {
            if (Application.isPlaying) Destroy(material);
            else DestroyImmediate(material);
        }
        originalMaterials.Clear();
        emissionMaterials.Clear();
        colors.Clear();
        combat = null;
    }
}
