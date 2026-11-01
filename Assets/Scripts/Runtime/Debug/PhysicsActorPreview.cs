using System;
using System.Linq;
using UnityEngine;
using Zelda.Simulation.Components;
using Zelda.Simulation.Configs;
using Zelda.Simulation.Math;
using Zelda.Simulation.Physics;

/// <summary>编辑模式预览配置，运行时通过 ViewMono 绑定实际 Actor。场景坐标只在创建/显式编辑位置时量化。</summary>
[ExecuteAlways, DisallowMultipleComponent]
public sealed class PhysicsActorPreview : ViewMono
{
    [SerializeField] private TextAsset sourceConfig;
    [SerializeField] private ActorConfig config = new ActorConfig();
    [SerializeField] private bool drawGizmos = true;
    [SerializeField] private Transform visual;
    private bool refreshVisual = true;
    public ActorConfig Config => config;
    public TextAsset SourceConfig => sourceConfig;
    public bool PendingConfig { get; private set; }
    public bool PendingPosition { get; private set; }
    public string ValidationMessage { get; private set; } = "";

    public void SetConfiguration(ActorConfig value)
    {
        config = JsonUtility.FromJson<ActorConfig>(JsonUtility.ToJson(value));
        NotifyChanged(false);
    }
    public void SetVisual(Transform value) { visual = value; refreshVisual = true; }
    public void NotifyChanged(bool position)
    { PendingConfig = true; PendingPosition |= position; refreshVisual = true; }
    private void OnValidate() { PendingConfig = true; refreshVisual = true; }
    public void ClearPending() { PendingConfig = false; PendingPosition = false; }
    public void Unbind() { base.Init(null); ClearPending(); }

    public FixVector3 ReadAuthoringPosition() => new FixVector3(Fix64.FromFloat(transform.position.x),
        Fix64.FromFloat(transform.position.y), Fix64.FromFloat(transform.position.z));

    public void ValidateConfig() => config.ValidatePhysics();

    public void ApplyPendingToActor()
    {
        ValidateConfig();
        foreach (ComponentConfig component in config.Components)
        {
            if (component.Type == nameof(BoxColliderComponent)) Actor.Components.Get<BoxColliderComponent>()!.ApplyConfig(component);
            if (component.Type == nameof(CapsuleColliderComponent)) Actor.Components.Get<CapsuleColliderComponent>()!.ApplyConfig(component);
            if (component.Type == nameof(CharacterControllerComponent)) Actor.Components.Get<CharacterControllerComponent>()!.ApplyConfig(component);
        }
        // 参数编辑不把经过浮点表现的角色位置写回；只有显式的位置手柄编辑才会执行。
        if (PendingPosition) Actor.Components.Get<TransformComponent>()!.Position = ReadAuthoringPosition();
        ClearPending(); refreshVisual = true;
    }

    private void Update()
    {
        // 测试场景由本组件移动 Visual；正式玩家的位置由 PositionViewMono 负责。
        if (Application.isPlaying && Actor != null && visual != null)
            transform.position = UnityPhysicsDebugDraw.Vector(Actor.Components.Get<TransformComponent>()!.Position);
        if (refreshVisual) { RefreshVisual(); refreshVisual = false; }
    }

    public void RefreshVisual()
    {
        if (visual == null) return;
        var box = config.Components.FirstOrDefault(c => c.Type == nameof(BoxColliderComponent));
        var capsule = config.Components.FirstOrDefault(c => c.Type == nameof(CapsuleColliderComponent));
        if (box != null)
        {
            var shape = (box.BoxCollider ?? new BoxColliderConfig()).CreateShape(FixVector3.Zero);
            visual.localPosition = UnityPhysicsDebugDraw.Vector(shape.Center);
            visual.localRotation = UnityPhysicsDebugDraw.Rotation(shape.Rotation);
            visual.localScale = UnityPhysicsDebugDraw.Vector(shape.HalfExtents) * 2f;
        }
        else if (capsule != null)
        {
            var shape = (capsule.CapsuleCollider ?? new CapsuleColliderConfig()).CreateShape(FixVector3.Zero);
            visual.localPosition = UnityPhysicsDebugDraw.Vector(shape.Center); visual.localRotation = Quaternion.identity;
            visual.localScale = new Vector3(shape.Radius.ToFloat() * 2, shape.Height.ToFloat() / 2, shape.Radius.ToFloat() * 2);
        }
    }

    private void OnDrawGizmos()
    {
        if (!drawGizmos) return;
        var draw = UnityPhysicsDebugDraw.Instance;
        if (Actor != null)
        {
            foreach (var component in Actor.Components.Ordered)
                if (component is IPhysicsDebugDrawable drawable) drawable.OnDraw(draw);
            return;
        }
        try
        {
            ValidateConfig(); ValidationMessage = "";
            FixVector3 position = ReadAuthoringPosition();
            foreach (var component in config.Components)
            {
                if (component.Type == nameof(BoxColliderComponent))
                {
                    var value = component.BoxCollider ?? new BoxColliderConfig();
                    if (value.Enabled) draw.Box(value.CreateShape(position), 0x52C9FFFF);
                }
                if (component.Type == nameof(CapsuleColliderComponent))
                {
                    var shape = (component.CapsuleCollider ?? new CapsuleColliderConfig()).CreateShape(position);
                    draw.Capsule(shape, 0xFFCF54FF);
                    var controller = config.Components.FirstOrDefault(c => c.Type == nameof(CharacterControllerComponent));
                    if (controller != null) draw.Capsule(shape.Inflated((controller.CharacterController ?? new CharacterControllerConfig()).SkinWidth), 0x48E89488);
                }
            }
        }
        catch (Exception exception) when (exception is ArgumentException || exception is OverflowException)
        { ValidationMessage = exception.Message; }
    }
}
