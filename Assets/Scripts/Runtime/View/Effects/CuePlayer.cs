using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Zelda.Simulation.Skills;

/// <summary>只负责本地资源播放与释放；运行时和隔离预览均可复用。</summary>
public sealed class CuePlayer : IDisposable
{
    public sealed class Playback
    {
        private GameObject instance;
        private readonly ParticleSystem[] particles;
        private readonly AudioSource audio;
        private bool loop;
        private bool finishing;
        private readonly RibbonTrail ribbon;
        private readonly Transform trailStart, trailEnd;
        private readonly float finishTime;
        private readonly CueBinding followBinding;
        private readonly Transform anchor;
        private readonly Func<string, Transform> resolveSocket;
        private readonly Vector3? hitPosition, hitNormal;
        internal string AudioChannel { get; set; }
        internal string ReplacementKey { get; set; }

        internal Playback(GameObject instance, ParticleSystem[] particles, AudioSource audio, bool loop,
            CueBinding binding, Transform anchor, Func<string, Transform> resolveSocket, Vector3? hitPosition, Vector3? hitNormal)
        {
            this.instance = instance; this.particles = particles; this.audio = audio; this.loop = loop;
            if (binding.Follow && (!string.IsNullOrEmpty(binding.BasisSocket) || binding.IgnoreAnchorScale))
            {
                followBinding = binding; this.anchor = anchor; this.resolveSocket = resolveSocket;
                this.hitPosition = hitPosition; this.hitNormal = hitNormal;
            }
        }

        internal Playback(RibbonTrail ribbon, Transform start, Transform end, bool loop, float finishTime)
        {
            this.ribbon = ribbon; trailStart = start; trailEnd = end; this.loop = loop; this.finishTime = finishTime;
            instance = ribbon.Instance; particles = Array.Empty<ParticleSystem>();
        }

        public bool IsFinished
        {
            get
            {
                if (instance == null) return true;
                if (ribbon != null) return ribbon.IsFinished;
                if (loop) return false;
                if (audio != null && audio.isPlaying) return false;
                foreach (ParticleSystem particle in particles)
                    // Finish 已取消后续发射；隔离手动采样仍可能保留 IsAlive 的调度标记。
                    if (particle != null && (finishing ? particle.particleCount > 0 : particle.IsAlive(true))) return false;
                return true;
            }
        }

        public void Stop()
        {
            if (instance == null) return;
            if (ribbon != null) { ribbon.Dispose(); instance = null; return; }
            if (audio != null) audio.Stop();
            foreach (ParticleSystem particle in particles)
                if (particle != null) particle.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (Application.isPlaying) UnityEngine.Object.Destroy(instance);
            else UnityEngine.Object.DestroyImmediate(instance);
            instance = null;
        }

        /// <summary>结束正常窗口的发射，已有粒子或尾迹继续自然消退。</summary>
        public void Finish()
        {
            loop = false;
            finishing = true;
            if (ribbon != null) { ribbon.Finish(Time.time); return; }
            if (audio != null && audio.loop) audio.Stop();
            foreach (ParticleSystem particle in particles)
                if (particle != null) particle.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        internal void Update(float time)
        {
            if (instance == null) return;
            if (followBinding != null)
            {
                if (anchor == null) { Stop(); return; }
                Place(instance.transform, followBinding, anchor, resolveSocket, hitPosition, hitNormal);
            }
            if (ribbon == null) return;
            if (trailStart == null || trailEnd == null) { Stop(); return; }
            if (!loop && time >= finishTime) ribbon.Finish(time);
            ribbon.Sample(time, trailStart.position, trailEnd.position);
            ribbon.Evaluate(time);
        }

        internal void SetTrailAnimation(SwordBlurData.Animation animation, float phase, Transform basis)
        {
            float frame = Mathf.Clamp01(phase) * animation.FrameCount;
            ribbon.SetAnimation(animation, frame, basis.localToWorldMatrix, Time.time);
        }
    }

