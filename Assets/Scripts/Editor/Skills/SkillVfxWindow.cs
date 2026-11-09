using UnityEditor;
using UnityEngine;

namespace Zelda.Editor.Skills
{
    /// <summary>按真实粒子播放估算一次性资源的完整范围，最多采样到技能终点。</summary>
    public static class SkillVfxWindow
    {
        public static int DurationTicks(CueBinding binding, int maxTicks)
        {
            if (binding?.Prefab == null || maxTicks <= 1) return 1;
            var preview = new PreviewRenderUtility();
            try
            {
                var instance = preview.InstantiatePrefabInScene(binding.Prefab);
                foreach (var behaviour in instance.GetComponentsInChildren<MonoBehaviour>(true)) behaviour.enabled = false;
                foreach (var audio in instance.GetComponentsInChildren<AudioSource>(true))
                { audio.Stop(); audio.playOnAwake = false; audio.mute = true; }
                var particles = instance.GetComponentsInChildren<ParticleSystem>(true);
                if (particles.Length == 0) return 1;
                foreach (var particle in particles)
                {
                    particle.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                    var main = particle.main; main.loop = false;
                    particle.useAutoRandomSeed = false; particle.randomSeed = 1;
                }
                int lastVisible = 0;
                for (int tick = 1; tick <= maxTicks; tick++)
                    foreach (var particle in particles)
                    {
                        particle.Simulate(1f / 64f, false, tick == 1, false);
                        // 手动采样的 IsAlive 可能保留发射标记，按实际粒子覆盖范围取终点。
                        if (particle.particleCount > 0) lastVisible = tick;
                    }
                return lastVisible == 0 ? maxTicks : Mathf.Min(maxTicks, lastVisible + 1);
            }
            finally { preview.Cleanup(); }
        }
    }
}
