using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Zelda.Simulation.Configs;
using Zelda.Simulation.Skills;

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
            var skillConfigs = new List<SkillConfig>();
            var skillGraphs = new List<SkillGraphConfig>();
            var hitDetectors = new List<HitDetectorConfig>();
            var hitTracks = new List<HitTrackSetData>();
            var layers = Resources.Load<TextAsset>("Configs/" + Path.GetFileNameWithoutExtension(PhysicsLayerConfig.FileName));
            if (layers == null) throw new InvalidDataException("缺少交互层配置：" + PhysicsLayerConfig.FileName);
            JsonUtility.FromJson<PhysicsLayerConfig>(layers.text).Validate();
            configs.Add(PhysicsLayerConfig.FileName, layers.text);
            foreach (string group in new[] { "Actors", "Worlds", "Skills", "SkillGraphs", "HitDetectors", "HitTracks" })
            {
                foreach (TextAsset asset in Resources.LoadAll<TextAsset>("Configs/" + group))
                {
                    string key = group + "/" + asset.name + ".json";
                    configs.Add(key, asset.text);
                    if (group == "Actors") actorConfigs.Add(key, JsonUtility.FromJson<ActorConfig>(asset.text));
                    else if (group == "Skills")
                        skillConfigs.Add(JsonUtility.FromJson<SkillConfigData>(asset.text).ToConfig(asset.name));
                    else if (group == "SkillGraphs")
                        skillGraphs.Add(JsonUtility.FromJson<SkillGraphConfigData>(asset.text).ToConfig(asset.name));
                    else if (group == "HitDetectors")
                        hitDetectors.Add(JsonUtility.FromJson<HitDetectorData>(asset.text).ToConfig(asset.name));
                    else if (group == "HitTracks")
                        hitTracks.Add(JsonUtility.FromJson<HitTrackSetData>(asset.text));
                }
            }
            var skills = new SkillLibrary(skillConfigs, skillGraphs, hitDetectors, hitTracks);
            string configHash = ConfigFingerprint.Compute(configs);
            if (!Proc.Connect(serverAddress, serverPort, actorConfigs, skills, configHash, this)) enabled = false;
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
