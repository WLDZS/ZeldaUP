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
        private readonly bool loop;

        internal Playback(GameObject instance, ParticleSystem[] particles, AudioSource audio, bool loop)
        { this.instance = instance; this.particles = particles; this.audio = audio; this.loop = loop; }

        public bool IsFinished
        {
            get
            {
                if (instance == null) return true;
                if (loop) return false;
                if (audio != null && audio.isPlaying) return false;
                foreach (ParticleSystem particle in particles)
                    if (particle != null && particle.IsAlive(true)) return false;
                return true;
            }
        }

        public void Stop()
        {
            if (instance == null) return;
            if (audio != null) audio.Stop();
            foreach (ParticleSystem particle in particles)
                if (particle != null) particle.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (Application.isPlaying) UnityEngine.Object.Destroy(instance);
            else UnityEngine.Object.DestroyImmediate(instance);
            instance = null;
        }
    }

    private readonly List<Playback> playing = new List<Playback>();

    public Playback Play(CueBinding binding, SkillCueKind kind, Transform anchor, bool loop = false)
    {
        if (binding == null || anchor == null) return null;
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
            instance = new GameObject("Cue " + binding.Key);
            audio = instance.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.clip = clip;
            audio.loop = loop;
            audio.spatialBlend = 1f;
            audio.dopplerLevel = 0f;
            audio.volume = binding.Volume;
            audio.minDistance = Mathf.Max(0.01f, binding.MinDistance);
            audio.maxDistance = Mathf.Max(audio.minDistance, binding.MaxDistance);
        }
        instance.hideFlags = HideFlags.DontSave;
        if (binding.Follow)
        {
            instance.transform.SetParent(anchor, false);
            instance.transform.localPosition = binding.LocalPosition;
            instance.transform.localRotation = Quaternion.Euler(binding.LocalEuler);
        }
        else
        {
            // 非跟随实例仍归属挂点的场景，预览时不会泄漏到编辑中的场景。
            SceneManager.MoveGameObjectToScene(instance, anchor.gameObject.scene);
            instance.transform.SetPositionAndRotation(anchor.TransformPoint(binding.LocalPosition),
                anchor.rotation * Quaternion.Euler(binding.LocalEuler));
        }
        foreach (ParticleEffectPlayer effect in instance.GetComponentsInChildren<ParticleEffectPlayer>(true))
            effect.Play(false);
        foreach (ParticleSystem particle in particles) particle.Play(false);
        if (audio != null) audio.Play();
        var playback = new Playback(instance, particles, audio, loop);
        playing.Add(playback);
        return playback;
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
            if (playing[i].IsFinished)
            {
                playing[i].Stop();
                playing.RemoveAt(i);
            }
    }

    public void Dispose()
    {
        foreach (Playback playback in playing) playback.Stop();
        playing.Clear();
    }
}
