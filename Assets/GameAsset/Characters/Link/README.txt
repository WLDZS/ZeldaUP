林克资源

  Models/Link.fbx             唯一的人物模型与共享骨骼，Generic Rig。
  Prefabs/Link.prefab         唯一的外观预制体，默认待机，引用统一动画控制器。
  Animations/Clips/          7 段既有动作：Idle、Walk、Run、走路左右转弯、跑步左右转弯。
    Sprint/                 5 段新增：冲刺、左右转弯、左右脚刹停。
    Jump/                   11 段新增：起跳、跑跳、空中、落地及落地接跑。
    Crouch/                 7 段新增：蹲下、蹲待机、蹲行、起身。
  Animations/Controller/     Link_Locomotion.controller 与速度、转向混合树。
  Materials/、Textures/      共享材质与贴图。
  Metadata/                 模型统计、原始材质信息、贴图映射与导入验证。
  编辑器脚本                 Assets/Scripts/Editor/Link/，模型和动画导入工具。
                            共用 LinkAssetPaths 中的路径。

这些动作都驱动同一份骨骼，不需要为每个动作放一个人物。
动画窗口中的 FBX 人形图标来自 Unity 的模型导入器：此前的动画 FBX 仅含骨骼
和动画，没有人物网格。现已移出 Assets；Idle/Walk/Run 的单动作预览预制体和
单独控制器也已移除。当前共 30 个 .anim；既有控制器继续使用原先的 7 段动作。
新增片段是素材库，尚未将冲刺、跳跃和蹲行玩法接入步行测试场景。

可移动的角色使用 Assets/WalkTest/Prefabs/Link_Player.prefab。
它在本预制体外添加移动脚本、碰撞胶囊和相机目标，继续引用同一份模型。
测试场景：Assets/WalkTest/Scenes/LinkWalkTest.unity。

全部动作保持 60 Hz 采样、现有动作时长及转弯倾斜。
一次性起跳、落地、蹲起和刹停动作不循环，循环标志按原始 FSKA 记录。
新增动作的原地版本仅去除 Root 水平轨迹，保留垂直运动；冲刺转弯另去除根轨迹旋转。
沿用 30 源帧/秒转换时间基准，不能把导出时长视为原版运行时实测。
模型使用 24 个身体/服装等子网格，这些是同一个人物的组成部分。

源文件在本工作区 output/Link/Animations/（位于 Unity 工程外），包括 FBX、
Blender 工程、采样来源与验证记录；Turning/ 内为转弯动作的原始和原地版本。
Additional/ 内为本次 23 段新动作及一份共享模型的多 Action Blender 工程。
既有 7 段动作重新导入可执行 Tools > Link > Reimport animation clips from source folder。
新增素材导入由 Assets/Scripts/Editor/AssetExtraction/AdditionalCharacterAssets.cs 处理，
工作区计划为 work/asset-expansion/ImportPlan.json；验证报告见 output/AssetExpansionValidation.json。
工具临时导入源 FBX、更新现有 .anim 后清理临时文件，不生成单动作人物预制体。
仅使用当前模型与动画不需要这些源文件；导入其他 URP 工程可使用
output/Link/Link_URP.unitypackage。