    private readonly List<Playback> playing = new List<Playback>();
    private readonly Dictionary<string, Playback> audioChannels = new Dictionary<string, Playback>(StringComparer.Ordinal);
    private readonly Dictionary<string, Playback> replacements = new Dictionary<string, Playback>(StringComparer.Ordinal);

    public Playback Play(CueBinding binding, SkillCueKind kind, Transform anchor, bool loop = false)
        => Play(binding, kind, anchor, null, null, null, loop);

    public Playback Play(CueBinding binding, SkillCueKind kind, Transform anchor,
        Func<string, Transform> resolveSocket, Vector3? hitPosition, Vector3? hitNormal, bool loop = false)
    {
        if (binding == null || anchor == null) return null;
        if (kind == SkillCueKind.Vfx && !string.IsNullOrEmpty(binding.TrailStartSocket)
            && !string.IsNullOrEmpty(binding.TrailEndSocket))
        {
            Transform start = resolveSocket?.Invoke(binding.TrailStartSocket);
            Transform end = resolveSocket?.Invoke(binding.TrailEndSocket);
            if (start == null || end == null || binding.Prefab == null) return null;
            var sourceRenderers = binding.Prefab.GetComponentsInChildren<ParticleSystemRenderer>(true);
            var sourceParticles = binding.Prefab.GetComponentInChildren<ParticleSystem>(true);
            if (sourceRenderers.Length == 0 || sourceParticles == null) return null;
            var materials = new List<Material>();
            foreach (var renderer in sourceRenderers)
                if (renderer.enabled) materials.AddRange(renderer.sharedMaterials);
            var ribbon = new RibbonTrail(anchor, materials.ToArray(),
                sourceParticles.main.startColor.Evaluate(0.5f), binding.TrailLifetime);
            ribbon.Sample(Time.time, start.position, end.position);
            var trailPlayback = new Playback(ribbon, start, end, loop, Time.time + binding.TrailLifetime);
            Register(binding, trailPlayback);
            return trailPlayback;
        }
        GameObject instance;
        ParticleSystem[] particles = Array.Empty<ParticleSystem>();
        AudioSource audio = null;
        if (kind == SkillCueKind.Vfx)
        {
            if (binding.Prefab == null) return null;
            instance = UnityEngine.Object.Instantiate(binding.Prefab);
            // 音效模块独立调度，避免粒子预制体的内嵌音频再次播放。
            foreach (AudioSource embedded in instance.GetComponentsInChildren<AudioSource>(true))
            { embedded.Stop(); embedded.mute = true; }
            particles = instance.GetComponentsInChildren<ParticleSystem>(true);
            foreach (ParticleSystem particle in particles)
            {
                particle.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = particle.main;
                main.loop = loop;
                if (binding.LocalParticles) main.simulationSpace = ParticleSystemSimulationSpace.Local;
            }
        }
        else
        {
            AudioClip clip = SelectClip(binding.AudioClips);
            if (clip == null) return null;
            if (!string.IsNullOrEmpty(binding.AudioChannel) && audioChannels.TryGetValue(binding.AudioChannel, out Playback previous))
                previous.Stop();
            instance = new GameObject("Cue " + binding.Key);
            audio = instance.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.clip = clip;
            audio.loop = loop;
            audio.spatialBlend = 1f;
            audio.dopplerLevel = 0f;
            audio.volume = binding.Volume;
            audio.pitch = binding.Pitch;
            audio.minDistance = Mathf.Max(0.01f, binding.MinDistance);
            audio.maxDistance = Mathf.Max(audio.minDistance, binding.MaxDistance);
        }
        instance.hideFlags = HideFlags.DontSave;
        instance.transform.localScale = Vector3.Scale(instance.transform.localScale, binding.LocalScale);
        Place(instance.transform, binding, anchor, resolveSocket, hitPosition, hitNormal);
        foreach (ParticleEffectPlayer effect in instance.GetComponentsInChildren<ParticleEffectPlayer>(true))
            effect.Play(false);
        foreach (ParticleSystem particle in particles) particle.Play(false);
        if (audio != null) audio.Play();
        var playback = new Playback(instance, particles, audio, loop, binding, anchor, resolveSocket, hitPosition, hitNormal);
        if (kind == SkillCueKind.Audio && !string.IsNullOrEmpty(binding.AudioChannel))
        {
            playback.AudioChannel = binding.AudioChannel;
            audioChannels[binding.AudioChannel] = playback;
        }
        Register(binding, playback);
        return playback;
    }

