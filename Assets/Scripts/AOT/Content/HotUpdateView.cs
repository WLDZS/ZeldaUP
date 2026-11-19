using System;
using System.Globalization;
using TMPro;
using UnityEngine;

namespace Zelda.Client
{
    /// <summary>显示启动资源的检查、下载与校验状态。下载任务提供字节数和操作回调。</summary>
    [DisallowMultipleComponent]
    public sealed class HotUpdateView : MonoBehaviour
    {
        [SerializeField] private GameObject checking;
        [SerializeField] private GameObject available;
        [SerializeField] private GameObject downloading;
        [SerializeField] private GameObject verifying;
        [SerializeField] private GameObject failed;
        [SerializeField] private GameObject ready;
        [SerializeField] private TMP_Text downloadSize;
        [SerializeField] private TMP_Text transferSize;
        [SerializeField] private TMP_Text percent;
        [SerializeField] private TMP_Text speed;
        [SerializeField] private TMP_Text failureMessage;
        [SerializeField] private UnityEngine.UI.Slider progress;
        [SerializeField] private UnityEngine.UI.Button downloadButton;
        [SerializeField] private UnityEngine.UI.Button retryButton;

        private GameObject visiblePanel;
        private Action pendingAction;

        private void OnEnable()
        {
            downloadButton.onClick.AddListener(SubmitAction);
            retryButton.onClick.AddListener(SubmitAction);
        }

        private void OnDisable()
        {
            downloadButton.onClick.RemoveListener(SubmitAction);
            retryButton.onClick.RemoveListener(SubmitAction);
            pendingAction = null;
        }

        public void ShowChecking() => Show(checking);

        public void ShowAvailable(long totalBytes, Action startDownload)
        {
            downloadSize.text = totalBytes > 0 ? FormatBytes(totalBytes) : "大小待确认";
            Show(available, startDownload);
        }

        public void ShowDownloading(long downloadedBytes, long totalBytes, double bytesPerSecond = 0)
        {
            Show(downloading);
            bool knownTotal = totalBytes > 0;
            long received = Math.Max(0, downloadedBytes);
            if (knownTotal) received = Math.Min(received, totalBytes);
            progress.gameObject.SetActive(knownTotal);
            percent.gameObject.SetActive(knownTotal);
            if (knownTotal)
            {
                decimal fraction = (decimal)received / totalBytes;
                progress.SetValueWithoutNotify((float)fraction);
                int value = (int)(fraction * 100);
                percent.text = value.ToString(CultureInfo.InvariantCulture) + "%";
                transferSize.text = $"已下载 {FormatBytes(received)} / {FormatBytes(totalBytes)}";
            }
            else
            {
                transferSize.text = "已下载 " + FormatBytes(received);
            }
            speed.text = bytesPerSecond > 0 && !double.IsInfinity(bytesPerSecond)
                ? FormatBytes(bytesPerSecond) + "/s" : string.Empty;
        }

        public void ShowVerifying() => Show(verifying);

        public void ShowFailure(string reason, Action retry)
        {
            failureMessage.text = string.IsNullOrWhiteSpace(reason) ? "暂时无法完成资源更新。" : reason;
            Show(failed, retry);
        }

        public void ShowReady() => Show(ready);

        private void Show(GameObject panel, Action action = null)
        {
            pendingAction = action;
            if (visiblePanel != panel)
            {
                checking.SetActive(panel == checking);
                available.SetActive(panel == available);
                downloading.SetActive(panel == downloading);
                verifying.SetActive(panel == verifying);
                failed.SetActive(panel == failed);
                ready.SetActive(panel == ready);
                visiblePanel = panel;
            }
            downloadButton.interactable = panel == available && action != null;
            retryButton.interactable = panel == failed && action != null;
        }

        private void SubmitAction()
        {
            Action action = pendingAction;
            pendingAction = null;
            downloadButton.interactable = retryButton.interactable = false;
            action?.Invoke();
        }

        private static string FormatBytes(double bytes)
        {
            const string prefixes = " KMGTPE";
            int unit = 0;
            while (bytes >= 1000 && unit < prefixes.Length - 1)
            {
                bytes /= 1000;
                unit++;
            }
            string value = bytes.ToString(unit == 0 ? "0" : "0.#", CultureInfo.InvariantCulture);
            return unit == 0 ? value + " B" : $"{value} {prefixes[unit]}B";
        }
    }
}
