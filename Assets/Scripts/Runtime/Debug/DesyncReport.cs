using System;
using System.IO;
using System.Text;
using UnityEngine;
using Zelda.Networking.Snapshots;
using Zelda.Protocol;

/// <summary>输出首次失步快照；写盘失败时仍将完整报告写入控制台。</summary>
public static class DesyncReport
{
    public static string Write(WorldSnapshot snapshot, SnapshotHash serverHash, SnapshotHash localHash,
        string server, long playerId, UnityEngine.Object context)
    {
        var report = new StringBuilder();
        report.AppendLine("世界状态失步：XXH3_128bits，seed=0");
        report.AppendLine($"UTC={DateTime.UtcNow:O}");
        report.AppendLine($"Server={server}, LocalPlayerId={playerId}, Protocol={MessageCodec.Version}");
        report.AppendLine($"Frame={snapshot.Frame}, TickRate={snapshot.TickRate}, LastProcId={snapshot.LastProcId}, Actors={snapshot.Actors.Length}, Players={snapshot.Players.Length}");
        report.AppendLine($"ServerHash={serverHash}");
        report.AppendLine($"LocalHash={localHash}");
        report.AppendLine("本地帧末快照（组件状态为原始二进制的 Base64）：");
        foreach (PlayerBinding player in snapshot.Players)
            report.AppendLine($"PlayerId={player.PlayerId}, ActorId={player.ActorId}");
        foreach (ActorSnapshot actor in snapshot.Actors)
        {
            report.AppendLine($"ActorId={actor.ActorId}, ConfigKey={actor.ConfigKey}");
            foreach (ComponentSnapshot component in actor.Components)
                report.AppendLine($"  {component.Type}={Convert.ToBase64String(component.Data)}");
        }

        string path = "";
        try
        {
            string directory = Path.Combine(Application.persistentDataPath, "DesyncLogs");
            Directory.CreateDirectory(directory);
            path = Path.Combine(directory,
                $"desync_{DateTime.UtcNow:yyyyMMdd_HHmmss_fff}_player{playerId}_frame{snapshot.Frame}.log");
            File.WriteAllText(path, report.ToString(), Encoding.UTF8);
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
        {
            path = "";
            report.AppendLine("失步日志文件保存失败：" + error.Message);
        }
        Debug.LogError($"[失步] 首次发生在第 {snapshot.Frame} 帧。日志：{path}\n{report}", context);
        return path;
    }
}
