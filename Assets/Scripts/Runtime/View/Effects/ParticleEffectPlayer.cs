using UnityEngine;

/// <summary>同步播放预制体的粒子与原始音效；只属于客户端表现。</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(ParticleSystem), typeof(AudioSource))]
public sealed class ParticleEffectPlayer : MonoBehaviour
{
    [SerializeField, InspectorName("音效变体")]
    private AudioClip[] clips = System.Array.Empty<AudioClip>();
    [SerializeField, Min(0f), InspectorName("循环发声间隔（秒）")]
    private float repeatInterval;

    private ParticleSystem particles;
    private AudioSource source;
    private float nextSound;
    private bool sounded;
    private bool withAudio = true;

    private void Awake()
    {
        particles = GetComponent<ParticleSystem>();
        source = GetComponent<AudioSource>();
    }

    private void OnEnable()
    {
        sounded = false;
        nextSound = 0f;
    }

    private void Update()
    {
        if (!withAudio || !particles.isEmitting || clips.Length == 0) return;
        if (sounded && (repeatInterval <= 0f || Time.time < nextSound)) return;
        source.PlayOneShot(clips[Random.Range(0, clips.Length)]);
        sounded = true;
        nextSound = Time.time + repeatInterval;
    }

    /// <summary>对象池复用时，从头播放粒子和音效。</summary>
    public void Play() => Play(true);

    /// <summary>粒子和音效分开调度时，关闭该实例的内嵌音频。</summary>
    public void Play(bool playAudio)
    {
        // 隔离编辑器预览不会执行普通 MonoBehaviour 的 Awake。
        if (particles == null) Awake();
        withAudio = playAudio;
        sounded = false;
        source.Stop();
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        particles.Play(true);
    }

    public void Stop()
    {
        particles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        source.Stop();
    }

    private void OnDisable()
    {
        if (source != null) source.Stop();
    }
}
