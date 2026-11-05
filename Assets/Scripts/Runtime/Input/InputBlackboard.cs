using System;
using UnityEngine;

/// <summary>
/// 保存当前帧的相机输入。
/// </summary>
[Serializable]
public sealed class InputBlackboard
{
    [SerializeField, Tooltip("当前帧视角位移；鼠标为像素，触摸已换算到参考分辨率，尚未应用灵敏度。")]
    private Vector2 lookInput;

    public Vector2 LookInput => lookInput;

    internal void SetLookInput(Vector2 look)
    {
        lookInput = look;
    }

    internal void Clear()
    {
        lookInput = Vector2.zero;
    }
}
