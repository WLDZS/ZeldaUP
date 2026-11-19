using System;
using UnityEngine;

/// <summary>原道具发射器绝对时钟与动态颜色；不推进粒子、动作或共享模拟。</summary>
[DisallowMultipleComponent]
public sealed class OriginalItemEffectClock : MonoBehaviour
{
    [Serializable]
    public sealed class Emitter
    {
        public ParticleSystem Particles;
        // Source frame domain, RGBA. EAC replaces the initial emitter RGB; EAA is separate from global fade.
        public AnimationCurve[] Color0;
        public AnimationCurve[] Color1;
        public AnimationCurve[] BirthSize = Array.Empty<AnimationCurve>();
        [NonSerialized] private ParticleSystem.Particle[] particles;

        public Color SampleColor(int index, float frame)
        {
            AnimationCurve[] curves = index == 0 ? Color0 : Color1;
            return new Color(curves[0].Evaluate(frame), curves[1].Evaluate(frame), curves[2].Evaluate(frame), curves[3].Evaluate(frame));
        }

        internal void SampleBirthSizes(float seconds)
        {
            if (BirthSize.Length == 0) return;
            int capacity = Particles.main.maxParticles;
            if (particles == null || particles.Length < capacity) particles = new ParticleSystem.Particle[capacity];
            int count = Particles.GetParticles(particles);
            for (int i = 0; i < count; i++)
            {
                float age = Mathf.Max(0f, particles[i].startLifetime - particles[i].remainingLifetime);
                float birthFrame = Mathf.Max(0f, seconds - age) * 30f;
                particles[i].startSize3D = new Vector3(BirthSize[0].Evaluate(birthFrame), BirthSize[1].Evaluate(birthFrame), BirthSize[2].Evaluate(birthFrame));
            }
            Particles.SetParticles(particles, count);
        }
    }

    public Emitter[] Emitters = Array.Empty<Emitter>();
    private static readonly int EffectSeconds = Shader.PropertyToID("_EffectSeconds");
    private static readonly int SmokeDensity = Shader.PropertyToID("_SmokeDensity");
    private static readonly int EventAlpha = Shader.PropertyToID("_EventAlpha");
    private static readonly int EmitterColor0 = Shader.PropertyToID("_EmitterColor0");
    private static readonly int EmitterColor1 = Shader.PropertyToID("_EmitterColor1");
    private ParticleSystemRenderer[] renderers;
    private MaterialPropertyBlock block;
    private float elapsed;
    private float density = 1f;
    private float alpha = 1f;
    private bool externallyDriven;

    private void OnEnable()
    {
        elapsed = 0f;
        density = alpha = 1f;
        externallyDriven = false;
        renderers = GetComponentsInChildren<ParticleSystemRenderer>(true);
        block = new MaterialPropertyBlock();
        Apply();
    }

    private void LateUpdate()
    {
        if (externallyDriven) return;
        elapsed += Time.deltaTime;
        Apply();
    }

    /// <summary>确认显示游标驱动；持续保持外部采样，直到下一次OnEnable重置。</summary>
    public void Sample(float effectSeconds, float smokeDensity, float eventAlpha)
    {
        externallyDriven = true;
        elapsed = Mathf.Max(0f, effectSeconds);
        density = Mathf.Clamp01(smokeDensity);
        alpha = Mathf.Clamp01(eventAlpha);
        // EditMode isolated probes may sample before MonoBehaviour.OnEnable.
        if (block == null)
        {
            renderers = GetComponentsInChildren<ParticleSystemRenderer>(true);
            block = new MaterialPropertyBlock();
        }
        Apply();
    }

    private void Apply()
    {
        foreach (ParticleSystemRenderer renderer in renderers)
        {
            renderer.GetPropertyBlock(block);
            block.SetFloat(EffectSeconds, elapsed);
            block.SetFloat(SmokeDensity, density);
            block.SetFloat(EventAlpha, alpha);
            renderer.SetPropertyBlock(block);
        }
        foreach (Emitter emitter in Emitters)
        {
            var renderer = emitter.Particles.GetComponent<ParticleSystemRenderer>();
            renderer.GetPropertyBlock(block);
            block.SetVector(EmitterColor0, emitter.SampleColor(0, elapsed * 30f));
            block.SetVector(EmitterColor1, emitter.SampleColor(1, elapsed * 30f));
            renderer.SetPropertyBlock(block);
            emitter.SampleBirthSizes(elapsed);
        }
    }
}
