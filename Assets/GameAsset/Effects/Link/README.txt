Link 攻击、移动特效与音效素材

Unity 中使用
  预制体：Assets/GameAsset/Effects/Link/Prefabs/Attack、Movement。
  纹理、粒子遮罩、材质、音效和元数据位于同一 Link 目录。
  将预制体实例化并激活即可在 Play 中播放；循环效果可调用 ParticleEffectPlayer.Play()/Stop()。
  Inspector 的粒子预览只显示画面，音效需要在 Play 中试听。
  当前提供可独立播放的素材，不自动改写玩家 Animator、技能图或网络事件。

范围
  86 组原版效果、267 个发射器记录（含包变体）、97 组纹理（数组保留全部层）、280 条完整音效。
  45 个 Unity 可播放预制体，其中43个配置了原始音效变体。
  Attack：普通/大师剑/强化大师剑刀光、蓄力旋斩、普通/暴击/石/木/金属命中、大师剑光、拔剑/收剑音效。
  Movement：沙/雪/草走跑与单次足步、起跳/原地起跳、普通/重落地、刹车、脚印。
  干燥土/石/木/金属普通足步的原始特效分支为空，所以对应 Walk/Run 预制体仅播放脚步声。
  Link 脚步来自 Mt_*_Pl_MoveSlow/MoveFast 等专用音效，不用 NPC 通用脚步冒充。

来源与适配
  Sources 保留原始压缩效果包、字典、VFXB、纹理、完整 BWAV 与相关音频bank。
  提取目录 output/Link/Effects/Metadata/Emitters 保存 V51 发射器参数、原始字节、动画曲线、纹理GUID及源偏移。
  原始数据保留源单位，不把未确认的粒子帧时钟或旧 ASB WeaponBlur 事件当成已验证的运行时序。
  原烟雾 RGB 含多通道着色信息；Textures/Original 保留原图，Textures/Masks 是白RGB+原遮罩的 Unity 适配图。
  预制体采用 Unity ParticleSystem、适配的 URP 着色器及原音效。尺寸、生命周期、发射率、颜色、形状和循环音频间隔为明确的 Unity 适配设置。
  没有把原版 NVN 专用着色器、粒子模型或全部运行分支逐项翻译；不声称与原版画面/混音一比一。
  Smoke02 的四个原始烟团在 Unity 中按2x2单元随机选择，避免一张粒子同时出现四团烟。
  WAV 保留源采样率与完整采样；Unity 导入为解压PCM、3D单声道，音量和随机变体仍可在预制体调整。

索引
  Catalog.json：效果、纹理、音频的原始路径、SHA和已知限制。
  UnityImportPlan.json：每个可播放预制体使用的原资源、音效和适配参数。
  Metadata/AttackMapping.json、MovementMapping.json：实际BAEV、ELink动作和地表分支。
  Metadata/MovementSoundMapping.json、SLinkSelectedUsers.json：脚步、起跳、落地和攻击声音选择数据。
  ExtractionAudit.json：提取数量和缺失检查。

重新生成
  tools/runtime/research-venv/bin/python scripts/asset_extraction/extract_link_effects.py
  tools/runtime/research-venv/bin/python scripts/asset_extraction/build_link_effect_plan.py
  普通四连击WBR轨迹与Animation BAEV的正式显式提取工具：
  tools/runtime/research-venv/bin/python scripts/asset_extraction/extract_link_sword_blur.py
  产物仍在output/Link/Effects/Metadata/SwordBlur，不自动触发Unity导入、Play或构建。
  work/research/ComboBlade20261109/extract_original_sword_blur.py保留为本次REA实际执行的研究副本；既有SourceManifest仍记录该次实际来源，未因工具正式化改写历史证据。
  Unity 菜单 Tools/Zelda/特效/导入 Link 特效与音效。
  离线发射器读取器位于 work/research/LinkEffects/FormatProbe/EmitterDump，基于 EffectLibrary V51 布局。
  只在显式执行时生成；进入 Play 或构建时不会自动重新提取或重建这些资源。

技能与移动接入（2026-11-08）
  LinkCueLibrary.asset 保存当前角色的本地资源；LinkPlayer.prefab 的 ActorCueView 配置武器、身体及左右脚挂点。
  Skill 面板支持特效/音效模块：资源 Key、开始/结束 Tick、循环和等待确认。共享 JSON 只保存键和时机，资源与随机变体仅在本地 View 播放。
  Hit 的命中特效/音效只由实际新增命中生成，等待权威确认；挥空不播放。物理查询返回受击形状表面的代表点和外法线，不是模型网格的精确刀刃入射点。
  权威命中保存查询帧的目标根局部点、局部法线及参考旋转。View 只平移对齐目标显示位置，朝向使用命中参考旋转，不会随受击转身翻到另一侧；出生后独立播放。
  2026-11-09普通四连击已改为原Player.wbr密采样轨迹与逐层CADP窗口，按实际动画相位和当前Spine_2矩阵摆放；强化大师剑使用True蓝色五层。原Animation BAEV的WeaponBlur窗口为S1/S2 0–5、S3 0–4、SF 8–15源帧，当前Cue整数窗口容纳elapsed−1采样偏移，再由原轨迹起止帧裁切。超过原结束帧不提交，不在收尾clamp复活；旧BladeBase/BladeTip历史仅作无原数据的fallback。原数据见Metadata/SwordBlur，证据与验证见work/research/ComboBlade20261109及work/validation/combo_blade_20261109。分开配置声画时抑制粒子内置声音，避免叠音。
  BAEV 源帧按 30 FPS 转 64 Tick 向上取整：攻击2/3及拔刀为0，攻击4为20，跑步攻击及收刀为5；攻击1的-1是哨兵，项目适配为0。
  第四击使用单独的 WhooshFinish 变体；当前M尺寸与刀光预设一致，不声称还原所有武器大小、材质和混音分支。
  MovementCueView 在同一 Walk 混合状态中按速度区间选择走跑脚步；原版 FloorContact 起点只是步点相位的适配初值，并非已验证的发声时机。
  当前无地面材质映射，默认石地脚步/落地；起跳借用已导入的 StoneLight 变体。不播放石地扬尘，其他地表资源在提供材质配置后再绑定。
  完整快照不补播旧声音；循环从当前技能窗口恢复，整个窗口已过去则不补播过期循环。
  Skill 时间轴在独立预览场景重采样最近剑刃轨迹，支持拖动、倒放与尾迹消退；不自动播放声音，不在当前场景留下特效对象。