    private void Register(CueBinding binding, Playback playback)
    {
        if (binding.ReplacePrevious)
        {
            if (replacements.TryGetValue(binding.Key, out Playback previous)) previous.Finish();
            playback.ReplacementKey = binding.Key;
            replacements[binding.Key] = playback;
        }
        playing.Add(playback);
    }

    /// <summary>定位表现实例；位置挂点、变换基底与来源缩放分别由绑定配置。</summary>
    public static void Place(Transform instance, CueBinding binding, Transform anchor,
        Func<string, Transform> resolveSocket, Vector3? hitPosition = null, Vector3? hitNormal = null)
    {
        Transform space = string.IsNullOrEmpty(binding.BasisSocket) ? anchor : resolveSocket?.Invoke(binding.BasisSocket) ?? anchor;
        Quaternion basis = binding.RotationSource == CueRotationSource.World ? Quaternion.identity
            : binding.RotationSource == CueRotationSource.HitNormal && hitNormal.HasValue
                ? FaceNormal(hitNormal.Value) : space.rotation;
        Quaternion rotation = basis * Quaternion.Euler(binding.LocalEuler);
        Vector3 position = binding.PositionSource == CuePositionSource.HitPoint && hitPosition.HasValue
            ? hitPosition.Value + basis * binding.LocalPosition
            : anchor.position + (binding.IgnoreAnchorScale ? space.rotation * binding.LocalPosition : space.TransformVector(binding.LocalPosition));
        Transform parent = binding.Follow && !binding.IgnoreAnchorScale ? space : null;
        if (instance.parent != parent) instance.SetParent(parent, false);
        if (parent == null && instance.gameObject.scene != anchor.gameObject.scene)
            // 无父级实例仍归属位置挂点的场景，预览时不会泄漏到编辑中的场景。
            SceneManager.MoveGameObjectToScene(instance.gameObject, anchor.gameObject.scene);
        instance.SetPositionAndRotation(position, rotation);
    }

    private static Quaternion FaceNormal(Vector3 normal)
    {
        if (normal.sqrMagnitude < 0.00000001f) return Quaternion.identity;
        normal.Normalize();
        Vector3 up = Mathf.Abs(Vector3.Dot(normal, Vector3.up)) > 0.99f ? Vector3.forward : Vector3.up;
        return Quaternion.LookRotation(normal, up);
    }

    private static AudioClip SelectClip(AudioClip[] clips)
    {
        if (clips == null || clips.Length == 0) return null;
        int start = UnityEngine.Random.Range(0, clips.Length);
        for (int i = 0; i < clips.Length; i++)
            if (clips[(start + i) % clips.Length] != null) return clips[(start + i) % clips.Length];
        return null;
    }

    public void Update()
    {
        for (int i = playing.Count - 1; i >= 0; i--)
        {
            playing[i].Update(Time.time);
            if (playing[i].IsFinished)
            {
                Playback finished = playing[i];
                if (!string.IsNullOrEmpty(finished.AudioChannel)
                    && audioChannels.TryGetValue(finished.AudioChannel, out Playback current) && ReferenceEquals(current, finished))
                    audioChannels.Remove(finished.AudioChannel);
                if (!string.IsNullOrEmpty(finished.ReplacementKey)
                    && replacements.TryGetValue(finished.ReplacementKey, out Playback replacement) && ReferenceEquals(replacement, finished))
                    replacements.Remove(finished.ReplacementKey);
                playing[i].Stop();
                playing.RemoveAt(i);
            }
        }
    }

    public void Dispose()
    {
        foreach (Playback playback in playing) playback.Stop();
        playing.Clear();
        audioChannels.Clear();
        replacements.Clear();
    }
}
