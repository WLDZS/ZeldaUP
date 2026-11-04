using System;
using System.Collections.Generic;
using UnityEngine;
using Zelda.Protocol;
using Zelda.Simulation.Configs;

/// <summary>场景中的连接入口：加载配置并连接所属客户端根的常驻网络系统。</summary>
[DisallowMultipleComponent]
public sealed class GameClient : MonoBehaviour
{
    // 场景绑定与连接配置
    [SerializeField] private RootProcMono rootProc;

    [Header("服务器连接")]
    [SerializeField] private string serverAddress = "47.122.106.128";
    [SerializeField] private int serverPort = 7777;

    public ClientRoot Root => rootProc.Root;
    public ClientProc Proc => Root.Client;

    private void OnEnable()
    {
        try
        {
            var configs = new Dictionary<string, string>(StringComparer.Ordinal);
            var actorConfigs = new Dictionary<string, ActorConfig>(StringComparer.Ordinal);
            foreach (string group in new[] { "Actors", "Worlds" })
            {
                foreach (TextAsset asset in Resources.LoadAll<TextAsset>("Configs/" + group))
                {
                    string key = group + "/" + asset.name + ".json";
                    configs.Add(key, asset.text);
                    if (group == "Actors") actorConfigs.Add(key, JsonUtility.FromJson<ActorConfig>(asset.text));
                }
            }
            string configHash = ConfigFingerprint.Compute(configs);
            if (!Proc.Connect(serverAddress, serverPort, actorConfigs, configHash, this)) enabled = false;
        }
        catch (System.Exception error)
        {
            if (rootProc != null) Proc.ReportInitializationFailure(serverAddress, serverPort, error, this);
            else Debug.LogException(error, this);
            enabled = false;
        }
    }

    private void OnDisable()
    {
        if (rootProc != null) Proc.Disconnect();
    }
}
