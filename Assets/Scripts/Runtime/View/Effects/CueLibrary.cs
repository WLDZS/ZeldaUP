using System;
using UnityEngine;

/// <summary>客户端共享的表现资源绑定；技能配置只保存 Key。</summary>
[CreateAssetMenu(menuName = "Zelda/表现资源库", fileName = "CueLibrary")]
public sealed class CueLibrary : ScriptableObject
{
    public CueBinding[] Entries = Array.Empty<CueBinding>();

    public CueBinding Find(string key)
    {
        foreach (CueBinding entry in Entries)
            if (entry != null && entry.Key == key) return entry;
        return null;
    }
}

[Serializable]
public sealed class CueBinding
{
    public string Key;
    public GameObject Prefab;
    public AudioClip[] AudioClips = Array.Empty<AudioClip>();
    public string AudioChannel = "";
    [Range(0f, 1f)] public float SpatialBlend = 1f;
    [Tooltip("仅由本地受控角色播放，适用于入包等界面提示。")]
    public bool LocalOnly;
    public string Socket;
    [Tooltip("可选：提供局部偏移与朝向基底的挂点；为空时使用原挂点。")]
    public string BasisSocket = "";
    public bool IgnoreAnchorScale;
    public CuePositionSource PositionSource;
    public CueRotationSource RotationSource;
    public Vector3 LocalPosition;
    public Vector3 LocalEuler;
    public Vector3 LocalScale = Vector3.one;
    public bool Follow;
    public bool LocalParticles;
    [Tooltip("播放时结束本播放器内同 Key 的前一个发射器，已有粒子保留自然尾迹。")]
    public bool ReplacePrevious;
    public string TrailStartSocket;
    public string TrailEndSocket;
    public SwordBlurData SwordBlur;
    public string TrailBaseSocket;
    [Min(0.01f)] public float TrailLifetime = 0.12f;
    public int TrailEmissionTicks(int durationTicks) => Mathf.Max(1, durationTicks - Mathf.CeilToInt(TrailLifetime * 64f));
    [Range(0f, 1f)] public float Volume = 1f;
    [Min(0.01f)] public float Pitch = 1f;
    [Min(0.01f)] public float MinDistance = 1f;
    [Min(0.01f)] public float MaxDistance = 30f;
}

public enum CuePositionSource { Socket, HitPoint }
public enum CueRotationSource { Socket, HitNormal, World }

[Serializable]
public struct CueSocketBinding
{
    public string Key;
    public Transform Transform;
}
