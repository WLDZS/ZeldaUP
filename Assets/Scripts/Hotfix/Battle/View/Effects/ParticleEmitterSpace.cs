using UnityEngine;

/// <summary>为源发射器曲线提供局部SRT；Unity粒子顶点在渲染前已烘入世界坐标。</summary>
[ExecuteAlways]
[DisallowMultipleComponent]
[RequireComponent(typeof(ParticleSystem))]
[DefaultExecutionOrder(320)]
public sealed class ParticleEmitterSpace : MonoBehaviour
{
    private ParticleSystemRenderer target;
    private MaterialPropertyBlock properties;

    private void OnEnable()
    {
        target = GetComponent<ParticleSystemRenderer>();
        properties = new MaterialPropertyBlock();
        Refresh();
    }

    private void LateUpdate() => Refresh();

    /// <summary>隔离预览在采样位置、旋转后也使用同一空间转换。</summary>
    public void Refresh()
    {
        target.GetPropertyBlock(properties);
        properties.SetMatrix("_EmitterLocalToWorld", transform.localToWorldMatrix);
        properties.SetMatrix("_EmitterWorldToLocal", transform.worldToLocalMatrix);
        target.SetPropertyBlock(properties);
    }
}
