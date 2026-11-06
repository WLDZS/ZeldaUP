大师之剑模型素材

Prefabs/MasterSwordIntact.prefab：完整、未损坏的大师之剑（Weapon_Sword_070）。
Prefabs/MasterSwordIntensify.prefab：当前原版 Weapon_Sword_070 Actor 的 ModelInfo 所引用版本（Weapon_Sword_070_Intensify）。
Prefabs/MasterSwordSheath.prefab：独立剑鞘（Weapon_Sheath_070）。
Prefabs/MasterSwordBroken.prefab：真正残缺、受损的大师之剑（Weapon_Sword_070_Broken）。
完整/残缺两种外观请分别使用 Intact 和 Broken；Intensify 是额外保留的原版模型/材质变体，并不是残缺版。

模型、材质与贴图均可独立使用；没有添加 Unity Collider/Rigidbody 或攻击脚本。
完整剑已在 Link 四段普攻的开始、中点、结束共12个姿态验证握持。
使用当前导入资源：把完整剑挂在动画后的 Weapon_R 骨骼下，局部位置(0,0,0)、局部旋转(0,0,0)、局部缩放(1,1,1)。
不需要再做90度轴校正；FBX到Unity的导入已经处理了坐标轴。
不要挂在角色根下的 Weapon_Root；Wrist_R 也不包含攻击片段对 Weapon_R 的握持修正。
精确坐标和误差记录见 Metadata/Attachment.json。
残缺剑也已验证 Attack01 的三个时点，挂接方式相同；详见 Metadata/AttachmentBroken.json。
剑鞘的原版背部挂点尚未确认，本次作为独立资产保留，不猜测背部偏移。

材质范围
已适配 URP/Lit 的基础颜色与剑身法线，保留原始材质参数和源贴图；清单见 Metadata/SourceMetadata.json。
另有由BC5 RG重建Z通道的Unity法线图。
金属度0、平滑度0.25是当前静态显示的适配值，不是已还原的原版材质参数。
原版SPM通道、强化发光、余料建造、滚动发光纹理等Shader行为尚未复刻，源数据已保留。
剑鞘原法线使用UV1；URP/Lit默认UV0，所以没有错误绑定该法线，源图仍保留用于后续材质还原。
模型蒙皮骨骼、顶点法线、UV、比例和握把原点保持源资源约定。

产物与复现
Unity目录：Assets/GameAsset/Weapons/MasterSword/。
原始和中间产物：工作区 output/MasterSword/、work/master_sword/。
prepare_master_sword.py 解码模型和贴图；export_master_sword.py 在Blender中导出。
scripts/asset_extraction/ImportMasterSword.cs 显式通过Unity脚本运行器导入，不在Play或构建时自动运行。
Unity导入后的模型名 Intact/Intensify 对应外部 MasterSwordOriginal.fbx / MasterSword.fbx。
Broken 对应 MasterSwordBroken.fbx；原始残刃完整保留，不用缩短完整剑或隐藏网格模拟断剑。
RunBroken 只导入新残缺版及必要贴图，保留既有模型、材质和预制体。
这次没有修改玩家默认装备、Animator Controller、攻击逻辑或网络协议。
