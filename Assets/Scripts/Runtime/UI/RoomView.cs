using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Zelda.Client
{
    /// <summary>已确认房间、成员与操作可用性的显示，不发请求或推进业务阶段。</summary>
    [DisallowMultipleComponent]
    public sealed class RoomView : MonoBehaviour
    {
        [SerializeField] private GameObject panel;
        [SerializeField] private TMP_Text roomName;
        [SerializeField] private TMP_Text memberCount;
        [SerializeField] private TMP_Text roomState;
        [SerializeField] private TMP_Text feedback;
        [SerializeField] private RectTransform content;
        [SerializeField] private RectTransform memberTemplate;
        [SerializeField] private UnityEngine.UI.Button readyButton;
        [SerializeField] private UnityEngine.UI.Button startButton;
        [SerializeField] private UnityEngine.UI.Button stopButton;
        [SerializeField] private UnityEngine.UI.Button leaveButton;
        [SerializeField] private TMP_Text readyLabel;
        [SerializeField] private TMP_Text stopLabel;

        public event Action ReadyRequested;
        public event Action StartRequested;
        public event Action StopRequested;
        public event Action LeaveRequested;

        private readonly List<MemberRow> rows = new List<MemberRow>();

        private void Awake()
        {
            if (panel == null || roomName == null || memberCount == null || roomState == null || feedback == null
                || content == null || memberTemplate == null || readyButton == null || startButton == null
                || stopButton == null || leaveButton == null || readyLabel == null || stopLabel == null)
                throw new InvalidOperationException("房内界面必须绑定完整控件。");
            readyButton.onClick.AddListener(() => ReadyRequested?.Invoke());
            startButton.onClick.AddListener(() => StartRequested?.Invoke());
            stopButton.onClick.AddListener(() => StopRequested?.Invoke());
            leaveButton.onClick.AddListener(() => LeaveRequested?.Invoke());
        }

        /// <param name="room">null 隐藏房内面板。</param>
        /// <param name="canStop">由调用方单独控制；启动请求尚未结束时也可允许房主取消启动。</param>
        public void Render(LobbyRoom room, long localAccountId, bool busy, bool canStop, string message,
            bool allowLeaveWhileLocked = false)
        {
            panel.SetActive(room != null);
            if (room == null) return;
            roomName.text = room.name;
            memberCount.text = room.members.Length + " / " + room.maxPlayers;
            roomState.text = LobbyRoomListView.StateLabel(room.state);
            feedback.text = string.IsNullOrEmpty(message) && room.state == "waiting"
                && room.members.Length < LobbyClient.BattleRoyaleMinPlayers ? "至少2人才能开始正式比赛。" : message ?? string.Empty;
            bool waiting = room.state == "waiting";
            bool host = localAccountId == room.hostAccountId;
            LobbyRoomMember localMember = null;
            bool allReady = room.members.Length > 0;
            for (int i = 0; i < room.members.Length; i++)
            {
                if (i == rows.Count) rows.Add(new MemberRow(Instantiate(memberTemplate, content, false)));
                MemberRow row = rows[i]; var member = room.members[i];
                bool isHost = member.accountId == room.hostAccountId;
                bool ready = member.isReady || (isHost && waiting);
                row.Root.gameObject.SetActive(true);
                row.Name.text = member.username;
                row.Role.text = isHost ? "房主" : "成员";
                row.Ready.text = ready ? "已准备" : "未准备";
                row.Ready.color = ready ? new Color(.8f, .91f, .86f, 1) : new Color(.95f, .97f, .95f, .4f);
                allReady &= ready;
                if (member.accountId == localAccountId) localMember = member;
            }
            for (int i = room.members.Length; i < rows.Count; i++) rows[i].Root.gameObject.SetActive(false);
            readyButton.gameObject.SetActive(!host);
            readyLabel.text = localMember != null && localMember.isReady ? "取消准备" : "准备";
            readyButton.interactable = waiting && !busy && localMember != null;
            startButton.gameObject.SetActive(host && waiting);
            startButton.interactable = !busy && allReady && localMember != null
                && room.members.Length >= LobbyClient.BattleRoyaleMinPlayers;
            bool locked = room.state == "starting" || room.state == "inBattle";
            stopButton.gameObject.SetActive(host && locked);
            stopLabel.text = room.state == "starting" ? "取消启动" : "终止对战";
            stopButton.interactable = locked && canStop && localMember != null;
            leaveButton.interactable = localMember != null && (waiting && !busy || allowLeaveWhileLocked);
        }

        private sealed class MemberRow
        {
            public readonly RectTransform Root;
            public readonly TMP_Text Name;
            public readonly TMP_Text Role;
            public readonly TMP_Text Ready;
            public MemberRow(RectTransform root)
            {
                Root = root; root.name = "MemberRow";
                Name = root.Find("MemberName").GetComponent<TMP_Text>();
                Role = root.Find("Role").GetComponent<TMP_Text>();
                Ready = root.Find("ReadyState").GetComponent<TMP_Text>();
            }
        }
    }
}
