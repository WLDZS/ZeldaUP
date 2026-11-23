using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;

namespace Zelda.Client
{
    /// <summary>房间列表与创建表单的显示和本地输入校验，只发布操作意图。</summary>
    [DisallowMultipleComponent]
    public sealed class LobbyRoomListView : MonoBehaviour
    {
        [SerializeField] private GameObject panel;
        [SerializeField] private RectTransform content;
        [SerializeField] private UnityEngine.UI.Toggle rowTemplate;
        [SerializeField] private TMP_Text emptyState;
        [SerializeField] private TMP_Text feedback;
        [SerializeField] private UnityEngine.UI.Button createRoomButton;
        [SerializeField] private UnityEngine.UI.Button joinRoomButton;
        [SerializeField] private UnityEngine.UI.Button refreshButton;
        [SerializeField] private GameObject createPanel;
        [SerializeField] private TMP_InputField roomNameInput;
        [SerializeField] private TMP_InputField maxPlayersInput;
        [SerializeField] private TMP_Text createFeedback;
        [SerializeField] private UnityEngine.UI.Button confirmCreateButton;
        [SerializeField] private UnityEngine.UI.Button cancelCreateButton;

        public event Action<string, int> CreateRequested;
        public event Action<string> JoinRequested;
        public event Action RefreshRequested;

        private readonly List<Row> rows = new List<Row>();
        private string selectedRoomId;
        private bool busy;
        private bool rendering;

        private void Awake()
        {
            if (panel == null || content == null || rowTemplate == null || emptyState == null || feedback == null
                || createRoomButton == null || joinRoomButton == null || refreshButton == null || createPanel == null
                || roomNameInput == null || maxPlayersInput == null || createFeedback == null
                || confirmCreateButton == null || cancelCreateButton == null)
                throw new InvalidOperationException("大厅房间列表必须绑定完整控件。");
            createRoomButton.onClick.AddListener(OpenCreate);
            joinRoomButton.onClick.AddListener(Join);
            refreshButton.onClick.AddListener(Refresh);
            confirmCreateButton.onClick.AddListener(Create);
            cancelCreateButton.onClick.AddListener(CancelCreate);
        }

        /// <param name="rooms">null 隐藏大厅内容；空数组显示空列表。传入的是已确认的服务端数据。</param>
        public void Render(LobbyRoomSummary[] rooms, bool busy, string message)
        {
            this.busy = busy;
            if (rooms == null)
            {
                foreach (var row in rows) row.Toggle.SetIsOnWithoutNotify(false);
                panel.SetActive(false);
                createPanel.SetActive(false);
                selectedRoomId = null;
                return;
            }

            rendering = true;
            Row selected = null;
            int joinableCount = 0;
            try
            {
                panel.SetActive(true);
                for (int i = 0; i < rooms.Length; i++)
                {
                    if (i == rows.Count) rows.Add(CreateRow());
                    Row row = rows[i];
                    row.Room = rooms[i];
                    row.Name.text = row.Room.name;
                    row.Count.text = row.Room.playerCount + " / " + row.Room.maxPlayers;
                    bool joinable = row.Room.state == "waiting" && row.Room.playerCount < row.Room.maxPlayers;
                    row.State.text = row.Room.state == "waiting"
                        ? (joinable ? "可加入" : "已满员") : StateLabel(row.Room.state);
                    row.State.color = joinable ? new Color32(47, 87, 66, 255) : new Color32(102, 92, 76, 255);
                    if (joinable) joinableCount++;
                    if (joinable && row.Room.roomId == selectedRoomId) selected = row;
                    else row.Toggle.SetIsOnWithoutNotify(false);
                    row.Toggle.gameObject.SetActive(true);
                    row.Toggle.interactable = !busy && joinable;
                }
                for (int i = rooms.Length; i < rows.Count; i++) rows[i].Toggle.gameObject.SetActive(false);
                // 房间重排后才恢复选择，同一间房轮询刷新时保留高亮。
                if (selected != null) selected.Toggle.SetIsOnWithoutNotify(true);
                else selectedRoomId = null;
            }
            finally { rendering = false; }
            emptyState.gameObject.SetActive(rooms.Length == 0);
            emptyState.text = busy ? "正在加载房间…" : "暂无房间";
            bool showAvailability = rooms.Length > 0 && string.IsNullOrEmpty(message);
            feedback.text = showAvailability ? $"共 {rooms.Length} 个房间　·　{joinableCount} 个可加入" : message ?? string.Empty;
            createRoomButton.interactable = refreshButton.interactable = !busy;
            joinRoomButton.interactable = !busy && selectedRoomId != null;
            roomNameInput.interactable = maxPlayersInput.interactable = !busy;
            confirmCreateButton.interactable = cancelCreateButton.interactable = !busy;
            if (createPanel.activeSelf && !string.IsNullOrEmpty(message)) createFeedback.text = message;
        }

        private Row CreateRow()
        {
            var toggle = Instantiate(rowTemplate, content, false);
            toggle.name = "RoomRow";
            var row = new Row(toggle);
            toggle.onValueChanged.AddListener(value =>
            {
                if (rendering) return;
                if (value) selectedRoomId = row.Room.roomId;
                else if (selectedRoomId == row.Room.roomId) selectedRoomId = null;
                joinRoomButton.interactable = !busy && selectedRoomId != null;
            });
            return row;
        }

        private void OpenCreate()
        {
            roomNameInput.text = string.Empty;
            maxPlayersInput.text = LobbyClient.BattleRoyaleMaxPlayers.ToString(CultureInfo.InvariantCulture);
            createFeedback.text = string.Empty;
            createPanel.SetActive(true);
            roomNameInput.ActivateInputField();
        }

        internal void CancelCreate() => createPanel.SetActive(false);
        private void Refresh() => RefreshRequested?.Invoke();
        private void Join() { if (selectedRoomId != null) JoinRequested?.Invoke(selectedRoomId); }

        private void Create()
        {
            string name = roomNameInput.text.Trim();
            if (name.Length < 1 || name.Length > 32 || Array.Exists(name.ToCharArray(), char.IsControl))
            {
                createFeedback.text = "房间名为1-32个字符。";
                roomNameInput.ActivateInputField();
                return;
            }
            if (!int.TryParse(maxPlayersInput.text, NumberStyles.None, CultureInfo.InvariantCulture, out int maxPlayers)
                || maxPlayers < LobbyClient.BattleRoyaleMinPlayers || maxPlayers > LobbyClient.BattleRoyaleMaxPlayers)
            {
                createFeedback.text = "人数为2-10，默认10。";
                maxPlayersInput.ActivateInputField();
                return;
            }
            CreateRequested?.Invoke(name, maxPlayers);
        }

        internal static string StateLabel(string state)
        {
            switch (state)
            {
                case "waiting": return "等待中";
                case "starting": return "正在启动";
                case "inBattle": return "对战中";
                default: return "房间信息暂不可用。";
            }
        }

        private sealed class Row
        {
            public readonly UnityEngine.UI.Toggle Toggle;
            public readonly TMP_Text Name;
            public readonly TMP_Text Count;
            public readonly TMP_Text State;
            public LobbyRoomSummary Room;
            public Row(UnityEngine.UI.Toggle toggle)
            {
                Toggle = toggle;
                Name = toggle.transform.Find("RoomName").GetComponent<TMP_Text>();
                Count = toggle.transform.Find("MemberCount").GetComponent<TMP_Text>();
                State = toggle.transform.Find("RoomState").GetComponent<TMP_Text>();
            }
        }
    }
}
