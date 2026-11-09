初始空岛中央区域预览

查看入口
Unity 工程：/Users/my/Projects/Zelda/ZeldaUP
场景：Assets/GameAsset/Scenes/w.unity（由 GreatSkyIslandCenter.unity 保留 GUID 重命名）
Scene 视图可自由查看；Game 视图使用场景预览相机。当前不是游戏逻辑关卡。
原始区域约为 x=100..650、z=1000..1650；相交的岛体保留完整块，避免截断岩壁。
Unity 坐标减去原点 [375,1500,1325] 后反射 X；原版坐标和来源在元数据中保留。

内容
330 个静态模型导出，原版模型放置及父子 TRS 来自 StartIslandMerge2 的 Static/Dynamic Banc。
Merged Banc 已展开；原 FBX 的轴转换保留在模型子节点，原始放置保存在独立父节点。
22 块原 CRBIN 岛体/洞体，加 30 块原高度图补面；无手绘替代地形。
原高度图与材质图各 30 块均通过压缩数据逐字节回编验证。
洞口采用原 Shader 的材质高位遮罩；与 CRBIN 完全贴合的重复面在 Unity 预览中省略。
原版条件显示信息用于区分初次到访和返回空岛阶段。按原 GameData 初始默认值过滤后，
当前启用 11,873 个放置，禁用另阶段 110 个；来源见 InitialStageVisibility.json。

Shader 与天空
使用 OriginalSurface / OriginalTerrain / OriginalWaterNative / OriginalWaterfall / OriginalSkyNative。
已从原 NVN 程序还原部分真实计算，包括建筑双层材质、草叶颜色路径、透明混合、
岛体三层材质权重、RG 法线重建、非线性顶点 grade 与高度图洞口遮罩。
天空直接使用原 skybin 解出的3块 half-float LUT，保留原 AGL 采样、相位、太阳盘公式。
已根据原 CPU 还原 GroundColor alpha 取反和 BeginningSkyClimate 的正午 Rayleigh=1.25。
色调映射使用实际游戏 AglShader 的指数 HDR Compose；当前整体曝光 -1 EV 为 Unity 视觉校准。
Sandbox 与空岛共用原天空、雾及 HDR 环境输入；Link 阳光倍率 0.6 同为视觉校准，非原游戏当帧曝光证据。
散射雾采用原 near120m/far24000m/attenuation40/density.85/horizontal2.5，
不透明物体与透明水体共用原天空 LUT 和公式；不再使用早期任意线性雾。
场景使用原云海平面。中层云四视图/VAT核心已移植，但当前成像仍有差异，
44个作者云组及232个云布点保留在关闭的研究组中，避免错误薄膜遮挡主预览。
草使用原 GrassBlade/Cross/TurfBlade 的程序网格与原分层点分布。Cross按原7.8125m patch烘焙，
近景高草和低草按原1.953125m patch共享原网格池实例化；原MATE→TurfSet控制矮草。
已复现原倒数距离带、GSTS分层资格与低4bit静态Mow.G局部排草，已移除旧Unity射线遮罩。
动态Field、其余Mow写入/移动窗口、风/交互、cave材质查询与完整索引子段选择仍有适配，详见Grass/GrassPortNotes.txt。
原环境光消费链、全部特殊材质、完整延迟光照和动态云尚未等价移植；不宣称1:1。
已确认的计算、推断与未实现部分分别见 ShaderPortNotes.txt 和 ShaderFindings.txt。

验证
实际 Unity 渲染图：Preview_Overview.png、Preview_CentralPlateau.png、
Preview_Horizon.png、Preview_GroundLevel.png、Preview_GrassDetail.png、
Preview_BladeDetail.png、Preview_TurfDetail.png。
截图先渲染到线性 HDRHalf，再转换为 sRGB PNG，避免在原色调映射前丢失亮部。
最终场景检查：SceneValidation.json；地面样本：HeightSurfaceGroundValidation.json。
仅进行编辑器导入、编译与画面检查；未接入游戏碰撞、任务、角色、交互或移动端性能验证。
少量特殊/缺失纹理，以及一个解码异常的边缘地下洞体，已在 ExtractionAudit.json
和原 cave manifest 中记录，没有用不明来源图片或错误几何替换。

来源与重建
原始游戏数据：work/romfs，完整哈希与路径见 SourceManifest/ExtractionAudit。
中间产物：work/great_sky_island；可导入导出物：output/GreatSkyIslandCenter。
工具与原始 Shader 证据：work/great_sky_island/shader_analysis、REA_SourceEvidence.json。
提取及导入脚本：scripts/asset_extraction/*great_sky_island* 与 *GreatSkyIsland*.cs。
这些脚本仅在显式执行时生成资产，不在进入 Play 或构建时自动重新生成地图。
先 pack_great_sky_island_caves.py，后 pack_great_sky_island_heightmap.py；后者追加原高度补面。
Unity 导入顺序：ImportGreatSkyIsland.Run → ImportGreatSkyIslandTerrain.Run
→ ImportGreatSkyIslandNativeSky.Run → ConfigureGreatSkyIslandEnvironment.Run
→ ImportGreatSkyIslandClouds.Run → ImportGreatSkyIslandCloudImpostors.Run
→ ImportGreatSkyIslandGrass.Run → ImportGreatSkyIslandBlade.Run
→ ImportGreatSkyIslandTurfInstanced.Run
→ FinalizeGreatSkyIslandGrass.Run → ImportGreatSkyIslandNativeTone.Run
→ ImportGreatSkyIslandNativeFog.Run → BakeGreatSkyIslandReflection.Run
→ FinalizeGreatSkyIslandPreview.Run → ValidateGreatSkyIsland.Run。
新增 RendererFeature/参数组件后先等待 Unity 编译完成；Tone/Fog feature 仅处理该预览
场景的 Game/SceneView 相机，不处理其它场景、Reflection 或 Preview 相机。
导入器通过 unity command script run 显式调用，文件可以位于 Assets 外。

macOS MeshCodec
本机工具：tools/runtime/meshcodec-macos/tests/mc_test。
原源码的 ARM/Clang 兼容修正保存在 work/great_sky_island/MeshCodec.macOS.patch。
CMake 配置额外使用 -DCMAKE_CXX_FLAGS='-include cstddef -include algorithm'。
工具源版本记录在 tools/SOURCES.json；Blender 使用本机 Steam 安装。
