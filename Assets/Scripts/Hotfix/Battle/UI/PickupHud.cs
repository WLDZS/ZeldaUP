using DG.Tweening;
using UnityEngine;
using Zelda.Simulation.Actors;
using Zelda.Simulation.Components;
using Zelda.Simulation.Events;
using Zelda.Simulation.Math;
using Zelda.Simulation.World;

/// <summary>复用共享拾取候选，只提示本人当前可以拾取的最近物品。</summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(200)]
public sealed class PickupHud : MonoBehaviour
{
    [SerializeField] private MobilePressButton button;
    [SerializeField] private CanvasGroup availability;
    [SerializeField] private TouchControlFeedback feedback;
    [SerializeField] private RectTransform markerVisual;
    [SerializeField] private CanvasGroup markerGroup;
    [SerializeField, Min(0f)] private float markerGap = 14f;

    private ClientRoot root;
    private ActorBase target;
    private ActorView targetView;
    private Renderer[] targetRenderers = System.Array.Empty<Renderer>();
    private Canvas canvas;
    private Camera worldCamera;
    private Tween visibilityTween;
    private Sequence markerTween;
    private System.IDisposable stoppedSubscription;
    private bool subscribed;
    private bool visible;
    private bool markerVisible;

    private void Awake() => Clear();

    public void Bind(ClientRoot value)
    {
        canvas = GetComponentInParent<Canvas>();
        if (!ReferenceEquals(root, value))
        {
            Unbind();
            root = value;
        }
        if (root != null && isActiveAndEnabled) Connect();
    }

    private void OnEnable()
    {
        if (root != null) Connect();
    }

    private void Connect()
    {
        if (subscribed) return;
        root.WorldChanged += WorldChanged;
        root.Client.SnapshotRestoring += Clear;
        stoppedSubscription = root.Events.Subscribe<SimulationStopped>(_ => Clear());
        subscribed = true;
        Clear();
    }

    private void Disconnect()
    {
        if (!subscribed) return;
        root.WorldChanged -= WorldChanged;
        root.Client.SnapshotRestoring -= Clear;
        stoppedSubscription.Dispose();
        stoppedSubscription = null;
        subscribed = false;
    }

    public void Unbind()
    {
        Disconnect();
        root = null;
        Clear();
    }

    private void OnDisable()
    {
        Disconnect();
        Clear();
    }

    private void WorldChanged(SimulationWorld value) => Clear();

    private void LateUpdate() => RefreshTarget();

    // 按下时重新查询，避免使用上一画面已经离开范围或被别人取得的提示。
    internal bool CanPickUp()
    {
        if (!isActiveAndEnabled) return false;
        RefreshTarget();
        return visible;
    }

    private void RefreshTarget()
    {
        SimulationWorld world = root?.World;
        ActorBase candidate = null;
        ActorView view = null;
        if (root != null && root.IsRunning && root.Input.BattleInputEnabled && world != null && !world.IsReplaying
            && world.LocalActorId != 0)
        {
            ActorBase player = world.GetActor(world.LocalActorId);
            if (player != null) candidate = world.Pickups.FindCandidate(player);
            if (candidate != null && (!root.Views.TryGetView(candidate.Id, out view)
                || !view.isActiveAndEnabled))
            {
                candidate = null;
                view = null;
            }
        }

        if (!ReferenceEquals(candidate, target) || targetView != view)
        {
            HideMarker();
            target = candidate;
            targetView = candidate != null ? view : null;
            targetRenderers = targetView != null ? targetView.GetComponentsInChildren<Renderer>(true)
                : System.Array.Empty<Renderer>();
        }
        bool show = target != null && TryPositionMarker(world);
        SetVisible(show);
        if (show) ShowMarker();
        else HideMarker();
    }

