using UnityEngine;
using Zelda.Simulation.Actors;

/// <summary>确认死亡后创建独立尸体；骨骼和消失计时只属于客户端表现。</summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(300)]
public sealed class RagdollView : ActorView, IConfirmedActorView, IResettableActorView
{
    [SerializeField, InspectorName("布娃娃预制体")]
    private GameObject corpsePrefab;
    [SerializeField, InspectorName("存活模型")]
    private Transform visualRoot;
    [SerializeField, Min(0.1f), InspectorName("尸体保留时间（秒）")]
    private float lifetime = 10f;

    private RagdollWorld corpses;
    private Vector3 deathVelocity;
    private PlayerAnimView animationView;
    private ClothProxyDriver cloth;
    private long baseline, deathFrame, displayedDeath;
    private bool confirmed, confirmedDead, awaitingBaseline, hidden, animationWasEnabled;
    private bool clothWasEnabled;

    public void Bind(RagdollWorld value) => corpses = value;

    public override void Init(ActorBase actor)
    {
        ShowLivingModel();
        base.Init(actor);
        animationView = GetComponent<PlayerAnimView>();
        cloth = GetComponent<ClothProxyDriver>();
        baseline = actor.World.Frame;
        deathFrame = displayedDeath = 0;
        confirmed = confirmedDead = awaitingBaseline = false;
    }

    public void RecordConfirmed(long frame, in ActorViewTimeline.State state)
    {
        if (!state.Data.HasCombatState) return;
        bool dead = state.Data.Health <= 0f;
        if (dead && (!confirmedDead || deathFrame != state.Data.LastDamageFrame))
            deathVelocity = state.Velocity;
        if (awaitingBaseline)
        {
            baseline = frame;
            awaitingBaseline = false;
        }
        deathFrame = state.Data.LastDamageFrame;
        confirmedDead = dead;
        confirmed = true;
    }

    /// <summary>完整快照成为新的显示基准，已结束的死亡不会重新生成尸体。</summary>
    public void ResetPresentation()
    {
        confirmed = false;
        awaitingBaseline = true;
    }

    private void LateUpdate()
    {
        if (!confirmed) return;
        bool dead = confirmedDead;
        if (Timeline != null)
            dead &= Timeline.Current.Data.Health <= 0f && Timeline.Current.Data.LastDamageFrame >= deathFrame;
        if (!dead)
        {
            // 复活也遵循远端显示时间线，不能用较新的确认状态提前显出活体。
            if (hidden && Timeline != null && Timeline.Current.Data.Health <= 0f) return;
            ShowLivingModel();
            return;
        }
        if (hidden) return;

        if (deathFrame > baseline && deathFrame > displayedDeath)
        {
            Vector3 velocity = Timeline != null ? Timeline.Current.Velocity : deathVelocity;
            // 朝向在模型节点，角色根本身不一定旋转。
            corpses.Spawn(corpsePrefab, transform, lifetime, velocity - visualRoot.forward * 0.6f,
                animationView != null ? animationView.Weapon : null);
            displayedDeath = deathFrame;
        }
        // 从新快照加入时也要隐藏已经死亡的模型，但不补播旧尸体。
        visualRoot.gameObject.SetActive(false);
        if (cloth != null)
        {
            clothWasEnabled = cloth.enabled;
            cloth.enabled = false;
        }
        if (animationView != null)
        {
            animationWasEnabled = animationView.enabled;
            animationView.enabled = false;
        }
        hidden = true;
    }

    private void ShowLivingModel()
    {
        if (!hidden) return;
        visualRoot.gameObject.SetActive(true);
        if (cloth != null) cloth.enabled = clothWasEnabled;
        if (animationView != null) animationView.enabled = animationWasEnabled;
        hidden = false;
    }
}
