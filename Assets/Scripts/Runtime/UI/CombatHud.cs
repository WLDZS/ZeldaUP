using System.Collections.Generic;
using UnityEngine;
using Zelda.Simulation.Actors;
using Zelda.Simulation.Components;
using Zelda.Simulation.World;

/// <summary>画面阶段读取最终生命状态；本人常显，对手在受击后短暂显示。</summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(200)]
public sealed class CombatHud : MonoBehaviour
{
    [SerializeField] private HealthBar localBar;
    [SerializeField] private StaminaBar localStamina;
    [SerializeField] private HealthBar opponentBarTemplate;
    [SerializeField] private RectTransform opponentBars;
    [SerializeField] private Vector3 worldOffset = new Vector3(0f, 2.1f, 0f);
    [SerializeField, Min(0f)] private float opponentVisibleSeconds = 3f;

    private sealed class Opponent
    {
        public ActorBase Actor;
        public ActorView View;
        public HealthBar Bar;
        public float VisibleUntil;
    }

    private readonly Dictionary<long, Opponent> opponents = new Dictionary<long, Opponent>();
    private readonly HashSet<long> seen = new HashSet<long>();
    private readonly List<long> removed = new List<long>();
    private ClientRoot root;
    private SimulationWorld world;
    private ActorBase localActor;
    private Canvas canvas;
    private Camera worldCamera;
    private float nextCameraLookup;
    private bool subscribed;

    private void Awake()
    {
        canvas = GetComponentInParent<Canvas>();
        opponentBarTemplate.gameObject.SetActive(false);
    }

    public void Bind(ClientRoot value)
    {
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
        root.Client.SnapshotRestoring += ClearHud;
        subscribed = true;
        ClearHud();
    }

    private void Disconnect()
    {
        if (!subscribed) return;
        root.WorldChanged -= WorldChanged;
        root.Client.SnapshotRestoring -= ClearHud;
        subscribed = false;
    }

    public void Unbind()
    {
        Disconnect();
        root = null;
        ClearHud();
    }

    private void OnDisable()
    {
        Disconnect();
        ClearHud();
    }

    private void WorldChanged(SimulationWorld value) => ClearHud();

    private void LateUpdate()
    {
        if (root == null) return;
        SimulationWorld current = root.World;
        if (!ReferenceEquals(world, current))
        {
            ClearHud();
            world = current;
        }
        if (world == null || world.IsReplaying) return;

        ActorBase actor = world.LocalActorId != 0 ? world.GetActor(world.LocalActorId) : null;
        if (!ReferenceEquals(actor, localActor))
        {
            localBar.Clear();
            localStamina.Clear();
            localActor = actor;
        }
        CombatStateComp combat = actor?.Components.Get<CombatStateComp>();
        if (combat != null)
        {
            localBar.SetHealth(combat.Health.ToFloat(), combat.MaxHealth.ToFloat(), combat.LastDamageFrame, combat.IsLowHealth);
            localBar.SetVisible(true);
            if (combat.IsDead) localStamina.Clear();
            else localStamina.SetStamina(combat.Stamina.ToFloat(), combat.MaxStamina.ToFloat(), combat.IsStaminaExhausted);
        }
        else
        {
            localBar.SetVisible(false, true);
            localStamina.Clear();
        }

        if ((worldCamera == null || !worldCamera.isActiveAndEnabled) && Time.unscaledTime >= nextCameraLookup)
        {
            worldCamera = Camera.main;
            nextCameraLookup = Time.unscaledTime + 1f;
        }
        seen.Clear();
        foreach (ActorBase opponentActor in world.Actors)
        {
            if (opponentActor.Id == world.LocalActorId
                || !root.Views.TryGetView(opponentActor.Id, out ActorView view)
                || view.Timeline == null || view.Timeline.ReferenceFrame <= 0) continue;
            ActorViewTimeline.State state = view.Timeline.Current;
            if (state.MaxHealth <= 0f) continue;
            seen.Add(opponentActor.Id);
            if (opponents.TryGetValue(opponentActor.Id, out Opponent entry)
                && (!ReferenceEquals(entry.Actor, opponentActor) || entry.View != view))
            {
                RemoveOpponent(opponentActor.Id);
                entry = null;
            }
            if (entry == null)
            {
                HealthBar bar = Instantiate(opponentBarTemplate, opponentBars);
                bar.gameObject.SetActive(true);
                entry = new Opponent { Actor = opponentActor, View = view, Bar = bar };
                opponents.Add(opponentActor.Id, entry);
            }
            if (entry.Bar.SetHealth(state.Health, state.MaxHealth, state.LastDamageFrame, state.IsLowHealth))
                entry.VisibleUntil = Time.unscaledTime + opponentVisibleSeconds;
            bool show = worldCamera != null && worldCamera.isActiveAndEnabled
                && Time.unscaledTime < entry.VisibleUntil && view.gameObject.activeInHierarchy
                && !root.Views.IsObscured(opponentActor.Id);
            if (show)
            {
                Vector3 point = worldCamera.WorldToScreenPoint(view.transform.position + worldOffset);
                Camera uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
                Vector2 position = default;
                show = point.z > 0f && RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    opponentBars, point, uiCamera, out position) && opponentBars.rect.Contains(position);
                if (show) ((RectTransform)entry.Bar.transform).anchoredPosition = position;
            }
            entry.Bar.SetVisible(show, root.Views.IsObscured(opponentActor.Id));
        }
        removed.Clear();
        foreach (long id in opponents.Keys)
            if (!seen.Contains(id)) removed.Add(id);
        foreach (long id in removed) RemoveOpponent(id);
    }

    private void RemoveOpponent(long id)
    {
        HealthBar bar = opponents[id].Bar;
        opponents.Remove(id);
        if (bar == null) return;
        bar.Clear();
        if (Application.isPlaying) Destroy(bar.gameObject);
        else DestroyImmediate(bar.gameObject);
    }

    private void ClearHud()
    {
        localBar.Clear();
        localStamina.Clear();
        foreach (Opponent entry in opponents.Values)
        {
            if (entry.Bar == null) continue;
            entry.Bar.Clear();
            if (Application.isPlaying) Destroy(entry.Bar.gameObject);
            else DestroyImmediate(entry.Bar.gameObject);
        }
        opponents.Clear();
        seen.Clear();
        removed.Clear();
        localActor = null;
        world = null;
        worldCamera = null;
        nextCameraLookup = 0f;
    }
}
