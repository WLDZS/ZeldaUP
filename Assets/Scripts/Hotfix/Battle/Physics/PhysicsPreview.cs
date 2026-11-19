using System;
using System.Linq;
using UnityEngine;
using Zelda.Simulation.Components;
using Zelda.Simulation.Configs;
using Zelda.Simulation.Math;
using Zelda.Simulation.Physics;

/// <summary>编辑模式预览配置，运行时通过 ActorView 绑定实际 Actor。场景坐标只在创建/显式编辑位置时量化。</summary>
[ExecuteAlways, DisallowMultipleComponent]
public sealed class PhysicsPreview : ActorView
{
    // 配置与预览资源
    [SerializeField] private TextAsset sourceConfig;
    [SerializeField] private ActorConfig config = new ActorConfig();
    [SerializeField] private bool drawGizmos = true;
    [SerializeField] private Transform visual;

    // 刷新与待提交编辑状态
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
        foreach (CompConfig component in config.Components)
        {
            if (component.Type == nameof(BoxColliderComp)) Actor.Components.Get<BoxColliderComp>()!.ApplyConfig(component);
            if (component.Type == nameof(CapsuleColliderComp)) Actor.Components.Get<CapsuleColliderComp>()!.ApplyConfig(component);
            if (component.Type == nameof(CharacterControllerComp)) Actor.Components.Get<CharacterControllerComp>()!.ApplyConfig(component);
        }
        // 参数编辑不把经过浮点表现的角色位置写回；只有显式的位置手柄编辑才会执行。
        if (PendingPosition) Actor.Components.Get<TransformComp>()!.Position = ReadAuthoringPosition();
        ClearPending(); refreshVisual = true;
    }

    private void Update()
    {
        // 测试场景由本组件移动 Visual；正式玩家的位置由 PositionView 负责。
        if (Application.isPlaying && Actor != null && visual != null)
            transform.position = PhysicsGizmos.Vector(Actor.Components.Get<TransformComp>()!.Position);
        if (refreshVisual) { RefreshVisual(); refreshVisual = false; }
    }

    public void RefreshVisual()
    {
        if (visual == null) return;
        var box = config.Components.FirstOrDefault(c => c.Type == nameof(BoxColliderComp));
        var capsule = config.Components.FirstOrDefault(c => c.Type == nameof(CapsuleColliderComp));
        if (box != null)
        {
            var shape = (box.BoxCollider ?? new BoxColliderConfig()).CreateShape(FixVector3.Zero);
            visual.localPosition = PhysicsGizmos.Vector(shape.Center);
            visual.localRotation = PhysicsGizmos.Rotation(shape.Rotation);
            visual.localScale = PhysicsGizmos.Vector(shape.HalfExtents) * 2f;
        }
        else if (capsule != null)
        {
            var shape = (capsule.CapsuleCollider ?? new CapsuleColliderConfig()).CreateShape(FixVector3.Zero);
            visual.localPosition = PhysicsGizmos.Vector(shape.Center); visual.localRotation = Quaternion.identity;
            visual.localScale = new Vector3(shape.Radius.ToFloat() * 2, shape.Height.ToFloat() / 2, shape.Radius.ToFloat() * 2);
        }
    }

    private void OnDrawGizmos()
    {
        if (!drawGizmos) return;
        var draw = PhysicsGizmos.Instance;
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
                if (component.Type == nameof(BoxColliderComp))
                {
                    var value = component.BoxCollider ?? new BoxColliderConfig();
                    if (value.Enabled) draw.Box(value.CreateShape(position), 0x52C9FFFF);
                }
                if (component.Type == nameof(CapsuleColliderComp))
                {
                    var shape = (component.CapsuleCollider ?? new CapsuleColliderConfig()).CreateShape(position);
                    draw.Capsule(shape, 0xFFCF54FF);
                    var controller = config.Components.FirstOrDefault(c => c.Type == nameof(CharacterControllerComp));
                    if (controller != null) draw.Capsule(shape.Inflated((controller.CharacterController ?? new CharacterControllerConfig()).SkinWidth), 0x48E89488);
                }
            }
        }
        catch (Exception exception) when (exception is ArgumentException || exception is OverflowException)
        { ValidationMessage = exception.Message; }
    }
}