    private bool TryPositionMarker(SimulationWorld world)
    {
        if (worldCamera == null || !worldCamera.isActiveAndEnabled) worldCamera = Camera.main;
        if (worldCamera == null) return false;

        bool found = false;
        Bounds bounds = default;
        foreach (Renderer renderer in targetRenderers)
        {
            if (renderer == null || !renderer.enabled || renderer.forceRenderingOff
                || !renderer.gameObject.activeInHierarchy
                || (worldCamera.cullingMask & (1 << renderer.gameObject.layer)) == 0
                || !(renderer is MeshRenderer || renderer is SkinnedMeshRenderer)) continue;
            if (!found) bounds = renderer.bounds;
            else bounds.Encapsulate(renderer.bounds);
            found = true;
        }
        if (!found) return false;

        Vector3 center = worldCamera.WorldToScreenPoint(bounds.center);
        if (center.z <= worldCamera.nearClipPlane || !worldCamera.pixelRect.Contains(center)) return false;
        for (int x = -1; x <= 1; x += 2)
        for (int y = -1; y <= 1; y += 2)
        for (int z = -1; z <= 1; z += 2)
        {
            Vector3 corner = bounds.center + Vector3.Scale(bounds.extents, new Vector3(x, y, z));
            Vector3 point = worldCamera.WorldToScreenPoint(corner);
            if (point.z <= worldCamera.nearClipPlane) return false;
        }

        // 只影响提示显隐；用相机位置只读查询共享静态盒，不将表现浮点值写回模拟。
        Vector3 cameraPosition = worldCamera.transform.position;
        var origin = new FixVector3(Fix64.FromFloat(cameraPosition.x), Fix64.FromFloat(cameraPosition.y), Fix64.FromFloat(cameraPosition.z));
        var destination = new FixVector3(Fix64.FromFloat(bounds.center.x), Fix64.FromFloat(bounds.max.y), Fix64.FromFloat(bounds.center.z));
        uint mask = world.GetActor(world.LocalActorId).Components.Get<CharacterControllerComp>()?.CollisionMask ?? 1u;
        if (world.Physics.SweepSphere(origin, Fix64.FromRatio(1, 100), destination - origin, mask, target.Id)) return false;

        var parent = (RectTransform)markerVisual.parent;
        Camera uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        // 对准共享物品根锚点（武器握柄附近），不让弯刀/长枪的空白包围盒把提示推向旁边物品。
        Vector3 anchor = worldCamera.WorldToScreenPoint(targetView.transform.position);
        if (anchor.z <= worldCamera.nearClipPlane || !worldCamera.pixelRect.Contains(anchor)) return false;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent,
            anchor, uiCamera, out Vector2 position)) return false;
        position.y += markerGap;
        Vector2 size = markerVisual.rect.size;
        if (!parent.rect.Contains(position + new Vector2(-size.x * .5f, 0f))
            || !parent.rect.Contains(position + new Vector2(size.x * .5f, size.y))) return false;
        markerVisual.anchoredPosition = position;
        return true;
    }

    private void ShowMarker()
    {
        if (markerVisible) return;
        markerVisible = true;
        markerVisual.localScale = Vector3.one * .9f;
        markerTween = DOTween.Sequence()
            .Join(markerGroup.DOFade(1f, .15f))
            .Join(markerVisual.DOScale(1f, .15f))
            .SetEase(Ease.OutQuad).SetUpdate(true).SetRecyclable(false)
            .OnKill(() => markerTween = null);
    }

    private void HideMarker()
    {
        markerVisible = false;
        markerTween?.Kill();
        if (markerGroup != null)
        {
            markerGroup.alpha = 0f;
            markerGroup.interactable = markerGroup.blocksRaycasts = false;
        }
        if (markerVisual != null) markerVisual.localScale = Vector3.one;
    }

    private void SetVisible(bool value)
    {
        if (visible == value) return;
        visible = value;
        button.interactable = value;
        availability.interactable = availability.blocksRaycasts = value;
        if (!value)
        {
            button.ResetPress();
            feedback.ResetFeedback();
        }
        visibilityTween?.Kill();
        visibilityTween = availability.DOFade(value ? 1f : 0f, value ? .16f : .18f)
            .SetEase(Ease.OutQuad).SetUpdate(true).SetRecyclable(false)
            .OnKill(() => visibilityTween = null);
    }

    private void Clear()
    {
        HideMarker();
        target = null;
        targetView = null;
        targetRenderers = System.Array.Empty<Renderer>();
        worldCamera = null;
        visible = false;
        visibilityTween?.Kill();
        // 场景卸载时图形可能先于输入解绑被销毁。
        if (button != null)
        {
            button.interactable = false;
            button.ResetPress();
        }
        if (feedback != null) feedback.ResetFeedback();
        if (availability != null)
        {
            availability.alpha = 0f;
            availability.interactable = availability.blocksRaycasts = false;
        }
    }
}
