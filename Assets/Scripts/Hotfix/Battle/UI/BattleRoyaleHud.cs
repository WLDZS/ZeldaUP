using System;
using System.Linq;
using TMPro;
using UnityEngine;
using Zelda.Client;
using Zelda.HotUpdate;
using Zelda.Simulation.Battle;
using Zelda.Simulation.Configs;
using Zelda.Simulation.Items;
using Zelda.Simulation.Math;
using Zelda.Simulation.Snapshots;

/// <summary>大逃杀的确认状态、观战和个人离场入口；不参与模拟或胜负判定。</summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(210)]
public sealed class BattleRoyaleHud : MonoBehaviour
{
    [SerializeField] private RootProcMono rootProc;
    [SerializeField] private RectTransform safeArea;
    [SerializeField] private GameObject battlePanel;
    [SerializeField] private TMP_Text aliveText;
    [SerializeField] private TMP_Text timeText;
    [SerializeField] private TMP_Text circleText;
    [SerializeField] private TMP_Text phaseText;
    [SerializeField] private GameObject inventoryPanel;
    [SerializeField] private TMP_Text weaponText;
    [SerializeField] private TMP_Text supplyText;
    [SerializeField] private TMP_Text throwableText;
    [SerializeField] private TMP_Text itemActionText;
    [SerializeField] private UnityEngine.UI.Image supplyIcon;
    [SerializeField] private UnityEngine.UI.Image throwableIcon;
    [SerializeField] private Sprite emptySupplySprite;
    [SerializeField] private Sprite emptyThrowableSprite;
    [SerializeField] private Sprite healthSupplySprite;
    [SerializeField] private Sprite staminaSupplySprite;
    [SerializeField] private Sprite smokeSprite;
    [SerializeField] private Sprite bombSprite;
    [SerializeField] private UnityEngine.UI.Button supplyButton;
    [SerializeField] private MobilePressButton throwButton;
    [SerializeField] private GameObject spectatorPanel;
    [SerializeField] private TMP_Text spectatorText;
    [SerializeField] private TMP_Text placementText;
    [SerializeField] private UnityEngine.UI.Button previousButton;
    [SerializeField] private UnityEngine.UI.Button nextButton;
    [SerializeField] private UnityEngine.UI.Button spectatorReturnButton;
    [SerializeField] private GameObject resultPanel;
    [SerializeField] private TMP_Text resultTitle;
    [SerializeField] private TMP_Text resultSummary;
    [SerializeField] private GameObject resultHeader;
    [SerializeField] private TMP_Text[] resultRows;
    [SerializeField] private TMP_Text[] resultStats;
    [SerializeField] private UnityEngine.UI.Button resultReturnButton;
    [SerializeField] private TMP_Text returnFeedback;

    private ClientRoot root;
    private Func<BattleRoomNavigationState> readNavigation;
    private Action requestReturnToRoom;
    private Rect lastSafeArea;
    private Vector2Int lastScreenSize;
    private WorldSnapshot renderedSnapshot;
    private bool hasSupply;
    private bool hasThrowable;

    public bool ShowsReturnButton => isActiveAndEnabled
        && (spectatorPanel.activeInHierarchy || resultPanel.activeInHierarchy);

    private void Awake()
    {
        if (safeArea == null || battlePanel == null || aliveText == null || timeText == null
            || circleText == null || phaseText == null || weaponText == null || supplyText == null
            || throwableText == null || itemActionText == null || inventoryPanel == null || supplyButton == null || throwButton == null
            || supplyIcon == null || throwableIcon == null || healthSupplySprite == null || staminaSupplySprite == null
            || smokeSprite == null || bombSprite == null || emptySupplySprite == null || emptyThrowableSprite == null
            || spectatorPanel == null || spectatorText == null || placementText == null
            || previousButton == null || nextButton == null || spectatorReturnButton == null
            || resultPanel == null || resultTitle == null || resultSummary == null
            || resultHeader == null || resultRows == null || resultRows.Length != 10 || resultStats == null
            || resultStats.Length != resultRows.Length || resultReturnButton == null || returnFeedback == null)
            throw new InvalidOperationException("大逃杀HUD必须完整绑定状态、物品栏、观战与10条结算记录。");
        Clear();
        ApplySafeArea();
    }

    private void Start()
    {
        if (root != null) return;
        if (rootProc == null) throw new InvalidOperationException("大逃杀HUD必须绑定场景中的RootProcMono。");
        Bind(rootProc.Root);
    }

    public void Bind(ClientRoot value)
    {
        root = value;
        Clear();
    }

    public void Unbind()
    {
        root = null;
        Clear();
    }

    public void BindRoomNavigation(Func<BattleRoomNavigationState> readState, Action returnToRoom)
    {
        readNavigation = readState;
        requestReturnToRoom = returnToRoom;
    }

