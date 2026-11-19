using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Zelda.Protocol;
using Zelda.Simulation.Configs;
using Zelda.Simulation.Skills;
using Zelda.Simulation.Physics;
using Zelda.Simulation.Items;

/// <summary>场景中的连接入口：加载配置并连接所属客户端根的常驻网络系统。</summary>
[DisallowMultipleComponent]
public sealed class GameClient : MonoBehaviour
{
    // 场景绑定与连接配置
    [SerializeField] private RootProcMono rootProc;

    [Header("服务器连接")]
    [SerializeField] private string serverAddress = "47.122.106.128";
    [SerializeField] private int serverPort = 7777;

    private bool roomScene;

    /// <summary>房间场景加载期间由外层设置，场景启用后等待显式连接。</summary>
    public static bool RoomSceneLoading { get; set; }
    public ClientRoot Root => rootProc.Root;
    public ClientProc Proc => Root.Client;

    private void OnEnable()
    {
        roomScene |= RoomSceneLoading;
        if (!roomScene) Connect(serverAddress, serverPort, null, null, null);
    }

    public bool ConnectFromRoom(string host, int port, JoinRequest joinRequest,
        IReadOnlyDictionary<string, string> configs, PrefabCatalog prefabs)
    {
        roomScene = true;
        return Connect(host, port, joinRequest, configs, prefabs);
    }

    private bool Connect(string address, int port, JoinRequest? joinRequest,
        IReadOnlyDictionary<string, string> configs, PrefabCatalog prefabs)
    {
        try
        {
            if (joinRequest.HasValue)
            {
                if (configs == null || prefabs == null)
                    throw new InvalidDataException("本场战斗尚未准备好配置和预制体目录。");
                Root.Prefabs = prefabs;
            }

            Root.Game.BeginLoading();
            configs ??= LoadBuiltinConfigs();
            var actorConfigs = new Dictionary<string, ActorConfig>(StringComparer.Ordinal);
            var skillConfigs = new List<SkillConfig>();
            var skillGraphs = new List<SkillGraphConfig>();
            var hitDetectors = new List<HitDetectorConfig>();
            var hitTracks = new List<HitTrackSetData>();
            var shapes = new Dictionary<string, PhysicsShapeData>(StringComparer.Ordinal);
            var anchors = new List<AnchorTrackSetData>();
            var itemConfigs = new List<ItemConfig>();
            JsonUtility.FromJson<PhysicsLayerConfig>(configs[PhysicsLayerConfig.FileName]).Validate();
            foreach (var (key, json) in configs)
            {
                string name = Path.GetFileNameWithoutExtension(key);
                switch (Path.GetDirectoryName(key))
                {
                    case "Actors": actorConfigs.Add(key, JsonUtility.FromJson<ActorConfig>(json)); break;
                    case "Skills": skillConfigs.Add(JsonUtility.FromJson<SkillConfigData>(json).ToConfig(name)); break;
                    case "SkillGraphs": skillGraphs.Add(JsonUtility.FromJson<SkillGraphConfigData>(json).ToConfig(name)); break;
                    case "HitDetectors": hitDetectors.Add(JsonUtility.FromJson<HitDetectorData>(json).ToConfig(name)); break;
                    case "HitTracks": hitTracks.Add(JsonUtility.FromJson<HitTrackSetData>(json)); break;
                    case "PhysicsShapes": shapes.Add(name, JsonUtility.FromJson<PhysicsShapeData>(json)); break;
                    case "AnchorTracks": anchors.Add(JsonUtility.FromJson<AnchorTrackSetData>(json)); break;
                    case "Items": itemConfigs.Add(JsonUtility.FromJson<ItemConfigData>(json).ToConfig(name)); break;
                }
            }
            var skills = new SkillLibrary(skillConfigs, skillGraphs, hitDetectors, hitTracks);
            var physics = new PhysicsConfigLibrary(shapes, anchors);
            var items = new ItemLibrary(itemConfigs, skills);
            string configHash = joinRequest?.ConfigHash ?? ConfigFingerprint.Compute(configs);
            if (Proc.Connect(address, port, actorConfigs, skills, configHash, this, physics, items, joinRequest))
                return true;
        }
        catch (Exception error)
        {
            if (rootProc != null) Proc.ReportInitializationFailure(address, port, error, this);
            else Debug.LogException(error, this);
        }
        enabled = false;
        return false;
    }

    private static Dictionary<string, string> LoadBuiltinConfigs()
    {
        var configs = new Dictionary<string, string>(StringComparer.Ordinal);
        var layers = Resources.Load<TextAsset>("Configs/" + Path.GetFileNameWithoutExtension(PhysicsLayerConfig.FileName));
        if (layers == null) throw new InvalidDataException("缺少交互层配置：" + PhysicsLayerConfig.FileName);
        configs.Add(PhysicsLayerConfig.FileName, layers.text);
        foreach (string group in new[] { "Actors", "Worlds", "Skills", "SkillGraphs", "HitDetectors", "HitTracks", "PhysicsShapes", "AnchorTracks", "Items" })
            foreach (TextAsset asset in Resources.LoadAll<TextAsset>("Configs/" + group))
                configs.Add(group + "/" + asset.name + ".json", asset.text);
        return configs;
    }

    private void OnDisable()
    {
        if (rootProc != null) Proc.Disconnect();
    }
}
