using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using HybridCLR.Commands;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using YooAsset;
using YooAsset.Editor;
using Zelda.Client;

namespace Zelda.Editor.Catalogs
{
    public static class BattleContentReleaseBuild
    {
        internal const string PackageName = "BattleContent";
        internal const string AotBuildGuidFile = "AotBuildGuid.txt";

        public static string GetPackageRoot(BuildTarget target) =>
            Path.Combine(BundleBuilderHelper.GetDefaultBuildOutputRoot(), target.ToString(), PackageName);

        internal static bool IsValidVersion(string version) =>
            version != null && Regex.IsMatch(version, @"\A[A-Za-z0-9](?:[A-Za-z0-9._-]*[A-Za-z0-9_-])?\z");

        public static string Build(string version)
        {
            if (!IsValidVersion(version))
                throw new ArgumentException("版本只能使用字母、数字、点、下划线和连字符，须以字母或数字开头，且不能以点结尾。", nameof(version));

            BuildTarget target = EditorUserBuildSettings.activeBuildTarget;
            string outputDirectory = Path.Combine(GetPackageRoot(target), version);
            RequireNewVersionDirectory(outputDirectory);
            if (EditorSceneUtility.HasDirtyScenes())
                throw new BuildFailedException("当前有未保存的场景。请先保存要构建的场景，或选择已有版本进行发布。");

            var apk = target == BuildTarget.Android ? ApkAotMetadata.GetLatest() : default;
            var metadataGroup = BundleCollectorSettingData.Setting.Packages.Single(package => package.PackageName == PackageName)
                .Groups.Single(group => group.GroupName == "AotMetadata");
            string previousMetadataRule = metadataGroup.ActiveRuleName;
            ConfigBuildProcessor.ValidateConfigs();
            PrefabCatalogBuilder.Build();

            var parameters = new ScriptableBuildParameters
            {
                BuildOutputRoot = BundleBuilderHelper.GetDefaultBuildOutputRoot(),
                BundledFileRoot = BundleBuilderHelper.GetStreamingAssetsRoot(),
                BuildPipeline = nameof(ScriptableBuildPipeline),
                BuildBundleType = (int)EBundleType.AssetBundle,
                BuildTarget = target,
                PackageName = PackageName,
                PackageVersion = version,
                EnableSharePackRule = true,
                VerifyBuildingResult = true,
                FileNameStyle = EFileNameStyle.HashName,
                CompressOption = ECompressOption.LZ4,
                BuiltinShadersBundleName = DefaultBundlePackRule.CreateShadersPackRuleResult()
                    .GetBundleName(PackageName, BundleCollectorSettingData.Setting.UniqueBundleName),
            };

            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            string workDirectory = Path.Combine(projectRoot, "Build", "BattleContentRelease_" + Guid.NewGuid().ToString("N"));
            string stagedDll = Path.Combine(projectRoot, ClientContent.HotUpdateAssetPath);
            string previousDll = Path.Combine(workDirectory, "PreviousHotUpdate.bytes");
            string metadataDirectory = Path.Combine(projectRoot, ClientContent.AotMetadataAssetDirectory);
            string previousMetadata = Path.Combine(workDirectory, "PreviousAotMetadata");
            string[] metadataPaths = Array.Empty<string>();
            bool stagingMetadata = false;
            bool restoredMetadata = false;
            bool installed = false;
            bool built = false;
            bool mayHaveCreatedOutput = false;
            try
            {
                CompileDllCommand.CompileDll(workDirectory, target, developmentBuild: false);
                string compiledDll = Path.Combine(workDirectory, ClientContent.HotUpdateAssemblyName + ".dll");
                if (!File.Exists(compiledDll) || AssemblyName.GetAssemblyName(compiledDll).Name != ClientContent.HotUpdateAssemblyName)
                    throw new BuildFailedException($"目标平台编译未生成有效的 {ClientContent.HotUpdateAssemblyName}.dll。");

                if (target == BuildTarget.Android)
                {
                    string[] assemblies = BattleContentAotMetadata.SelectAssemblies(apk.Directory, workDirectory);
                    Directory.CreateDirectory(previousMetadata);
                    foreach (string file in MetadataFiles(metadataDirectory))
                        File.Copy(file, Path.Combine(previousMetadata, Path.GetFileName(file)));
                    stagingMetadata = true;
                    metadataPaths = StageMetadata(metadataDirectory, assemblies, apk.BuildGuid);
                    metadataGroup.ActiveRuleName = nameof(EnableGroup);
                }
                else metadataGroup.ActiveRuleName = nameof(DisableGroup);

                if (File.Exists(stagedDll)) File.Replace(compiledDll, stagedDll, previousDll);
                else File.Move(compiledDll, stagedDll);
                installed = true;
                ImportStagedDll();

                RequireNewVersionDirectory(outputDirectory);
                var result = new ScriptableBuildPipeline().Run(parameters, true);
                // The prepare task only validates the version directory and cannot have created it.
                mayHaveCreatedOutput = result.FailedTask != nameof(TaskPrepare_SBP);
                if (!result.Success) throw new BuildFailedException(result.ErrorInfo);
                VerifyReport(outputDirectory, target, version, metadataPaths);
                if (stagingMetadata) File.WriteAllText(Path.Combine(outputDirectory, AotBuildGuidFile), apk.BuildGuid);

                built = true;
                return outputDirectory;
            }
            catch
            {
                try
                {
                    try
                    {
                        if (installed) RestoreStagedDll(stagedDll, previousDll);
                    }
                    finally
                    {
                        if (stagingMetadata)
                        {
                            foreach (string file in MetadataFiles(metadataDirectory)) File.Delete(file);
                            foreach (string file in Directory.GetFiles(previousMetadata))
                                File.Copy(file, Path.Combine(metadataDirectory, Path.GetFileName(file)));
                            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                            restoredMetadata = true;
                        }
                    }
                }
                finally
                {
                    if (mayHaveCreatedOutput && Directory.Exists(outputDirectory))
                        Directory.Delete(outputDirectory, recursive: true);
                }
                throw;
            }
            finally
            {
                metadataGroup.ActiveRuleName = previousMetadataRule;
                if ((built || (!File.Exists(previousDll) && (!stagingMetadata || restoredMetadata))) && Directory.Exists(workDirectory))
                    Directory.Delete(workDirectory, recursive: true);
            }
        }

