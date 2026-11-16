using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Zelda.Client;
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

    public ClientRoot Root => rootProc.Root;
    public ClientProc Proc => Root.Client;

    private void OnEnable()
    {
        string address = serverAddress;
        int port = serverPort;
        try
        {
            // 从房间流程进入时只能使用本场分配，不能悄悄退回 Inspector 的直连地址。
            var bootstrap = ClientBootstrap.Instance;
            LobbyBattleJoinInfo admission = bootstrap != null ? bootstrap.BattleAdmission : null;
            if (bootstrap != null)
            {
                // 用户已取消入场时，迟到完成的场景只等待卸载，不再建立战斗连接。
                if (bootstrap.IsLeavingBattle)
                {
                    enabled = false;
                    return;
                }
                if (bootstrap.Flow.Stage != ClientStage.BattleLoading || admission == null)
                    throw new InvalidOperationException("本场战斗尚未分配入场信息。");
                address = admission.host;
                port = admission.port;
                if (admission.protocolVersion != MessageCodec.Version)
                    throw new InvalidDataException("战斗服与客户端协议版本不一致，请同步程序版本。");
            }

            Root.Game.BeginLoading();
            var configs = new Dictionary<string, string>(StringComparer.Ordinal);
            var actorConfigs = new Dictionary<string, ActorConfig>(StringComparer.Ordinal);
            var skillConfigs = new List<SkillConfig>();
            var skillGraphs = new List<SkillGraphConfig>();
            var hitDetectors = new List<HitDetectorConfig>();
            var hitTracks = new List<HitTrackSetData>();
            var shapes = new Dictionary<string, PhysicsShapeData>(StringComparer.Ordinal);
            var anchors = new List<AnchorTrackSetData>();
            var itemConfigs = new List<ItemConfig>();
            var layers = Resources.Load<TextAsset>("Configs/" + Path.GetFileNameWithoutExtension(PhysicsLayerConfig.FileName));
            if (layers == null) throw new InvalidDataException("缺少交互层配置：" + PhysicsLayerConfig.FileName);
            JsonUtility.FromJson<PhysicsLayerConfig>(layers.text).Validate();
            configs.Add(PhysicsLayerConfig.FileName, layers.text);
            foreach (string group in new[] { "Actors", "Worlds", "Skills", "SkillGraphs", "HitDetectors", "HitTracks", "PhysicsShapes", "AnchorTracks", "Items" })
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
                    else if (group == "PhysicsShapes")
                        shapes.Add(asset.name, JsonUtility.FromJson<PhysicsShapeData>(asset.text));
                    else if (group == "AnchorTracks")
                        anchors.Add(JsonUtility.FromJson<AnchorTrackSetData>(asset.text));
                    else if (group == "Items")
                        itemConfigs.Add(JsonUtility.FromJson<ItemConfigData>(asset.text).ToConfig(asset.name));
                }
            }
            var skills = new SkillLibrary(skillConfigs, skillGraphs, hitDetectors, hitTracks);
            var physics = new PhysicsConfigLibrary(shapes, anchors);
            var items = new ItemLibrary(itemConfigs, skills);
            string configHash = ConfigFingerprint.Compute(configs);
            JoinRequest? joinRequest = null;
            if (admission != null)
            {
                if (!string.Equals(configHash, admission.configHash, StringComparison.Ordinal))
                    throw new InvalidDataException("战斗服与客户端配置不一致，请同步完整的 Configs 目录。");
                if (!DateTimeOffset.TryParse(admission.expiresAtUtc, out DateTimeOffset expiresAt)
                    || expiresAt <= DateTimeOffset.UtcNow)
                    throw new InvalidDataException("本场入场凭据已过期，请返回房间重新开局。");
                joinRequest = new JoinRequest(configHash, matchId: admission.matchId,
                    accountId: admission.accountId, joinTicket: admission.joinTicket);
            }
            if (!Proc.Connect(address, port, actorConfigs, skills, configHash, this, physics, items, joinRequest)) enabled = false;
        }
        catch (System.Exception error)
        {
            if (rootProc != null) Proc.ReportInitializationFailure(address, port, error, this);
            else Debug.LogException(error, this);
            enabled = false;
        }
    }

    private void OnDisable()
    {
        if (rootProc != null) Proc.Disconnect();
    }
}
