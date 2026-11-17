using UnityEngine;

/// <summary>原道具 InfiniteLife 层的本地材质时钟；不驱动动作、道具状态或共享模拟。</summary>
[DisallowMultipleComponent]
public sealed class OriginalItemEffectClock : MonoBehaviour
{
    private static readonly int EffectSeconds = Shader.PropertyToID("_EffectSeconds");
    private ParticleSystemRenderer[] renderers;
    private MaterialPropertyBlock block;
    private float elapsed;

    private void OnEnable()
    {
        elapsed = 0f;
        renderers = GetComponentsInChildren<ParticleSystemRenderer>(true);
        block = new MaterialPropertyBlock();
        Apply();
    }

    private void LateUpdate()
    {
        elapsed += Time.deltaTime;
        Apply();
    }

    private void Apply()
    {
        foreach (ParticleSystemRenderer renderer in renderers)
        {
            renderer.GetPropertyBlock(block);
            block.SetFloat(EffectSeconds, elapsed);
            renderer.SetPropertyBlock(block);
        }
    }
}
