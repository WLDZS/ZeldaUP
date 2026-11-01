定点胶囊角色控制器与 BoxCollider

当前范围
  所有碰撞计算使用 Fix64/FixVector3，不依赖 Unity Physics、浮点数或本机时钟。
  胶囊沿世界 Y 轴，Height 包含两端半球；Box 支持固定旋转（OBB）。
  支持完整胶囊扫掠、侧面滑动、多接触面约束、顶头、解重叠、贴地、限高台阶与坡度限制。
  首版角色只查询所在世界中启用的静态 Box；尚无胶囊互撞、动态刚体、推箱子、移动平台或触发器事件。

Actor 装配与运行
  地面、墙体：TransformComp + BoxColliderComp。
  角色：TransformComp + CapsuleColliderComp + CharacterControllerComp。
  使用玩家输入时另外装配 PlayerComp、InputStateComp、PlayerMoveComp。
  Actor 经现有 ActorMgr/BaseProcMgr 创建；控制器需要有效的 SimulationWorld。
  Actor 初始化前世界和 ConfigKey 已设置；ActorMgr 装配前调用 ActorConfig.ValidatePhysics 检查物理参数与组合，控制器 Init 检查世界归属，PostInit 直接缓存组件。
  同一 Actor 不同时装配静态 Box 和角色控制器。
  在逻辑帧中调用 controller.Move(displacement)，参数为本帧位移，不是速度。
  Move 立即写回逻辑 Transform，LastMove 返回实际位移、解重叠修正、碰撞方向、地面法线和支撑 Actor 编号。
  控制器本身不施加重力；PlayerMoveComp 在装配控制器时处理重力与最大下落速度，并通过 Move 更新位置。
  当前 Player.json 已装配胶囊和角色控制器；没有控制器的配置仍保留平面移动分支。
  所有调用仍由现有 64 Tick/s 调度驱动；没有新增时钟或另一套 Actor 生命周期。

配置与快照
  CompConfig 保存 BoxCollider、CapsuleCollider、CharacterController 配置字段。
  配置保存 Q32.32 RawValue；Box 层为 0–31，控制器 CollisionMask 按位过滤，-1 的无符号值表示全部层。
  胶囊默认半径 0.3 米、总高 2 米、中心相对 Actor 根点向上 1 米。
  控制器默认接触余量 0.02 米、台阶 0.25 米、坡度 45 度、贴地距离 0.08 米。
  坡度在 JSON 中保存余弦；只有 Unity 编辑边界把角度转换为定点参数，模拟中不计算浮点三角函数。
  物理组件位于 Components/Physics，命名统一使用 Comp 后缀；实现 IStateComp，尺寸、过滤、控制器参数和持续接地结果进入 Simulation/Snapshots 的 ActorSnapshot/状态哈希。
  恢复后直接查询世界当前 Actor 的组件，不保留过期的碰撞体引用或第二份权威位置。
  临时查询、绘制颜色和 Unity 显示位置不进入模拟状态。
  尺寸变化可能需要下一次 Move 做解重叠；过窄空间中无法解开时 LastMove.IterationLimit=true，停止剩余运动。

查询实现与确定性
  AABB 只作路径候选粗筛；精确计算在线段与 OBB 的距离上完成，不把胶囊替换成膨胀盒或少量球采样。
  线段/盒距离按面边界分段，求每段距离平方的最小值。
  Sweep 使用保守推进寻找接触；同距离命中按 ActorId 取舍，等深穿透采用固定轴顺序。
  Query 最多 40 次、角色滑动和解重叠最多 8 次；达到上限保留已确认的安全位置。
  计算容差为 0.00001 米，与 Fix64.Epsilon 分开；接触余量至少为容差的四倍。
  仍遵守 Fix64 的溢出规则；定点数的全部表示范围不代表距离平方等中间运算都能覆盖该范围。
  首版逐次读取按 ActorId 排列的 Box；尚未加入空间树或并行求解。

