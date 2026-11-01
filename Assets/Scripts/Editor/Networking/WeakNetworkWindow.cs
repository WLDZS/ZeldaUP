using UnityEditor;
using UnityEngine;

namespace Zelda.Editor.Networking
{
    public sealed class WeakNetworkWindow : EditorWindow
    {
        [MenuItem("Tools/Zelda/弱网模拟")]
        public static void OpenWindow()
        {
            GetWindow<WeakNetworkWindow>("弱网模拟").Show();
        }

        private void OnEnable()
        {
            minSize = new Vector2(360, 200);
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("客户端网络延迟", EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            int rtt = EditorGUILayout.IntSlider(new GUIContent("最低实测 RTT（ms）",
                    "实测 RTT 的下限，只补足网络耗时与目标值的差额；0 关闭模拟。"),
                WeakNetworkKcpClient.MinimumRttMilliseconds, 0, WeakNetworkKcpClient.MaximumRttMilliseconds);
            if (EditorGUI.EndChangeCheck()) WeakNetworkKcpClient.MinimumRttMilliseconds = rtt;

            EditorGUILayout.HelpBox("设置 200ms：自然网络 62ms 时补约 138ms，分到上行与下行；自然网络超过 200ms 时不再增加延迟。游戏数据、KCP 握手与确认都经过真实等待。", MessageType.Info);
            EditorGUILayout.HelpBox("进入 Play 后生效，运行中可调整。自然网络耗时约每秒更新，初次测量或调整后的过渡期间可能暂时高于目标。设置保存在本机当前工程，设为 0 关闭并释放待收、待发数据。", MessageType.None);
            using (new EditorGUI.DisabledScope(rtt == 0))
                if (GUILayout.Button("关闭模拟")) WeakNetworkKcpClient.MinimumRttMilliseconds = 0;
        }
    }
}
