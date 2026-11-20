using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;
using YooAsset;
using Zelda.Simulation.Configs;
using Zelda.Simulation.Physics;

namespace Zelda.Client
{
    /// <summary>首包更新内容的所有者，业务加载沿用已就绪的 YooAsset 包裹。</summary>
    public sealed class ClientContent : IDisposable
    {
        private const string PackageName = "BattleContent";
        public const string NonAndroidUpdateDirectory = "v4";
        public const string BootScenePath = "Assets/GameAsset/Scenes/Boot.unity";
        public const string LoginScenePath = "Assets/GameAsset/Scenes/Login.unity";
        public const string LobbyScenePath = "Assets/GameAsset/Scenes/Lobby.unity";
        public const string BattleScenePath = "Assets/GameAsset/Scenes/BattleRoyale01.unity";
        public const string CatalogPath = "Assets/GameAsset/ActorPrefabs.asset";
        public const string ConfigAssetDirectory = "Packages/com.zelda.shared/Configs";
        public const string HotUpdateAssemblyName = "HotUpdate";
        public const string HotUpdateAssetPath = "Assets/GameAsset/HotUpdate/" + HotUpdateAssemblyName + ".dll.bytes";
        public const string AotMetadataResourcesPath = "HybridCLR/AotMetadata";
        public const string AotMetadataAssetDirectory = "Assets/GameAsset/AotMetadata/";
        private const string ConfigPath = ConfigAssetDirectory + "/";

        public ResourcePackage Package { get; private set; }
        public IReadOnlyDictionary<string, string> Configs { get; private set; }
        public string ConfigHash { get; private set; }

        public async UniTask PrepareAsync(string baseUrl, int timeout, HotUpdateView view, CancellationToken token)
        {
            if (Package == null)
            {
                YooAssets.Initialize();
                Package = YooAssets.CreatePackage(PackageName);
            }
            if (Package.InitializeStatus != EOperationStatus.Succeeded)
            {
                InitializePackageOptions options;
                if (Application.isEditor)
                {
                    var simulation = EditorSimulateBuildInvoker.Build(PackageName, (int)EBundleType.VirtualAssetBundle);
                    options = new EditorSimulateModeOptions
                    {
                        EditorFileSystemParameters = FileSystemParameters.CreateDefaultEditorFileSystemParameters(simulation.PackageRootDirectory),
                    };
                }
                else
                {
                    string platform = Application.platform switch
                    {
                        RuntimePlatform.Android => "android",
                        RuntimePlatform.IPhonePlayer => "ios",
                        RuntimePlatform.OSXPlayer => "mac",
                        RuntimePlatform.WindowsPlayer => "windows",
                        RuntimePlatform.LinuxPlayer => "linux",
                        _ => throw new PlatformNotSupportedException(Application.platform.ToString())
                    };
                    string directory = Application.platform == RuntimePlatform.Android
                        ? platform : $"{platform}/{NonAndroidUpdateDirectory}";
                    var remote = new RemoteService($"{baseUrl.TrimEnd('/')}/updates/{directory}");
                    var cache = FileSystemParameters.CreateDefaultSandboxFileSystemParameters(remote);
                    cache.AddParameter(EFileSystemParameter.DownloadWatchdogTimeout, timeout);
                    options = new HostPlayModeOptions { CacheFileSystemParameters = cache };
                }
                var initialize = Package.InitializePackageAsync(options);
                await initialize;
                RequireSucceeded(initialize, "初始化资源包失败", token);
            }

            var version = Package.RequestPackageVersionAsync(new RequestPackageVersionOptions(true, timeout));
            await version;
            RequireSucceeded(version, "检查资源版本失败", token);

            var manifest = Package.LoadPackageManifestAsync(new LoadPackageManifestOptions(version.PackageVersion, timeout));
            await manifest;
            RequireSucceeded(manifest, "加载资源清单失败", token);
            foreach (string path in new[] { LoginScenePath, LobbyScenePath, BattleScenePath, CatalogPath })
                if (!Package.GetAssetInfo(path).IsValid) throw new InvalidDataException($"资源清单缺少 {path}。");
            if (!Application.isEditor && !Package.GetAssetInfo(HotUpdateAssetPath).IsValid)
                throw new InvalidDataException($"资源清单缺少热更程序集 {HotUpdateAssemblyName}。");

            var downloader = Package.CreateResourceDownloader(new ResourceDownloaderOptions(4, 2));
            if (downloader.TotalDownloadCount > 0)
                await DownloadAsync(downloader, view, token);

            view.ShowVerifying();
            await UniTask.Yield(PlayerLoopTiming.Update, token);
            Configs = ReadConfigs();
            ConfigHash = ConfigFingerprint.Compute(Configs);
            var unload = Package.UnloadUnusedAssetsAsync();
            await unload;
            RequireSucceeded(unload, "释放配置资源失败", token);
            Debug.Log($"BattleContent ready: {version.PackageVersion}, {downloader.TotalDownloadCount} downloaded files, "
                + $"{Configs.Count} configs, config hash {ConfigHash}.");
        }

