using System;
using TMPro;
using UnityEngine;

namespace Zelda.Client
{
    public readonly struct BattleRoomNavigationState
    {
        public readonly bool CanReturn;
        public readonly bool IsLeaving;
        public readonly bool IsLoading;
        public readonly bool IsPlaying;
        public readonly string Feedback;

        public BattleRoomNavigationState(bool canReturn, bool isLeaving, bool isLoading, bool isPlaying, string feedback)
        {
            CanReturn = canReturn;
            IsLeaving = isLeaving;
            IsLoading = isLoading;
            IsPlaying = isPlaying;
            Feedback = feedback;
        }
    }

    /// <summary>联机战斗中的返回入口；离场与房间导航由常驻客户端入口负责。</summary>
    [DisallowMultipleComponent]
    public sealed class BattleNavigationView : MonoBehaviour
    {
        [SerializeField] private GameObject panel;
        [SerializeField] private UnityEngine.UI.Button returnButton;
        [SerializeField] private TMP_Text statusText;
        [SerializeField] private BattleRoyaleHud matchHud;

        private TMP_Text returnLabel;
        private Func<BattleRoomNavigationState> readNavigation;
        private Action requestReturnToRoom;

        private void Awake()
        {
            if (panel == null || returnButton == null || statusText == null || panel == gameObject)
                throw new InvalidOperationException("对战导航必须绑定独立子面板、返回按钮与状态文字。");
            returnLabel = returnButton.GetComponentInChildren<TMP_Text>();
            if (returnLabel == null) throw new InvalidOperationException("返回按钮缺少文字。");
            returnButton.onClick.AddListener(ReturnToRoom);
            Refresh();
        }

        private void Update() => Refresh();

        public void BindRoomNavigation(Func<BattleRoomNavigationState> readState, Action returnToRoom)
        {
            readNavigation = readState;
            requestReturnToRoom = returnToRoom;
        }

        private void Refresh()
        {
            BattleRoomNavigationState navigation = readNavigation?.Invoke() ?? default;
            bool available = (navigation.CanReturn || navigation.IsLeaving)
                && (matchHud == null || !matchHud.ShowsReturnButton);
            if (panel.activeSelf != available) panel.SetActive(available);
            if (returnButton.interactable != navigation.CanReturn) returnButton.interactable = navigation.CanReturn;
            returnLabel.text = navigation.IsLoading ? "取消加载" : "返回房间";
            statusText.text = available && (!navigation.IsPlaying || navigation.IsLeaving)
                ? navigation.Feedback : string.Empty;
        }

        private void ReturnToRoom()
        {
            if (readNavigation?.Invoke().CanReturn == true) requestReturnToRoom?.Invoke();
        }

        private void OnDestroy()
        {
            if (returnButton != null) returnButton.onClick.RemoveListener(ReturnToRoom);
        }
    }
}
