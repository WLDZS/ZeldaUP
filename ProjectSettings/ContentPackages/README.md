# 首包与 BattleContent

| 交付内容 | 包含内容 |
| --- | --- |
| Android APK | Boot 场景、下载界面、AOT 代码、项目输入和渲染配置 |
| BattleContent | 登录、大厅和正式战斗场景、依赖资源、`ActorPrefabs.asset`、共享 JSON 和一份 `HotUpdate.dll.bytes`。Android 构建还包含客户端从服务器下载的 AOT 补充元数据 |

`Zelda.AOT` 启动 Boot，`Zelda.AOT.Content` 下载并验证资源和配置。Player 加载补充元数据后，从 `BattleContent` 加载一份 `HotUpdate.dll`，再调用 `ClientBootstrap.StartAsync` 进入登录。大厅、房间和战斗客户端代码统一编进 `HotUpdate`，源码仍按 `Lobby` 和 `Battle` 目录组织。`Zelda.Simulation` 由首包和战斗服分别编译，HotUpdate 调用其中的模拟和协议接口。

编辑器从 `Boot.unity` 进入 Play 时，YooAsset 使用 EditorSimulate 读取项目资源，Boot 加载编辑器已编译的 `HotUpdate` 程序集。正式 IL2CPP 客户端用远端资源包验证下载及 DLL 加载。

## 构建并发布 BattleContent

在 Unity 打开 **Tools → Zelda → 资源构建与发布**。窗口按当前 Build Target 显示本地版本和服务器目录。构建版本号默认使用本地时间，也可以填写新版本号。

| 按钮 | 操作 |
| --- | --- |
| 构建 | 校验共享配置，更新预制体目录并编译当前平台的发布版 DLL。Android 使用最近一次 Boot APK 对应的裁剪后 DLL，自动挑选所需元数据并写到 `Assets/GameAsset/AotMetadata`。YooAsset 将它们与其他资源一起构建到 `Bundles/<平台>/BattleContent/<版本>/` |
| 发布 | 上传「已有构建版本」中选中的产物。Android 列表显示包含 AOT 补充元数据、可用于现行发布流程的构建 |
| 构建并部署 | 构建新版本，成功后将本次输出发布到窗口显示的服务器目录。若上传失败，可在「已有构建版本」中选中同一版本重新发布 |

发布使用 Python 3 和 SSH 别名 `aliyun`。Android 资源发布到 `/home/gameserver/zelda-content/android/`，Boot 从 `/updates/android/BattleContent.version` 获取当前资源版本，并按对应清单下载资源和 AOT 元数据。发布工具先上传并校验 Bundle 和清单，最后更新版本文件。Android 下载缓存使用 YooAsset 默认目录。

### 手动使用官方菜单

1. 在编辑器进入一次 Play，让工程检查共享配置并生成 `Assets/GameAsset/ActorPrefabs.asset`。先处理 Play 前置检查提示的配置错误。
2. 切到目标构建平台。在 `HybridCLR → Settings` 的程序集列表中确认只有 `HotUpdate`。执行 `HybridCLR → CompileDll → ActiveBuildTarget_Release`，将 `Library/HybridCLR/HotUpdateDlls/<平台>/HotUpdate.dll` 复制成 `Assets/GameAsset/HotUpdate/HotUpdate.dll.bytes`。 [HybridCLR 编译说明](https://www.hybridclr.cn/docs/basic/com.code-philosophy.hybridclr#compiledll)
3. 在 `YooAsset → Bundle Collector` 查看 `BattleContent → HotUpdate`。这个分组用内置的 `MainAssetCollector`、`CollectAll` 和 `PackSeparately` 收集该目录。放入 DLL 后会显示一个主资源，取出后显示零个。首次配置空项目时可导入同目录的 `BattleContent.yooasset.xml`。 [YooAsset 资源配置](https://www.yooasset.com/docs/guide-editor/AssetBundleCollector)
4. 在 `YooAsset → Bundle Builder` 选择 `BattleContent` 和 `ScriptableBuildPipeline`，填写新包版本。文件名风格选择 `HashName`，压缩选择 `LZ4`，首包文件拷贝选 `None`，点击构建。产物默认在 `Bundles/<平台>/BattleContent/<版本>/`。用报告核对 `HotUpdate.dll.bytes` 和三个业务场景。 [YooAsset 资源构建](https://www.yooasset.com/docs/guide-editor/AssetBundleBuilder)

`MenuScenes` 收集登录和大厅场景。`ActorPrefabs` 分组收集预制体清单和 `Assets/GameAsset/Effects/HitFlashVariants`。`SimulationConfigs` 收集 `LockstepServer/shared/Configs` 中的 JSON。客户端和战斗服分别用完整配置计算指纹。

制作新版 Android 发布包时用「资源构建与发布」，它会自动填充分组并记录 APK 构建标识。手动用 YooAsset 菜单可以预览收集结果，已有 v2 版本仍按原有格式发布。

## 构建正式首包

在构建副本中保持 `ZeldaUP` 与 `LockstepServer/shared` 相邻，并安装对应 Unity 版本的 HybridCLR 补丁。

1. 把资源包产物的 `link.xml` 放到 `Assets` 下，保留远端资源会使用的类型。预制体清单、受击闪白材质和共享 JSON 已由 `BattleContent` 收集，首包构建无需暂存这些资产。
2. 在 Unity 的 `Build Profiles` 中只启用 `Boot.unity`，关闭 `Development Build`，执行 `HybridCLR → Generate → All` 生成首包需要的代码，再点 Unity 的 `Build` 构建 IL2CPP APK。APK 构建回调自动保存本次裁剪后的程序集到 `Build/AotMetadata/Android/<APK 构建 GUID>/`。 [HybridCLR 官方打包流程](https://www.hybridclr.cn/docs/basic/buildpipeline)
3. 打开「资源构建与发布」。工具根据 APK 存档生成 YooAsset 可收集的元数据资产。发布后，Android Boot 会先下载并补载元数据，再加载 `HotUpdate.dll`。日常热更复用已发 APK 的 AOT 元数据。工具默认取最近一次构建的存档，发布前确认它对应线上客户端的 AOT 代码。 [HybridCLR 补充元数据说明](https://www.hybridclr.cn/docs/basic/aotgeneric#获得补充元数据dll)

切换到 `/updates/android/` 需要构建并安装包含新版 Boot 的 APK。首次安装测试前，先通过「构建并部署」发布配套资源。

2026-11-20 在小米 13（Android 16）上确认 Unity 6000.3.28f1 会在 `DrawSplashScreenBackground` 原生绘制阶段闪退。工程已关闭 Unity 启动画面。只含 Boot 的新 APK 在同一台手机上成功进入资源检查。

非 Android Player 仍从 `Assets/Resources/HybridCLR/AotMetadata/` 读取补充元数据，编辑器继续从本地程序集启动。
