using System;
using UnityEngine;

/// <summary>由原版 WBR 导入的动画剑光矩阵；坐标转换与原版平滑在导入时完成。</summary>
[CreateAssetMenu(menuName = "Zelda/剑光轨迹", fileName = "SwordBlurData")]
public sealed class SwordBlurData : ScriptableObject
{
    [Serializable]
    public sealed class Animation
    {
        public string Key;
        public float FrameCount, StartFrame, EndFrame;
        public Matrix4x4[] WeaponFrames = Array.Empty<Matrix4x4>();
        public Matrix4x4[] BaseFrames = Array.Empty<Matrix4x4>();
    }

    public Animation[] Animations = Array.Empty<Animation>();

    public Animation Find(string key)
    {
        foreach (Animation animation in Animations)
            if (animation != null && animation.Key == key) return animation;
        return null;
    }
}