Unity 预览与调参
  菜单 Tools > Zelda > 物理 > 打开物理测试场景，打开 Assets/Scenes/PhysicsPreview.unity。
  场景包含胶囊、地面、墙、0.2 米/0.6 米台阶和 25 度斜坡；WASD 移动，Shift 跑步，R 回到起点。
  选中场景中的角色或 Box，在 PhysicsPreview Inspector 中修改参数；配置窗口、Inspector 提交、预览热更新与工厂装配复用 ActorConfig.ValidatePhysics，非法组合不提交。
  Scene 中开启 Gizmos，可拖动中心、Box 边框/旋转、胶囊半径和顶部高度手柄；编辑支持 Undo。
  Actor 配置窗口也支持新增三个物理组件，参数区的“在场景中预览此 Actor”创建配置草稿的预览对象。
  编辑模式读取配置绘制；Play 中通过物理组件的 OnDraw(draw) 读取实际状态。
  Unity 的 Assets/csc.rsp 统一定义 ZELDA_CLIENT，对客户端工程的编辑器和各平台 Player 编译生效。
  IPhysicsDebugDraw、IPhysicsDebugDrawable 及组件 OnDraw 方法均由 #if ZELDA_CLIENT 包裹。
  .NET 服务器不定义 ZELDA_CLIENT；两端保留相同共享源码，服务器编译结果不包含绘制类型或方法。
  绘制接口只使用定点几何；PhysicsGizmos 后端位于 Runtime/Physics，不引入共享层对 UnityEngine 的依赖。
  Runtime/Physics/PhysicsGizmos.cs 是 Unity 绘制适配器，只把定点几何转换为 Gizmos，不把显示结果反馈给模拟。
  测试场景中的运行时调参在下一个逻辑帧应用；参数改动不会隐式读取角色的浮点显示位置。
  Play 模式结束后临时参数随场景实例回退；要保留改动需明确点击“保存 Unity 配置 JSON”。
  保存只修改所选 Unity JSON；供联机使用前，仍按项目约定同步到 LockstepServer/Configs 对应路径。
  联机实例的 Inspector 只读，尚未实现服务器确认的在线参数修改命令。
  预览使用物体的世界位置作为 Actor 初始位置，胶囊中心/Box 旋转与尺寸由物理配置维护；不使用物体缩放驱动碰撞。
  Runtime/Physics/PreviewSession.cs 是独立场景的离线适配器，仍调用 RootProc、SimulationWorld 和 BaseProcMgr，不可与现有联机模拟同时启用。

正式沙盒场景
  Assets/GameAsset/Scenes/sandBox001.unity 的 17 处地面、墙、边界、台阶、障碍与斜坡已添加 PhysicsPreview 作为碰撞编辑入口。
  LinkPlayer.prefab 增加同一预览组件，指向 Actors/Player.json；胶囊半径 0.3 米、总高 1.8 米、中心 Y=0.9 米，保留原有位置与动画表现。
  菜单 Tools > Zelda > 物理 > 导出当前场景碰撞，将盒子按稳定层级顺序导出为 Assets/Resources/Configs/Worlds/<场景名>.json，并同步到 LockstepServer/Configs/Worlds。
  已加载且已导出过的场景在进入 Play/构建、生成 ConfigCatalog 前自动更新碰撞 JSON；测试场景不会被隐式导出。
  地图盒子在导出时转换为世界坐标定点数据。斜坡使用贴合坡面的旋转薄盒，不把斜坡外接 AABB 作为阻挡。
  服务端默认加载 Worlds/sandBox001.json，也可通过 scene 相对路径选择地图；房间启动时用 Actors/SceneBox.json 和导出状态创建普通 Actor。
  场景 Actor 统一经 BaseProcMgr 分配编号，并进入已有世界快照；客户端恢复服务器快照，不从 Unity 场景重复创建逻辑盒子。
  联机 Play 中配置只读；编辑或导出后需重启服务器加载新配置。公网运行还需更新服务器程序及完整 Configs 目录。

生成产物
  测试场景及材质由 Editor/Physics/PhysicsPreviewBuilder.cs 通过 Unity Editor API 创建；已存在时直接打开，保留后续编辑。
  场景：Assets/Scenes/PhysicsPreview.unity。
  材质：Assets/GameAsset/PhysicsPreview/*.mat。
  示例配置：Assets/Resources/Configs/Actors/PhysicsCharacter.json、PhysicsBox.json；服务器保存相同 JSON。
  原有进入 Play/构建前的 ConfigCatalog、PrefabCatalog 生成流程会把这些配置纳入清单；PrefabKey/GUID 机制保持现有约定。

验证
  工作区根目录：dotnet run --project tests/ActorFactory.Tests/ActorFactory.Tests.csproj --no-restore。
  同一 PhysicsChecks.cs 通过 Unity script run 的 PhysicsChecks.Run 入口验证客户端实现。
  scripts/validation/PhysicsEditorChecks.cs 提供编辑模式准备/Undo、Play 中 64 Tick/调参边界，以及原编辑器状态恢复检查。
  scripts/validation/check_lockstep.py 验证现有 64 Tick/s 帧同步链路。