        private static async UniTask DownloadAsync(ResourceDownloaderOperation downloader, HotUpdateView view,
            CancellationToken token)
        {
            var confirmed = new UniTaskCompletionSource();
            view.ShowAvailable(downloader.TotalDownloadBytes, () => confirmed.TrySetResult());
            await confirmed.Task.AttachExternalCancellation(token);
            token.ThrowIfCancellationRequested();

            double started = Time.realtimeSinceStartupAsDouble;
            view.ShowDownloading(0, downloader.TotalDownloadBytes);
            void Progress(DownloadProgressChangedEventArgs args)
            {
                double elapsed = Time.realtimeSinceStartupAsDouble - started;
                view.ShowDownloading(args.CurrentDownloadBytes, args.TotalDownloadBytes,
                    elapsed > 0 ? args.CurrentDownloadBytes / elapsed : 0);
            }
            downloader.DownloadProgressChanged += Progress;
            try
            {
                downloader.StartDownload();
                await downloader;
                RequireSucceeded(downloader, "下载资源失败", token);
            }
            finally { downloader.DownloadProgressChanged -= Progress; }
        }

        private Dictionary<string, string> ReadConfigs()
        {
            var configs = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (AssetInfo info in Package.GetAllAssetInfos())
            {
                string path = info.AssetPath;
                if (!path.StartsWith(ConfigPath, StringComparison.Ordinal)
                    || !path.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) continue;
                using AssetHandle handle = Package.LoadAssetSync<TextAsset>(path);
                TextAsset asset = handle.GetAssetObject<TextAsset>();
                if (handle.Status != EOperationStatus.Succeeded || asset == null)
                    throw new InvalidDataException($"加载配置失败：{path}。{handle.Error}");
                configs.Add(path.Substring(ConfigPath.Length), asset.text);
            }
            if (!configs.ContainsKey(PhysicsLayerConfig.FileName))
                throw new InvalidDataException("战斗资源缺少交互层配置。");
            return configs;
        }

        public async UniTask LoadSceneAsync(string path)
        {
            var scene = Package.LoadSceneAsync(path, LoadSceneMode.Single);
            await scene;
            if (scene.Status == EOperationStatus.Succeeded) return;
            string error = scene.Error;
            scene.Release();
            throw new InvalidDataException($"加载场景失败：{path}。{error}");
        }

        public void Dispose()
        {
            if (Package != null) YooAssets.Destroy();
        }

        private static void RequireSucceeded(AsyncOperationBase operation, string description, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if (operation.Status != EOperationStatus.Succeeded)
                throw new IOException(description + "。" + operation.Error);
        }

        private sealed class RemoteService : IRemoteService
        {
            private readonly string rootUrl;

            internal RemoteService(string rootUrl) => this.rootUrl = rootUrl;

            public IReadOnlyList<string> GetRemoteUrls(string fileName) => new[] { rootUrl + "/" + fileName };
        }
    }
}
