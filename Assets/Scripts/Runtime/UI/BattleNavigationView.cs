using System;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;

namespace Zelda.Client
{
    /// <summary>联机战斗中的返回入口；离场与房间导航由常驻客户端入口负责。</summary>
    [DisallowMultipleComponent]
    public sealed class BattleNavigationView : MonoBehaviour
    {
        [SerializeField] private GameObject panel;
        [SerializeField] private UnityEngine.UI.Button returnButton;
        [SerializeField] private TMP_Text statusText;

        private TMP_Text returnLabel;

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

        private void Refresh()
        {
            ClientBootstrap bootstrap = ClientBootstrap.Instance;
            ClientStage stage = bootstrap != null ? bootstrap.Flow.Stage : ClientStage.Boot;
            bool available = bootstrap != null && (stage == ClientStage.BattleLoading
                || stage == ClientStage.Battle || stage == ClientStage.Returning);
            if (panel.activeSelf != available) panel.SetActive(available);
            bool canLeave = available && stage != ClientStage.Returning && !bootstrap.IsLeavingBattle;
            if (returnButton.interactable != canLeave) returnButton.interactable = canLeave;
            returnLabel.text = stage == ClientStage.BattleLoading ? "取消加载" : "退出房间";
            statusText.text = available ? bootstrap.BattleFeedback : string.Empty;
        }

        private void ReturnToRoom()
        {
            ClientBootstrap bootstrap = ClientBootstrap.Instance;
            if (bootstrap != null && (bootstrap.Flow.Stage == ClientStage.BattleLoading
                || bootstrap.Flow.Stage == ClientStage.Battle))
                bootstrap.ReturnToRoomAsync().Forget();
        }

        private void OnDestroy()
        {
            if (returnButton != null) returnButton.onClick.RemoveListener(ReturnToRoom);
        }
    }
}
