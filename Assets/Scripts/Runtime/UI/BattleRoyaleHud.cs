using System;
using System.IO;
using System.Linq;
using System.Globalization;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using Zelda.Client;
using Zelda.Simulation.Battle;
using Zelda.Simulation.Components;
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
    [SerializeField] private TMP_Text[] resultRows;
    [SerializeField] private UnityEngine.UI.Button resultReturnButton;
    [SerializeField] private TMP_Text returnFeedback;

    private ClientRoot root;
    private Rect lastSafeArea;
    private Vector2Int lastScreenSize;
    private WorldSnapshot renderedSnapshot;
    private bool hasSupply;
    private bool hasThrowable;

    private void Awake()
    {
        if (safeArea == null || battlePanel == null || aliveText == null || timeText == null
            || circleText == null || phaseText == null || weaponText == null || supplyText == null
            || throwableText == null || itemActionText == null || inventoryPanel == null || supplyButton == null || throwButton == null
            || supplyIcon == null || throwableIcon == null || healthSupplySprite == null || staminaSupplySprite == null
            || smokeSprite == null || bombSprite == null
            || spectatorPanel == null || spectatorText == null || placementText == null
            || previousButton == null || nextButton == null || spectatorReturnButton == null
            || resultPanel == null || resultTitle == null || resultSummary == null
            || resultRows == null || resultRows.Length != 10 || resultReturnButton == null || returnFeedback == null)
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

    private void OnEnable()
    {
        supplyButton.onClick.AddListener(UseSupply);
        throwButton.onClick.AddListener(Throw);
        throwButton.Released += ReleaseThrow;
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
            timeText.text = "比赛时间 " + FormatTime(elapsed, snapshot.TickRate);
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
        if (spectating)
        {
            placementText.text = local == null ? "本局观战" : local.Status == BattleParticipantStatus.Forfeited
                ? $"已弃权 · 第 {local.Rank} 名" : $"本局第 {local.Rank} 名";
            BattleParticipant target = Array.Find(match.Participants, value => value.PlayerId == root.Battle.ObservedPlayerId);
            spectatorText.text = target == null ? "等待最终成绩…" : "正在观战：" + PlayerName(target);
            bool canSwitch = match.Participants.Count(value => value.Status == BattleParticipantStatus.Alive) > 1;
            previousButton.interactable = nextButton.interactable = canSwitch;
        }
        ClientBootstrap bootstrap = ClientBootstrap.Instance;
        bool canReturn = bootstrap != null && bootstrap.CanReturnToRoom;
        spectatorReturnButton.interactable = resultReturnButton.interactable = canReturn;
        returnFeedback.text = bootstrap != null ? bootstrap.BattleFeedback : string.Empty;
    }

    private void RefreshResult(BattleMatchSnapshot match, BattleParticipant local, int tickRate)
    {
        resultTitle.text = match.Phase == BattleMatchPhase.Cancelled ? "本场取消" : local?.IsChampion == true ? "胜利" : "比赛结束";
        resultSummary.text = match.Phase == BattleMatchPhase.Cancelled ? "本场未产生正式成绩。"
            : local == null ? "本场已结束" : $"第 {local.Rank} 名 · 击杀 {local.Kills} · 有效伤害 {Fix64.FromRaw(local.DamageRaw).ToFloat():0.#}";
        BattleParticipant[] ranking = match.Phase == BattleMatchPhase.Cancelled ? Array.Empty<BattleParticipant>()
            : match.Participants.OrderBy(value => value.Rank).ThenBy(value => value.PlayerId).ToArray();
        for (int i = 0; i < resultRows.Length; i++)
        {
            if (i >= ranking.Length)
            {
                resultRows[i].text = string.Empty;
                continue;
            }
            BattleParticipant participant = ranking[i];
            long lastFrame = participant.EliminationFrame != 0 ? participant.EliminationFrame : match.EndFrame;
            string status = participant.IsChampion ? " 获胜" : participant.Status == BattleParticipantStatus.Forfeited ? " 弃权" : string.Empty;
            var name = new StringInfo(PlayerName(participant));
            string shortName = name.LengthInTextElements > 12 ? name.SubstringByTextElements(0, 12) + "…" : name.String;
            resultRows[i].text = $"{participant.Rank}. {shortName}{status}  /  {participant.Kills}  /  {Fix64.FromRaw(participant.DamageRaw).ToFloat():0.#}  /  {FormatTime(lastFrame - match.StartFrame, tickRate)}";
        }
    }

    private static string PlayerName(BattleParticipant participant)
        => string.IsNullOrWhiteSpace(participant.Name) ? $"玩家 {participant.PlayerId}" : participant.Name;

    private void RefreshInventory(WorldSnapshot snapshot, long actorId)
    {
        weaponText.text = "武器\n空手";
        supplyText.text = "补给 [Q]\n空";
        throwableText.text = "按住投掷 [F]\n空";
        itemActionText.text = string.Empty;
        supplyIcon.enabled = throwableIcon.enabled = false;
        supplyIcon.sprite = throwableIcon.sprite = null;
        hasSupply = hasThrowable = false;
        ActorSnapshot actor = Array.Find(snapshot.Actors, value => value.ActorId == actorId);
        if (actor == null) return;
        foreach (CompSnapshot component in actor.Components)
        {
            if (component.Type != nameof(InventoryComp)) continue;
            using (var stream = new MemoryStream(component.Data, false))
            using (var reader = new BinaryReader(stream))
            {
                var items = InventoryComp.ReadItems(reader, root.World.Items, out _, out _, out _, out ItemUseState use, out ItemThrowState throwing);
                try
                {
                    foreach (IItem item in items.Values)
                    {
                        switch (InventoryComp.GetSlot(item))
                        {
                            case ItemSlot.Weapon: weaponText.text = "武器\n" + item.Config.DisplayName; break;
                            case ItemSlot.Supply:
                                supplyText.text = "补给 [Q]\n" + item.Config.DisplayName;
                                supplyIcon.sprite = item.GetModule<SupplyItemModule>().Config.Kind == SupplyKind.Health
                                    ? healthSupplySprite : staminaSupplySprite;
                                supplyIcon.enabled = true;
                                hasSupply = true;
                                break;
                            case ItemSlot.Throwable:
                                throwableText.text = "按住投掷 [F]\n" + item.Config.DisplayName;
                                throwableIcon.sprite = item.GetModule<ThrowableItemModule>().Config.Kind == ThrowableKind.Smoke
                                    ? smokeSprite : bombSprite;
                                throwableIcon.enabled = true;
                                hasThrowable = true;
                                break;
                        }
                    }
                    if (use.ItemId != 0)
                        itemActionText.text = $"使用补给中 {Math.Max(0, use.EndFrame - snapshot.Frame) / (double)snapshot.TickRate:0.0} 秒";
                    else if (throwing.Phase == ItemThrowPhase.Prepare || throwing.Phase == ItemThrowPhase.Hold)
                        itemActionText.text = "松手投掷 · [X / B] 取消";
                    else if (throwing.Phase == ItemThrowPhase.Release)
                        itemActionText.text = throwing.Released ? "投掷收尾" : "正在投出";
                }
                finally { foreach (IItem item in items.Values) item.Dispose(); }
            }
            break;
        }
    }

    private void UseSupply() => root?.Input.RequestUseSupply();
    private void Throw() => root?.Input.RequestThrow();
    private void ReleaseThrow() => root?.Input.ReleaseThrow();
    private void Previous() => root?.Battle.CycleSpectator(-1);
    private void Next() => root?.Battle.CycleSpectator(1);

    private static string FormatTime(long frames, int tickRate)
    {
        long seconds = Math.Max(0, frames) / tickRate;
        return $"{seconds / 60:00}:{seconds % 60:00}";
    }

    private void ReturnToRoom()
    {
        ClientBootstrap bootstrap = ClientBootstrap.Instance;
        if (bootstrap != null && bootstrap.CanReturnToRoom)
            bootstrap.ReturnToRoomAsync().Forget();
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
