using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Threading;
using Cysharp.Threading.Tasks;
using HybridCLR;
using UnityEngine;
using YooAsset;

namespace Zelda.Client
{
    [DisallowMultipleComponent]
    public sealed class ClientBoot : MonoBehaviour
    {
        [SerializeField] private HotUpdateView updateView;
        [SerializeField] private string lobbyBaseUrl;
        [SerializeField, Min(1)] private int requestTimeoutSeconds = 15;

        private ClientContent content = new ClientContent();
        private readonly CancellationTokenSource lifetime = new CancellationTokenSource();
        private Assembly hotUpdateAssembly;
        private bool preparing;

        private void Awake()
        {
            DontDestroyOnLoad(gameObject);
            updateView.ShowChecking();
        }

        private IEnumerator Start()
        {
            yield return null;
            Prepare();
        }

        private void Prepare() => PrepareAsync().Forget();

        private async UniTask PrepareAsync()
        {
            if (preparing) return;
            preparing = true;
            updateView.ShowChecking();
            try
            {
                await content.PrepareAsync(lobbyBaseUrl, requestTimeoutSeconds, updateView, lifetime.Token);
                Assembly entry = LoadHotUpdate();
                var start = (Func<ClientContent, string, int, CancellationToken, UniTask>)Delegate.CreateDelegate(
                    typeof(Func<ClientContent, string, int, CancellationToken, UniTask>),
                    entry.GetType("Zelda.Client.ClientBootstrap", throwOnError: true), "StartAsync");

                updateView.ShowReady();
                await start(content, lobbyBaseUrl, requestTimeoutSeconds, lifetime.Token);
                content = null;
                Destroy(gameObject);
            }
            catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { }
            catch (Exception error)
            {
                Debug.LogException(error, this);
                updateView.ShowFailure("资源准备失败，请重试。", Prepare);
            }
            finally { preparing = false; }
        }

        private Assembly LoadHotUpdate()
        {
            if (hotUpdateAssembly != null) return hotUpdateAssembly;
            if (Application.isEditor)
                return hotUpdateAssembly = Assembly.Load(ClientContent.HotUpdateAssemblyName);

            if (Application.platform == RuntimePlatform.Android)
            {
                LoadDownloadedAotMetadata();
            }
            else
            {
                foreach (TextAsset asset in Resources.LoadAll<TextAsset>(ClientContent.AotMetadataResourcesPath))
                    LoadAotMetadata(asset);
            }

            using AssetHandle handle = content.Package.LoadAssetSync<TextAsset>(ClientContent.HotUpdateAssetPath);
            var dll = handle.GetAssetObject<TextAsset>();
            if (handle.Status != EOperationStatus.Succeeded || dll == null)
                throw new InvalidDataException($"加载热更程序集失败：{ClientContent.HotUpdateAssemblyName}。{handle.Error}");
            return hotUpdateAssembly = Assembly.Load(dll.bytes);
        }

        private void LoadDownloadedAotMetadata()
        {
            using AssetHandle guidHandle = content.Package.LoadAssetSync<TextAsset>(ClientContent.AotBuildGuidAssetPath);
            var marker = guidHandle.GetAssetObject<TextAsset>();
            if (guidHandle.Status != EOperationStatus.Succeeded || marker == null)
                throw new InvalidDataException($"读取 AOT 元数据的 APK 构建标识失败。{guidHandle.Error}");
            string buildGuid = ClientContent.NormalizeBuildGuid(Application.buildGUID);
            string downloadedGuid = marker.text.Trim();
            if (!string.Equals(downloadedGuid, buildGuid, StringComparison.Ordinal))
                throw new InvalidDataException($"下载的 AOT 元数据与当前 APK 不匹配。当前：{buildGuid}，下载：{downloadedGuid}。");

            int loaded = 0;
            foreach (AssetInfo info in content.Package.GetAllAssetInfos())
            {
                string path = info.AssetPath;
                if (!path.StartsWith(ClientContent.AotMetadataAssetDirectory, StringComparison.Ordinal) ||
                    !path.EndsWith(".dll.bytes", StringComparison.OrdinalIgnoreCase))
                    continue;

                using AssetHandle handle = content.Package.LoadAssetSync<TextAsset>(path);
                var asset = handle.GetAssetObject<TextAsset>();
                if (handle.Status != EOperationStatus.Succeeded || asset == null)
                    throw new InvalidDataException($"读取 AOT 元数据失败：{path}。{handle.Error}");
                LoadAotMetadata(asset);
                loaded++;
            }
            if (loaded == 0)
                throw new InvalidDataException($"资源包缺少 APK {buildGuid} 的 AOT 元数据文件。");
            Debug.Log($"已补充 APK {buildGuid} 的 AOT 元数据，共 {loaded} 份。");
        }

        private static void LoadAotMetadata(TextAsset asset)
        {
            var result = RuntimeApi.LoadMetadataForAOTAssembly(asset.bytes, HomologousImageMode.SuperSet);
            if (result != LoadImageErrorCode.OK && result != LoadImageErrorCode.HOMOLOGOUS_ASSEMBLY_HAS_LOADED)
                throw new InvalidDataException($"补充 AOT 元数据失败：{asset.name}，{result}。");
        }

        private void OnDestroy()
        {
            lifetime.Cancel();
            content?.Dispose();
            lifetime.Dispose();
        }
    }
}