        private static string[] MetadataFiles(string directory) => Directory.GetFiles(directory)
            .Where(file =>
            {
                string name = Path.GetFileName(file);
                return name.EndsWith(".dll.bytes", StringComparison.OrdinalIgnoreCase)
                    || name.EndsWith(".dll.bytes.meta", StringComparison.OrdinalIgnoreCase)
                    || name == Path.GetFileName(ClientContent.AotBuildGuidAssetPath)
                    || name == Path.GetFileName(ClientContent.AotBuildGuidAssetPath) + ".meta";
            }).ToArray();

        private static string[] StageMetadata(string directory, string[] assemblies, string buildGuid)
        {
            string[] names = assemblies.Select(path => Path.GetFileName(path) + ".bytes").ToArray();
            foreach (string file in Directory.GetFiles(directory, "*.dll.bytes"))
            {
                string name = Path.GetFileName(file);
                if (!names.Contains(name, StringComparer.Ordinal))
                    AssetDatabase.DeleteAsset(ClientContent.AotMetadataAssetDirectory + name);
            }

            for (int index = 0; index < assemblies.Length; index++)
                File.Copy(assemblies[index], Path.Combine(directory, names[index]), overwrite: true);
            File.WriteAllText(Path.Combine(directory, Path.GetFileName(ClientContent.AotBuildGuidAssetPath)), buildGuid);

            string[] paths = names.Select(name => ClientContent.AotMetadataAssetDirectory + name)
                .Append(ClientContent.AotBuildGuidAssetPath).ToArray();
            foreach (string path in paths)
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
            return paths;
        }

        private static void RequireNewVersionDirectory(string path)
        {
            if (Directory.Exists(path) || File.Exists(path))
                throw new BuildFailedException($"该资源版本已存在：{path}");
        }

        private static void ImportStagedDll()
        {
            AssetDatabase.ImportAsset(ClientContent.HotUpdateAssetPath,
                ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
        }

        private static void RestoreStagedDll(string stagedDll, string previousDll)
        {
            if (File.Exists(previousDll))
            {
                File.Replace(previousDll, stagedDll, null);
                ImportStagedDll();
            }
            else if (!AssetDatabase.DeleteAsset(ClientContent.HotUpdateAssetPath))
            {
                File.Delete(stagedDll);
                File.Delete(stagedDll + ".meta");
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            }
        }

        private static void VerifyReport(string outputDirectory, BuildTarget target, string version, string[] metadataPaths)
        {
            string reportPath = Path.Combine(outputDirectory, YooAssetConfiguration.GetBuildReportFileName(PackageName, version));
            var report = BuildReport.Deserialize(File.ReadAllText(reportPath));
            if (report.Summary.BuildPackageName != PackageName || report.Summary.BuildTarget != target ||
                report.Summary.BuildPackageVersion != version)
                throw new BuildFailedException("构建报告的包名、平台或版本与本次构建不匹配。");

            string[] requiredPaths = { ClientContent.LoginScenePath, ClientContent.LobbyScenePath,
                ClientContent.BattleScenePath, ClientContent.CatalogPath, ClientContent.HotUpdateAssetPath };
            var missingPaths = requiredPaths.Except(report.AssetInfos.Select(asset => asset.AssetPath)).ToArray();
            if (missingPaths.Length > 0)
                throw new BuildFailedException("BattleContent 缺少必需资源：" + string.Join(", ", missingPaths));
            var dllAsset = report.GetAssetInfo(ClientContent.HotUpdateAssetPath);
            var dllBundle = report.GetBundleInfo(dllAsset.MainBundleName);
            if (report.AssetInfos.Count(asset => asset.AssetPath.EndsWith(".dll.bytes", StringComparison.OrdinalIgnoreCase)
                    && !metadataPaths.Contains(asset.AssetPath, StringComparer.Ordinal)) != 1 ||
                report.AssetInfos.Count(asset => asset.MainBundleName == dllBundle.BundleName) != 1 ||
                !File.Exists(Path.Combine(outputDirectory, dllBundle.FileName)))
                throw new BuildFailedException("BattleContent 必须包含一份独立打包的 HotUpdate.dll.bytes。");

            var metadata = report.AssetInfos.Where(asset =>
                asset.AssetPath.StartsWith(ClientContent.AotMetadataAssetDirectory, StringComparison.Ordinal)).ToArray();
            if (!metadataPaths.ToHashSet(StringComparer.Ordinal).SetEquals(metadata.Select(asset => asset.AssetPath)))
                throw new BuildFailedException("BattleContent 的 AOT 元数据与本次构建不匹配。");
            if (metadata.Length > 0)
            {
                string bundleName = metadata[0].MainBundleName;
                var bundle = report.GetBundleInfo(bundleName);
                if (metadata.Any(asset => asset.MainBundleName != bundleName) ||
                    report.AssetInfos.Count(asset => asset.MainBundleName == bundleName) != metadata.Length ||
                    !File.Exists(Path.Combine(outputDirectory, bundle.FileName)))
                    throw new BuildFailedException("AOT 元数据必须收集到同一个独立的 Bundle。");
            }
        }
    }
}
