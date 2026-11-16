大逃杀首版四道具原素材

RoastedMeat: Item_Roast_01，烤肉。
StaminaFood: Item_Roast_04，烤精力蘑菇；Item_Mushroom_A原包烧毁掉落表直接引用。
SmokeFruit: SmokeFruit -> Obj_ChemicalPlantSmoke_A_02。
BombFlower: BombFruit -> Obj_ChemicalPlantBomb_A_01。

四个FBX/Blender文件、原纹理/法线适配、原Actor/Model/TexToGo来源和SHA保存于本目录。
Bindings.json和SourceMetadata.json沿用ChampionWeapons结构。
FBXValidation.json只证明Blender重新导入的顶点/骨/材质/UV往返一致；不证明Unity显示或玩法验收。
不还原原生着色器；Unity采用中性PBR与源纹理的明确适配。
音效/特效在Cues独立处理，本模型提取不声称已完成。

显式执行 prepare_battle_royale_items.py，再以本机Blender --background --python-exit-code 1 --python export_battle_royale_items.py 重建。
Play和构建均不触发离线提取。