    private void OnEnable()
    {
        supplyButton.onClick.AddListener(UseSupply);
        throwButton.onClick.AddListener(Throw);
        throwButton.Released += ReleaseThrow;
        throwButton.Dragged += DragThrowAim;
        previousButton.onClick.AddListener(Previous);
        nextButton.onClick.AddListener(Next);
        spectatorReturnButton.onClick.AddListener(ReturnToRoom);
        resultReturnButton.onClick.AddListener(ReturnToRoom);
    }

    private void OnDisable()
    {
        supplyButton.onClick.RemoveListener(UseSupply);
        throwButton.onClick.RemoveListener(Throw);
        throwButton.Released -= ReleaseThrow;
        throwButton.Dragged -= DragThrowAim;
        root?.Input.ReleaseThrow();
        previousButton.onClick.RemoveListener(Previous);
        nextButton.onClick.RemoveListener(Next);
        spectatorReturnButton.onClick.RemoveListener(ReturnToRoom);
        resultReturnButton.onClick.RemoveListener(ReturnToRoom);
        Clear();
    }

    private void LateUpdate()
    {
        if (Screen.safeArea != lastSafeArea || Screen.width != lastScreenSize.x || Screen.height != lastScreenSize.y)
            ApplySafeArea();
        Refresh();
    }

    private void Refresh()
    {
        WorldSnapshot snapshot = root?.Battle.ConfirmedSnapshot;
        BattleMatchSnapshot match = snapshot?.Match;
        if (match == null || match.Phase == BattleMatchPhase.None)
        {
            Clear();
            return;
        }

        bool finished = match.Phase == BattleMatchPhase.Finished || match.Phase == BattleMatchPhase.Cancelled;
        bool spectating = root.Battle.IsSpectating;
        battlePanel.SetActive(!finished);
        spectatorPanel.SetActive(!finished && spectating);
        resultPanel.SetActive(finished);
        inventoryPanel.SetActive(!spectating);
        BattleParticipant local = Array.Find(match.Participants, value => value.PlayerId == root.Client.PlayerId);
        if (!ReferenceEquals(renderedSnapshot, snapshot))
        {
            renderedSnapshot = snapshot;
            aliveText.text = $"存活 {match.Participants.Count(value => value.Status == BattleParticipantStatus.Alive)} / {match.Participants.Length}";
            long elapsed = (finished ? match.EndFrame : snapshot.Frame) - match.StartFrame;
            timeText.text = BattleHudText.FormatTime(elapsed, snapshot.TickRate);
            if (match.Phase == BattleMatchPhase.Countdown)
            {
                long seconds = (Math.Max(0, match.StartFrame - snapshot.Frame) + snapshot.TickRate - 1) / snapshot.TickRate;
                phaseText.text = $"即将开战 {seconds}";
                circleText.text = "等待比赛开始";
            }
            else
            {
                phaseText.text = string.Empty;
                BattleCircleState circle = root.Battle.Circle;
                long seconds = (Math.Max(0, circle.StageEndFrame - snapshot.Frame) + snapshot.TickRate - 1) / snapshot.TickRate;
                circleText.text = circle.IsVanished ? "安全区已消失"
                    : $"第 {circle.StageIndex + 1} 阶段 · {seconds} 秒\n半径 {circle.Radius.ToFloat():0.#} → {circle.NextRadius.ToFloat():0.#} 米";
            }
            if (!finished && root.World != null) RefreshInventory(snapshot, local?.ActorId ?? 0);
            if (finished) RefreshResult(match, local, snapshot.TickRate);
        }
        supplyButton.interactable = root.Input.BattleInputEnabled && hasSupply;
        throwButton.interactable = root.Input.BattleInputEnabled && hasThrowable;
        supplyButton.targetGraphic.raycastTarget = supplyButton.interactable;
        throwButton.targetGraphic.raycastTarget = throwButton.interactable;
        if (spectating)
        {
            placementText.text = local == null ? "本局观战" : local.Status == BattleParticipantStatus.Forfeited
                ? $"已弃权 · 第 {local.Rank} 名" : $"本局第 {local.Rank} 名";
            BattleParticipant target = Array.Find(match.Participants, value => value.PlayerId == root.Battle.ObservedPlayerId);
            spectatorText.text = target == null ? "等待最终成绩…" : "正在观战：" + BattleHudText.PlayerName(target);
            bool canSwitch = match.Participants.Count(value => value.Status == BattleParticipantStatus.Alive) > 1;
            previousButton.interactable = nextButton.interactable = canSwitch;
        }
        BattleRoomNavigationState navigation = readNavigation?.Invoke() ?? default;
        spectatorReturnButton.interactable = resultReturnButton.interactable = navigation.CanReturn;
        returnFeedback.text = navigation.Feedback ?? string.Empty;
        if (spectating && navigation.IsLeaving)
            spectatorText.text = returnFeedback.text;
    }

