Link 原版 Shader 移植与验证（2026-11-08）

本轮范围
  ChargeLvUp / Ply_RotationCut、普通剑 / 大师剑 / 强化大师剑刀光、当前 Link 的23份身体/服装/眼睛/头发材质。
  原始资源离线解析与 REA 反译码分开保留。REA capture 执行了程序译码和算式核验，不是原游戏实机渲染。
  Native/REA_Evidence.json 和 MainSnapshot.json 保留 main.elf 静态分析结果；该原生会话已关闭。

蓄力
  Charge/ 保留10个stage的源hash、恢复GLSL、uniform审计和640组片元算式检查。
  修复Kira/Flare的33点中心遮挡、Unity跨通道Center、源LOD量化与Flare锯齿alpha波形。
  波形类型转换由 Native/ParticleFluctuationFlags.c、ParticleFluctuationAlpha.c 的原生代码闭合。
  Root实际GPU读取Mesh/Billboard中心：原点平移和粒子局部位置叠加后为(15,5,-5)。
  30源步/秒、长度单位1沿用已有ChargeNativeClosure原生链，不影响64Tick/s共享模拟。

刀光
  Blade/ 保留7种可见层、8张原RGBA、shader索引与84组数学夹具。
  普通剑1层、未强化大师剑1层白光(0.4缩放)、强化大师剑5层；恢复蓝色亮层、边线及场景折射输入。
  RibbonTrail/CuePlayer把同一武器历史网格交给全部可见材质，避免仅使用首层。

人物
  Character/ 保留23材质的46组GBuffer/material静态变体映射、332个译码/元数据文件与数学核对。
  源采样器决定法线、Spm、眼部阴影、纹身、辅助着色和发光绑定；原TXTG格式决定40张贴图的颜色空间。
  .35/8用于原PCF阴影可见度重映射；连续NdotL、Unity SH、阴影图和直射强度归一属于明确的平台适配。
  _BaseMap/_BumpMap和原材质GUID保留，_BaseColor/_EmissionMap/_EmissionColor继续支持客户端HitFlash。

Unity使用
  Tools/Zelda/特效/重建原始刀光材质：LinkBladeEffectSetup.Build。
  Tools/Zelda/特效/重建蓄力与旋斩：LinkChargeEffectSetup.Build。
  全量特效导入依次重建Impact、Charge、Blade；进入Play和构建不会自动重建。
  Tools/Zelda/角色/应用 Link 原版材质：LinkCharacterMaterialSetup.Build；优先output原始计划，缺省使用项目Metadata计划。
  安卓与PC的URP资产启用depth/opaque纹理；opaque使用完整分辨率，供中心遮挡、软交叠和折射取样。

验证记录
  work/validation/shader_parity 保存Unity导入结果、材质GUID与绑定检查、前后对照、刀光与遮挡渲染。
  Charge/CenterGpuResult.json 是GPU坐标探针；shader_parity/ChargeVerify.json 是按当前资产生命周期采样的回归。
  Before/After截图为同一隔离Unity灯光下的移植前后对照，不是原游戏对照图。

仍然明确的边界
  原游戏的运行时Env/SceneMaterial/每Actor辐照度缓冲、原历史网格算法、所有随机分支和完整合成管线尚未重放。
  当前片元公式核验不等于全帧逐像素一致；Unity生成mip也不同于原预烘焙mip。
  没有在本轮运行原版游戏或安卓设备，不能将本轮结果宣称为已验证的一比一。
