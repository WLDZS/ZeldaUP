拾取音效素材

来源：原版 SLink2 v0x21 与完整 Stream BWAV。

Unity 目录：Assets/GameAsset/Audio/Pickup

UI 事件（录音与原音量，不含原游戏混音总线的最终效果）：
- UI_GlobalSound.PickUp_Default：SYS_ItemGet_Common；Volume=0.15。
- UI_GlobalSound.PickUp_KeySmall：SYS_ItemGet_Common；Volume=0.15。
- UI_GlobalSound.PickUp_Weapon：SYS_ItemGet_Common；Volume=0.15。
- UI_GlobalSound.PickUp_Rupee：SE_S_GET_RUPEE_GREEN；Volume=0.3。
- UI_GlobalSound.PickUp_MinusRupee：MinusRupee_PickUp_00；Volume=1。
- UI_GlobalSound.PickUp_Ore：Ore_Pickup_00；Volume=0.8。
- UI_GlobalSound.PickUp_Energy_Material：Energy_Material_PickUp_00；Volume=0.3。
- Player.Get：Pl_Get00, Pl_Get01, Pl_Get02；Volume=1。

Player.Get 的三条录音是同一动作事件的变体，不是三个拾取种类。
原 AS[0]/AS[1].Get 在源帧3声明 Get，AS[1].ItemEquipBoth 在源帧0声明；未观察实际运行的组合和变体选择。
当前近战拾取可参考 UI_GlobalSound.PickUp_Weapon → SYS_ItemGet_Common（原 Volume=.15）。
本次只导入素材，没有接入拾取后自动播放。

重建：tools/runtime/research-venv/bin/python scripts/asset_extraction/extract_pickup_audio.py
导入：Unity Pipeline script run，文件 scripts/asset_extraction/ImportPickupAudio.cs，入口 ImportPickupAudio.Run。
显式执行才重建；进入 Play 或构建不自动提取/导入。

Eight recordings: five UI clips and three Player.Get variants; Default, KeySmall and Weapon share SYS_ItemGet_Common.
Original SLink parameters, container type and action-trigger declarations are retained; native branch evaluation and mixed in-game loudness were not runtime observed.
Player.Get source-frame declarations are not simulation ticks. No 60/64 conversion or playback timing is applied by this extraction.
Only complete source Stream BWAV is decoded. PCM samples, sample rate and channels are preserved without normalization or trimming.
AudioClips and metadata only: no pickup gameplay, input, simulation or automatic playback binding is changed.