    private void RefreshResult(BattleMatchSnapshot match, BattleParticipant local, int tickRate)
    {
        BattleHudText.FormatResult(match, local, tickRate, out string title, out string summary,
            out string[] rows, out string[] stats);
        resultTitle.text = title;
        resultSummary.text = summary;
        resultHeader.SetActive(rows.Length > 0);
        for (int i = 0; i < resultRows.Length; i++)
        {
            resultRows[i].gameObject.SetActive(i < rows.Length);
            if (i >= rows.Length) continue;
            resultRows[i].text = rows[i];
            resultStats[i].text = stats[i];
        }
    }

    private void RefreshInventory(WorldSnapshot snapshot, long actorId)
    {
        ConfirmedInventory inventory = root.Views.GetConfirmedInventory(snapshot, actorId);
        hasSupply = inventory.Supply.Item != null;
        hasThrowable = inventory.Throwable.Item != null;
        weaponText.text = inventory.Weapon.Item?.DisplayName ?? "空手";
        string supplyCaption = Application.isMobilePlatform ? "补给" : "补给 [Q]";
        string throwCaption = Application.isMobilePlatform ? "按住投掷" : "按住投掷 [F]";
        supplyText.text = supplyCaption + "\n" + (inventory.Supply.Item?.DisplayName ?? "空");
        throwableText.text = throwCaption + "\n" + (inventory.Throwable.Item?.DisplayName ?? "空");
        itemActionText.text = string.Empty;
        supplyIcon.enabled = throwableIcon.enabled = true;
        supplyIcon.sprite = hasSupply
            ? (inventory.Supply.Kind == SupplyKind.Health ? healthSupplySprite : staminaSupplySprite) : emptySupplySprite;
        throwableIcon.sprite = hasThrowable
            ? (inventory.Throwable.Kind == ThrowableKind.Smoke ? smokeSprite : bombSprite) : emptyThrowableSprite;
        var emptyColor = new Color(1f, 1f, 1f, .45f);
        supplyIcon.color = hasSupply ? Color.white : emptyColor;
        throwableIcon.color = hasThrowable ? Color.white : emptyColor;

        ItemUseState use = inventory.Use;
        ItemThrowState throwing = inventory.Throw;
        if (use.ItemId != 0)
            itemActionText.text = $"使用补给中 {Math.Max(0, use.EndFrame - snapshot.Frame) / (double)snapshot.TickRate:0.0} 秒";
        else if (throwing.Phase == ItemThrowPhase.Prepare || throwing.Phase == ItemThrowPhase.Hold)
            itemActionText.text = Application.isMobilePlatform || throwButton.IsHeld
                ? "滑动瞄准 · 松手投出 · 点攻击取消" : "松手投出 · [X / B] 取消";
        else if (throwing.Phase == ItemThrowPhase.Release)
            itemActionText.text = throwing.Released ? "投掷收尾" : "正在投出";
    }

    private void UseSupply() => root?.Input.RequestUseSupply();
    private void Throw() => root?.Input.RequestThrow();
    private void ReleaseThrow() => root?.Input.ReleaseThrow();
    private void DragThrowAim(Vector2 delta) => root?.Input.DragThrowAim(delta);
    private void Previous() => root?.Battle.CycleSpectator(-1);
    private void Next() => root?.Battle.CycleSpectator(1);

    private void ReturnToRoom()
    {
        if (readNavigation?.Invoke().CanReturn == true) requestReturnToRoom?.Invoke();
    }

    private void ApplySafeArea()
    {
        lastSafeArea = Screen.safeArea;
        lastScreenSize = new Vector2Int(Screen.width, Screen.height);
        safeArea.anchorMin = new Vector2(lastSafeArea.xMin / Mathf.Max(1, Screen.width),
            lastSafeArea.yMin / Mathf.Max(1, Screen.height));
        safeArea.anchorMax = new Vector2(lastSafeArea.xMax / Mathf.Max(1, Screen.width),
            lastSafeArea.yMax / Mathf.Max(1, Screen.height));
        safeArea.offsetMin = safeArea.offsetMax = Vector2.zero;
    }

    private void Clear()
    {
        renderedSnapshot = null;
        hasSupply = hasThrowable = false;
        if (supplyIcon != null) supplyIcon.enabled = false;
        if (throwableIcon != null) throwableIcon.enabled = false;
        if (battlePanel != null) battlePanel.SetActive(false);
        if (spectatorPanel != null) spectatorPanel.SetActive(false);
        if (resultPanel != null) resultPanel.SetActive(false);
    }
}
