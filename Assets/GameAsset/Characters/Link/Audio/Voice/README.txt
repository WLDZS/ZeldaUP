Link 原版人声素材

内容
  Player_Voice.bars.zs 的337份人声，以及PlayerVoice使用的3份口哨，共340条完整WAV。
  包含攻击、跳跃、受伤、死亡、喘息、环境状态及演出人声；明确的动作对应关系见Metadata/VoiceMapping.json与VoiceFindings.txt。
  只按原始PV编号和变体保存，不根据文件名臆测具体动作。不是每份原始录音都能在当前动作数据中确认用途。
  PV319_00是原包中的立体声录音，未被所核对的Player SLink引用，仍完整保留。
  NPC对玩家喊话的NV_<locale>_*音频不属于Link人声，此处不混入。

Unity中使用
  目录：Assets/GameAsset/Characters/Link/Audio/Voice，按原始PV系列分组，口哨在Whistle。
  选择WAV可在Inspector试听。保留原始48000Hz采样率、声道和完整采样，导入为解压PCM。
  对照VoiceFindings.txt选取动作人声，把WAV拖入现有LinkCueLibrary中对应CueBinding的AudioClips。
  技能通过已有音效模块的Key与Tick触发；由CuePlayer在客户端播放，不新增共享Actor组件。
  此次导入只补充素材和来源索引，不自动改写当前技能、移动提示或网络数据。
  Catalog中的groups保存原始入口及候选录音；原版权重、条件切换、静音分支与混音信息在VoiceMapping中，不把候选列表当作原版完整随机规则。

来源与完整性
  337份人声音源优先取255个完整Stream，剩余82个取完整内嵌BWAV；原始包的缓存前缀不冒充完整录音。
  Sources保留原始压缩包与所用完整BWAV；Catalog保存SHA256、样本数、时长和源偏移。
  Metadata/VoiceSourceAudit.json保存音源审计；Metadata/VoiceMapping.json保存SLink调用树、原始条件和BAEV语义证据。
  ExtractionAudit.json保存提取数量及缺失情况。

重新提取与导入
  tools/runtime/research-venv/bin/python scripts/asset_extraction/extract_link_voice.py
  Unity菜单：Tools/Zelda/音频/导入 Link 人声。
  仅显式执行时提取或导入，进入Play或构建不会自动生成。
