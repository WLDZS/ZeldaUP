using System;
using System.Collections.Generic;
using UnityEngine;

namespace Zelda.Editor.Skills
{
    /// <summary>仅持有本技能预览的声音；静态采样不经过这里。</summary>
    internal sealed class SkillPreviewAudio : IDisposable
    {
        private sealed class Voice
        {
            public AudioSource Source;
            public string Channel, Key;
            public int EndTick;
        }

        private readonly List<Voice> voices = new();
        private bool paused;
        private UnityEngine.Random.State randomState = UnityEngine.Random.state;

        public void Play(CueBinding binding, Transform anchor, Func<string, Transform> resolveSocket,
            bool loop, int endTick, float offset)
        {
            if (binding == null || anchor == null) return;
            // 与运行时共用选片规则，预览不消耗游戏的随机序列。
            var random = UnityEngine.Random.state;
            AudioClip clip;
            try { UnityEngine.Random.state = randomState; clip = CuePlayer.SelectClip(binding.AudioClips); }
            finally { randomState = UnityEngine.Random.state; UnityEngine.Random.state = random; }
            if (clip == null || clip.length <= 0f) return;
            float position = offset * binding.Pitch;
            for (int i = voices.Count - 1; i >= 0; i--)
                if ((!string.IsNullOrEmpty(binding.AudioChannel) && voices[i].Channel == binding.AudioChannel)
                    || (binding.ReplacePrevious && voices[i].Key == binding.Key && voices[i].Source.loop)) Remove(i);
            if (!loop && position >= clip.length) return;
            var instance = new GameObject("Skill preview audio") { hideFlags = HideFlags.HideAndDontSave };
            CuePlayer.Place(instance.transform, binding, anchor, resolveSocket);
            var source = instance.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.clip = clip;
            source.loop = loop;
            // 独立预览没有游戏监听器，以近距离音量试听，不修改场景监听器。
            source.spatialBlend = 0f;
            source.dopplerLevel = 0f;
            source.volume = binding.Volume;
            source.pitch = binding.Pitch;
            source.timeSamples = Math.Min(clip.samples - 1, Mathf.FloorToInt(position % clip.length * clip.frequency));
            source.Play();
            voices.Add(new Voice { Source = source, Channel = binding.AudioChannel, Key = binding.Key, EndTick = endTick });
        }

        public void Pause()
        {
            if (paused) return;
            paused = true;
            foreach (var voice in voices) voice.Source.Pause();
        }

        public void Resume()
        {
            if (!paused) return;
            paused = false;
            foreach (var voice in voices) voice.Source.UnPause();
        }

        public void EndWindows(int tick)
        {
            for (int i = voices.Count - 1; i >= 0; i--)
                if (tick >= voices[i].EndTick) Remove(i);
        }

        public void Update()
        {
            if (paused) return;
            for (int i = voices.Count - 1; i >= 0; i--)
                if (voices[i].Source == null || !voices[i].Source.isPlaying) Remove(i);
        }

        public void Dispose()
        {
            for (int i = voices.Count - 1; i >= 0; i--) Remove(i);
            paused = false;
        }

        private void Remove(int index)
        {
            var source = voices[index].Source;
            if (source != null) { source.Stop(); UnityEngine.Object.DestroyImmediate(source.gameObject); }
            voices.RemoveAt(index);
        }
    }
}
