using UnityEngine;

/// <summary>玩家的表现入口，提供摄像机等表现功能需要的引用。</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(PositionViewMono))]
public sealed class PlayerViewMono : ViewMono
{
    [SerializeField, InspectorName("摄像机环绕目标")]
    [Tooltip("拖入此预制体内部的 CameraTarget 节点。")]
    private Transform cameraTarget;

    public Transform CameraTarget => cameraTarget;
}
