using System;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using Zelda.Client;

namespace Zelda.Editor.Catalogs
{
    internal static class BattleContentPublisher
    {
        private const string Host = "aliyun";
        private const string BaseDirectory = "/home/gameserver/zelda-content";

        public static string PlatformName(BuildTarget target) => target switch
        {
            BuildTarget.Android => "android",
            BuildTarget.iOS => "ios",
            BuildTarget.StandaloneOSX => "mac",
            BuildTarget.StandaloneWindows or BuildTarget.StandaloneWindows64 => "windows",
            BuildTarget.StandaloneLinux64 => "linux",
            _ => null,
        };

        public static string GetDestination(BuildTarget target)
        {
            string platform = PlatformName(target);
            return platform == null ? null : $"{Host}:{BaseDirectory}/{platform}/";
        }

        public static async Task<string> PublishAsync(BuildTarget target, string packageDirectory)
        {
            string platform = PlatformName(target) ?? throw new NotSupportedException($"客户端不支持目标平台 {target}。");
            string channel = ClientContent.UpdateChannel;
            string buildGuidFile = Path.Combine(packageDirectory, BattleContentReleaseBuild.AotBuildGuidFile);
            if (File.Exists(buildGuidFile))
            {
                string buildGuid = File.ReadAllText(buildGuidFile);
                if (target != BuildTarget.Android || !Regex.IsMatch(buildGuid, @"\A[0-9a-f]{32}\z"))
                    throw new InvalidDataException("资源构建的 APK 标识无效。");
                channel = ClientContent.AndroidAotChannelPrefix + buildGuid;
            }
            string remoteDirectory = $"{BaseDirectory}/{platform}/{channel}";
            string toolsDirectory = Path.GetFullPath(Path.Combine(Application.dataPath, "../ProjectSettings/ContentPackages"));
            var startInfo = new ProcessStartInfo
            {
                FileName = "python3",
                WorkingDirectory = toolsDirectory,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            foreach (string argument in new[] { "-I", "-u", "publish.py", platform, Path.GetFullPath(packageDirectory), Host, remoteDirectory })
                startInfo.ArgumentList.Add(argument);
            using var process = Process.Start(startInfo);
            Task<string> stdout = process.StandardOutput.ReadToEndAsync();
            Task<string> stderr = process.StandardError.ReadToEndAsync();
            await Task.WhenAll(stdout, stderr, Task.Run(() => process.WaitForExit()));
            string log = (stdout.Result + "\n" + stderr.Result).Trim();
            if (process.ExitCode != 0) throw new IOException(log);
            UnityEngine.Debug.Log(log);
            return $"{Host}:{remoteDirectory}/";
        }
    }
}
