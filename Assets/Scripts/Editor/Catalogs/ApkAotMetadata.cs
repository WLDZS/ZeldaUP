using System;
using System.IO;
using System.IO.Compression;
using HybridCLR;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Zelda.Client;

namespace Zelda.Editor.Catalogs
{
    internal sealed class ApkAotMetadata : BuildPlayerProcessor, IPostprocessBuildWithReport
    {
        private const string CatalogPathFile = "CatalogPath.txt";
        private static string bootApkPath;

        private static string ArchiveRoot => Path.Combine(SettingsUtil.ProjectDir, "Build", "AotMetadata", "Android");
        private static string LatestMarker => Path.Combine(ArchiveRoot, "latest.txt");

        // HybridCLR copies this build's stripped assemblies in its order-0 callback.
        public override int callbackOrder => int.MaxValue;

        public override void PrepareForBuild(BuildPlayerContext context)
        {
            BuildPlayerOptions options = context.BuildPlayerOptions;
            bootApkPath = null;
            if (options.target != BuildTarget.Android
                || options.scenes?.Length != 1 || options.scenes[0] != ClientContent.BootScenePath
                || !string.Equals(Path.GetExtension(options.locationPathName), ".apk", StringComparison.OrdinalIgnoreCase)
                || (options.options & (BuildOptions.BuildScriptsOnly | BuildOptions.PatchPackage)) != 0
                || EditorUserBuildSettings.exportAsGoogleAndroidProject
                || EditorUserBuildSettings.buildAppBundle
                || PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android) != ScriptingImplementation.IL2CPP)
                return;

            bootApkPath = Path.GetFullPath(options.locationPathName);
        }

        public void OnPostprocessBuild(BuildReport report)
        {
            BuildSummary summary = report.summary;
            if (bootApkPath == null || summary.platform != BuildTarget.Android
                || summary.result is BuildResult.Failed or BuildResult.Cancelled
                || Path.GetFullPath(summary.outputPath) != bootApkPath)
                return;

            string apkPath = bootApkPath;
            bootApkPath = null;
            if (!Guid.TryParseExact(summary.guid.ToString(), "N", out Guid guid) || guid == Guid.Empty)
                throw new BuildFailedException("APK 没有有效的构建 GUID，无法归档配套 AOT 元数据。");

            string buildGuid = guid.ToString("N");
            if (!HasBuildGuid(apkPath, buildGuid))
                throw new BuildFailedException($"APK 内的构建 GUID 与当前构建报告不匹配，无法归档 AOT 元数据。{apkPath}");

            string source = SettingsUtil.GetAssembliesPostIl2CppStripDir(BuildTarget.Android);
            string[] assemblies = Directory.Exists(source) ? Directory.GetFiles(source, "*.dll") : Array.Empty<string>();
            if (assemblies.Length == 0)
                throw new BuildFailedException($"HybridCLR 未输出当前 APK 裁剪后的 AOT 程序集。{source}");

            string archive = Path.Combine(ArchiveRoot, buildGuid);
            Directory.CreateDirectory(ArchiveRoot);
            string work = Path.Combine(ArchiveRoot, ".tmp-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(work);
            try
            {
                if (!Directory.Exists(archive))
                {
                    string snapshot = Path.Combine(work, "assemblies");
                    Directory.CreateDirectory(snapshot);
                    foreach (string assembly in assemblies)
                        File.Copy(assembly, Path.Combine(snapshot, Path.GetFileName(assembly)));
                    File.WriteAllText(Path.Combine(snapshot, CatalogPathFile), ClientContent.CatalogPath);
                    Directory.Move(snapshot, archive);
                }

                string marker = Path.Combine(work, "latest.txt");
                File.WriteAllText(marker, buildGuid);
                if (File.Exists(LatestMarker)) File.Replace(marker, LatestMarker, null);
                else File.Move(marker, LatestMarker);
            }
            finally
            {
                Directory.Delete(work, recursive: true);
            }
            Debug.Log($"已归档当前 APK 的 {assemblies.Length} 个 AOT 程序集。{archive}");
        }

        internal static (string Directory, string BuildGuid) GetLatest()
        {
            if (File.Exists(LatestMarker)
                && Guid.TryParseExact(File.ReadAllText(LatestMarker).Trim(), "N", out Guid guid)
                && guid != Guid.Empty)
            {
                string buildGuid = guid.ToString("N");
                string archive = Path.Combine(ArchiveRoot, buildGuid);
                string catalogPathFile = Path.Combine(archive, CatalogPathFile);
                if (File.Exists(catalogPathFile) && File.ReadAllText(catalogPathFile) == ClientContent.CatalogPath &&
                    Directory.GetFiles(archive, "*.dll").Length > 0)
                    return (archive, buildGuid);
            }

            throw new BuildFailedException("没有与当前资源目录匹配的 Android APK AOT 存档。请先在 Build Profiles 中只勾选 Boot 并构建 IL2CPP APK。");
        }

        private static bool HasBuildGuid(string apkPath, string buildGuid)
        {
            if (!File.Exists(apkPath)) return false;

            using var apk = new ZipArchive(File.OpenRead(apkPath), ZipArchiveMode.Read);
            var bootConfig = apk.GetEntry("assets/bin/Data/boot.config");
            if (bootConfig == null) return false;

            using var reader = new StreamReader(bootConfig.Open());
            string line;
            while ((line = reader.ReadLine()) != null)
                if (line.Equals("build-guid=" + buildGuid, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }
    }
}
