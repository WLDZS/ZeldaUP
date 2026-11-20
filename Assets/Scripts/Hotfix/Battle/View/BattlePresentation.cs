using System;
using UnityEngine;
using Zelda.Core;
using Zelda.Simulation.Battle;
using Zelda.Simulation.Components;
using Zelda.Simulation.Snapshots;
using Zelda.Simulation.World;

/// <summary>确认比赛身份与观战目标；不修改模拟名册、控制关系或胜负。</summary>
public sealed class BattlePresentation : SystemBaseProc, IFrameUpdate
{
    private readonly ClientProc client;
    private readonly InputProc input;
    private readonly ActorViews views;
    public override int UpdateOrder => 110;
    public WorldSnapshot ConfirmedSnapshot => client.ConfirmedSnapshot;
    public BattleCircleState Circle => ConfirmedSnapshot == null ? default
        : BattleMatch.GetCircle(ConfirmedSnapshot.Match, ConfirmedSnapshot.Frame);
    public bool IsSpectating { get; private set; }
    public long ObservedPlayerId { get; private set; }
    public long ObservedActorId { get; private set; }
    public PlayerView TargetView { get; private set; }
    public event Action<PlayerView> TargetViewChanged;

    public BattlePresentation(ClientProc client, InputProc input, ActorViews views)
    {
        this.client = client;
        this.input = input;
        this.views = views;
    }

    public void RecordConfirmed(WorldSnapshot snapshot) => RefreshControlGate();

    /// <summary>网络协调后采集设备前调用；淘汰、倒计时和终局都不能继续提交战斗动作。</summary>
    public void RefreshControlGate()
    {
        WorldSnapshot snapshot = ConfirmedSnapshot;
        BattleMatchSnapshot match = snapshot?.Match;
        bool formal = match != null && match.Phase != BattleMatchPhase.None;
        BattleParticipant local = formal ? FindParticipant(match, client.PlayerId) : null;
        IsSpectating = formal && match.Phase == BattleMatchPhase.Active
            && (local == null || local.Status != BattleParticipantStatus.Alive);
        bool enabled = snapshot != null && client.World != null && client.World.LocalActorId != 0
            && (formal ? match.Phase == BattleMatchPhase.Active && local?.Status == BattleParticipantStatus.Alive
                : client.World.GetActor(client.World.LocalActorId).Components.Get<CombatStateComp>()?.IsDead != true);
        input.SetBattleInputEnabled(enabled);

        if (IsSpectating)
        {
            BattleParticipant target = FindParticipant(match, ObservedPlayerId);
            if (target == null || target.Status != BattleParticipantStatus.Alive) SelectSpectator(match, 1);
        }
        else
        {
            bool followLocal = !formal || match.Phase == BattleMatchPhase.Countdown
                || match.Phase == BattleMatchPhase.Active && local?.Status == BattleParticipantStatus.Alive;
            ObservedPlayerId = followLocal ? client.PlayerId : 0;
            ObservedActorId = followLocal ? local?.ActorId ?? client.World?.LocalActorId ?? 0 : 0;
        }
        RefreshTargetView();
    }

    public void CycleSpectator(int direction)
    {
        if (!IsSpectating || direction == 0) return;
        SelectSpectator(ConfirmedSnapshot.Match, direction > 0 ? 1 : -1);
        RefreshTargetView();
    }

    private void SelectSpectator(BattleMatchSnapshot match, int direction)
    {
        BattleParticipant[] participants = match.Participants;
        int current = Array.FindIndex(participants, value => value.PlayerId == ObservedPlayerId);
        if (current < 0) current = direction > 0 ? -1 : 0;
        for (int i = 1; i <= participants.Length; i++)
        {
            int index = (current + direction * i + participants.Length) % participants.Length;
            BattleParticipant candidate = participants[index];
            if (candidate.Status != BattleParticipantStatus.Alive) continue;
            ObservedPlayerId = candidate.PlayerId;
            ObservedActorId = candidate.ActorId;
            return;
        }
        ObservedPlayerId = ObservedActorId = 0;
    }

    private static BattleParticipant FindParticipant(BattleMatchSnapshot match, long playerId)
        => Array.Find(match.Participants, value => value.PlayerId == playerId);

    private void RefreshTargetView()
    {
        PlayerView next = ObservedActorId != 0 && views.TryGetView(ObservedActorId, out ActorView view)
            ? view.GetComponent<PlayerView>() : null;
        SetTargetView(next);
    }

    private void SetTargetView(PlayerView view)
    {
        // Unity 已销毁的旧对象仍需发布解绑，不能用重载 == 把它与 null 视为同一引用。
        if (ReferenceEquals(TargetView, view)) return;
        TargetView = view;
        try { TargetViewChanged?.Invoke(view); }
        catch (Exception error) { Debug.LogException(error); }
    }

    // ActorView 可能晚于确认快照创建，画面阶段再绑定实际可用的目标。
    public void Update(TimeSpan elapsed) => RefreshControlGate();

    public void BindWorld(SimulationWorld world) => Reset();

    public void Reset()
    {
        input.SetBattleInputEnabled(false);
        IsSpectating = false;
        ObservedPlayerId = ObservedActorId = 0;
        SetTargetView(null);
    }

    protected internal override void Destroy()
    {
        Reset();
        TargetViewChanged = null;
    }
}