普通命中效果重建（2026-11-08）
  HitSpark 由原 RctHit_Sword_Quick 的12个发射器与8张纹理重建；根粒子承接Back，11个子层保留冲击、闪光、尖峰、火花、碎屑等组成。原Light层遵循IsParticleDraw=0不绘制。
  OriginalImpact.shader 使用原纹理及RGBAHalf生命曲线贴图，保留双颜色、双透明度与HDR值；数量、寿命、XYZ缩放及曲线由原JSON读取，不再统一生成18个火花。
  菜单 Tools/Zelda/特效/重建普通剑命中 显式执行 LinkImpactEffectSetup.Build，保留现有HitSpark预制体GUID。全量导入也会调用它；进入Play或构建不重建资源。
  本节十二层命中特效仍含原NVN组合、形状枚举、随机范围与旧时钟/尺寸适配，不能据此宣称逐帧一比一；下节蓄力/旋斩已按后续原生证据独立校正。

人声播放
  人声资源位于角色Audio/Voice；当前配置攻击、终结攻击、轻/重受击、起身、布娃娃死亡及两种跳跃候选组。普通落地不播放受伤人声。
  人声通过资源库的Voice声道播放；同一角色的新发声替换旧人声，武器声和脚步声可叠加。跳跃与技能共用所属ActorCueView的播放器，不使用全局声道。
  原版Lip_U不在当前模型中，人声挂点通过角色预制体显式配置为Head。声音不随隐藏的模型层级停用；场景和角色释放会统一停止。

蓄力提示与旋斩补充
  SwordChargeLevel1/2/3：同一原始ChargeLvUp的Kira、Flare_horizon、Ring_Break三可见层；PointLight记录保留但不伪造普通方片或完整原光照路径。
  三级提示使用同一NSword_Charge_Lv1，AudioSource.pitch分别为1、1.05、1.12。
  SwordChargedSpin已改为真正Ply_RotationCut的WhiteRe/BlueRe；保留现有GUID，使用源RotationCut_Shape网格、顶点色、UV0/UV1、原始RGBA与已解码片元公式，不再引用投掷SwordRotate。
  旋斩源顶点程序的(x,y,z)到(x,z,-y)基变换已移植；单次提示的寿命、层延迟、尺寸/颜色/透明度曲线和Ring_Break帧表[0,2,3]保留。
  EAER按源连续角做年龄查表；EAC0按发射器原时间采样。后续REA确认普通Player粒子按30归一化步/秒推进，原始Life直接读取，默认单位比例为1；已删除人为0.25缩放。换轴后的尺寸和寿命缩放同步交换Y/Z，曲线保留原关键帧并钳制两端。
  旋斩试听暂选M尺寸ChargeFinish，S/M/L三个原录音均已导入；源Kaitengiri_1的Scale=2保留，高等级范围需技能按原分支配置。
  未确认蓄力开始、保持的独立粒子或材质驱动链；没有用剑身常亮或循环闪光冒充原版持续蓄力。
  推荐挂点：ChargeLvUp原为Weapon_R，局部Z=0.1源单位；Ply_RotationCut原为Spine_1，局部Y=0.3源单位。素材重建不自动修改技能或角色挂点；运行绑定由技能JSON、CueLibrary和ActorCueView挂点配置维护。
  来源索引：Metadata/ChargeMapping.json、Metadata/Charge/ChargeFindings.txt、ChargeEmitterAudit.json、ShaderCompatibility.json和GeometryValidation.json。
  Unity菜单Tools/Zelda/特效/重建蓄力与旋斩仅重建这4个预制体及其依赖；完整特效导入也调用该步骤。不会因Play或构建自动执行。
  原网格工具位于work/research/LinkEffects/ChargeGeometry/PrimitiveProbe，着色程序解码复用ImpactParity_20261108/ShaderProbe；正式提取脚本校验几何源SHA后保留到Metadata/Charge。


原版蓄力流程与空间复核（2026-11-08）
  Idle按下直接准备，早释按SwordCancel回普攻，AcceptInput开放后起计；64Tick/s常规门槛35/99/227。移动使用原5方向小步与上身4倍速混合，保留面朝与蓄力计时。
  旋斩按原RotateSource=1取骨位置和Model公共方向，Matrix=2不继承来源缩放；升级提示保持Weapon_R完整变换。各旋斩圈中心偏移均为Model方向的Y=0.3，事件2/3/4/4.5只改变形状尺寸。
  原生链及证据索引见Metadata/Charge/ChargeFlowParity.txt与ChargeNativeClosure.txt；原游戏实机未在本轮运行，未恢复的随机/光照及特殊装备分支仍有边界。
