using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>角色共享动画配置；动作直接引用片段与混合配方，Controller 只保留移动与持武器姿态。</summary>
[CreateAssetMenu(menuName = "Zelda/角色动画配置", fileName = "CharacterAnimSet")]
public sealed class CharacterAnimSet : ScriptableObject
{
    [Serializable]
    public struct ClipBinding
    {
        [InspectorName("原始片段")]
        public AnimationClip Original;
        [InspectorName("替换片段"), Tooltip("为空时使用控制器原片段。")]
        public AnimationClip Replacement;
    }

    [Serializable]
    public struct SkillLayerWeight
    {
        public string Layer;
        [Range(0f, 1f)] public float Weight;
    }

    [Serializable]
    public struct MotionRecipe
    {
        public MotionNode[] Nodes;
        public bool HasMotion => Nodes != null && Nodes.Length > 0;
    }

    [Serializable]
    public struct MotionNode
    {
        public AnimationClip Clip;
        public string BlendParameter;
        public MotionChild[] Children;
    }

    [Serializable]
    public struct MotionChild
    {
        public int Node;
        public float Threshold;
    }

    [Serializable]
    public struct SkillAnimationBinding
    {
        [InspectorName("技能动画 Key")]
        public string Key;
        [InspectorName("动作片段"), Tooltip("由 AnimationKey 直接选择；如需替换，请修改上方动画槽位。")]
        public AnimationClip Clip;
        [Min(0), InspectorName("动作输出层")]
        public int Layer;
        [InspectorName("预览武器类型"), Tooltip("用于编辑器按同一武器层限制采样，运行时仍读取角色装备。")]
        public Zelda.Simulation.Configs.WeaponKind WeaponKind;
        [Range(0f, 1f), InspectorName("片段结束进度"), Tooltip("0 使用完整片段；其他值按此比例截取末尾。")]
        public float ClipEndNormalized;
        [Min(0f), InspectorName("进入混合时间 (s)"), Tooltip("进入该技能状态时使用；零为直接切换。回滚定位仍直接恢复相位。")]
        public float EntryBlendTime;
        [Min(0f), Tooltip("0沿用进入混合；用于移动变体独立的原始淡入窗口。")]
        public float MovingEntryBlendTime;
        [InspectorName("退出时保留上身动作"), Tooltip("退出全身动作时，将当前片段相位交给退出上身层完成过渡。")]
        public bool ExitUpperBody;
        [Min(0), InspectorName("退出时上身输出层"), Tooltip("与退出时保留上身动作配对；未启用时保持0。")]
        public int ExitUpperLayer;
        [Tooltip("可选：上身技能覆盖指定层的默认技能权重；未列出的层保持默认值。")]
        public SkillLayerWeight[] LayerWeights;
        [InspectorName("循环播放"), Tooltip("按共享动画模块的循环相位播放，结束进度决定片段采样范围。")]
        public bool Loop;
        [InspectorName("移动时混合配方"), Tooltip("为空时沿用动作片段；节点0为根，只使用一维线性混合。")]
        public MotionRecipe MovingMotion;
        [Min(0), InspectorName("移动时控制器层")]
        public int MovingLayer;
        [Min(0f), InspectorName("移动循环次数"), Tooltip("0沿用原相位；大于0时循环播放，并将技能相位乘此次数。")]
        public float MovingLoopCycles;
        [Range(0f, 1f), InspectorName("移动输入阈值"), Tooltip("0沿用原移动判定；大于0时按模拟输入幅度与移动模块历史判定。")]
        public float MovingInputThreshold;
        [InspectorName("移动后停步配方"), Tooltip("可选：移动模块已经响应输入后，停步改用此动作，不重播起始动作。")]
        public MotionRecipe AfterMovingMotion;
        [Min(0f), InspectorName("停步循环次数")]
        public float AfterMovingLoopCycles;
    }

    [Serializable]
    public struct WeaponLayerWeight
    {
        [InspectorName("控制器层名称")]
        public string Layer;
        public AvatarMask Mask;
        public bool Additive;
        [Min(0)] public int MotionLayer;
        [Range(0f, 1f), InspectorName("持武器权重")]
        public float HoldWeight;
        [Range(0f, 1f), InspectorName("技能权重")]
        public float SkillWeight;
        [InspectorName("适用武器类型"), Tooltip("为空时用于全部武器类型；可让额外肢体层只参与指定类型的姿态。")]
        public Zelda.Simulation.Configs.WeaponKind[] Kinds;
    }

    [InspectorName("基础动画控制器")]
    [Tooltip("只保存移动与持武器姿态的状态、混合树和分层；技能动作直接引用下方片段与混合配方。")]
    public RuntimeAnimatorController BaseController;

    [InspectorName("动画片段")]
    public ClipBinding[] Clips = Array.Empty<ClipBinding>();

    [InspectorName("技能动画")]
    [Tooltip("技能逻辑中的 AnimationKey 直接对应片段与可选混合配方，不创建 Animator 动作状态。")]
    public SkillAnimationBinding[] SkillAnimations = Array.Empty<SkillAnimationBinding>();

    [Header("动作结束恢复状态")]
    [InspectorName("地面待机状态完整路径")]
    public string IdleState = "";
    [InspectorName("地面移动状态完整路径")]
    public string MovingState = "";
    [InspectorName("空中上升状态完整路径")]
    public string RisingState = "";
    [InspectorName("空中下落状态完整路径")]
    public string FallingState = "";

    // 提取的 FadeFrame/FadeIn 数据在 Unity 中的映射，不代表原版唯一的淡出秒数。
    [Header("技能与武器姿态")]
    [InspectorName("武器主层"), Tooltip("为空时不使用武器姿态叠加。")]
    public string WeaponLayer = "";
    [InspectorName("空姿态状态完整路径")]
    public string WeaponEmptyState = "";
    [InspectorName("持武器待机状态完整路径")]
    public string WeaponIdleState = "";
    [InspectorName("持武器移动状态完整路径")]
    public string WeaponMovingState = "";
    [InspectorName("武器叠加层权重")]
    public WeaponLayerWeight[] WeaponLayerWeights = Array.Empty<WeaponLayerWeight>();
    [Min(0f), InspectorName("技能退出混合时间 (s)")]
    public float SkillExitBlendTime = 4f / 30f;
    [Min(0f), InspectorName("持武器待机混合时间 (s)")]
    public float WeaponWaitBlendTime = 8f / 30f;
    [Min(0f), InspectorName("持武器移动混合时间 (s)")]
    public float WeaponMoveBlendTime = 3f / 30f;

    [Header("材料投掷表现（项目适配）")]
    [Tooltip("由材料动作生成入口接入方向步态；上身俯仰读取共享投掷方向和离线烘焙支点。")]
    public bool ThrowAimEnabled;
    [InspectorName("投掷俯仰上身骨骼")]
    public string ThrowAimBone = "Spine_1";
    [Min(0f), InspectorName("投掷方向步态混合时间 (s)")]
    public float ThrowMoveBlendTime = .1f;
    [Min(0f), InspectorName("投掷瞄准收回时间 (s)")]
    public float ThrowAimRecoverTime = .2f;

    [Header("动画参考速度")]
    [Min(0.01f), InspectorName("行走动画参考速度 (m/s)")]
    [Tooltip("行走动作以 1 倍速播放时对应的移动速度，用于匹配步幅。")]
    public float WalkReferenceSpeed = 1.7500533f;
    [Min(0.01f), InspectorName("跑步动画参考速度 (m/s)")]
    public float RunReferenceSpeed = 3.7037009f;
    [Min(0.01f), InspectorName("最低播放倍率")]
    public float MinimumPlaybackRate = 0.08f;
    [Min(0.01f), InspectorName("最高播放倍率")]
    public float MaximumPlaybackRate = 2.5f;

    [Header("起步与停止")]
    [Min(0f), InspectorName("起步速度阈值 (m/s)")]
    public float StartMovingSpeed = 0.02f;
    [Min(0f), InspectorName("停止速度阈值 (m/s)")]
    [Tooltip("不大于起步阈值，避免极低速度下反复切换待机。")]
    public float StopMovingSpeed = 0.01f;

    [Header("模型朝向与转弯")]
    [Min(0f), InspectorName("朝向平滑时间 (s)")]
    public float FacingSmoothTime = 0.1f;
    [Min(1f), InspectorName("最大转向速度 (度/s)")]
    public float MaximumTurnSpeed = 1080f;
    [Range(1f, 180f), InspectorName("完全混入转弯动作的角度")]
    public float FullTurnAngle = 90f;
    [Range(0f, 45f), InspectorName("转弯角度死区")]
    public float TurnDeadZone = 1f;
    [Min(0f), InspectorName("转弯动画平滑时间 (s)")]
    public float TurnDampingTime = 0.05f;

    /// <summary>供编辑器显示配置错误，运行时直接使用已配置的资源。</summary>
    public void Validate()
    {
        if (BaseController == null || BaseController is AnimatorOverrideController)
            throw new InvalidOperationException($"动画配置 {name} 需要基础 Animator Controller，不能引用 Override Controller。");
        if (string.IsNullOrWhiteSpace(IdleState) || string.IsNullOrWhiteSpace(MovingState)
            || string.IsNullOrWhiteSpace(RisingState) || string.IsNullOrWhiteSpace(FallingState))
            throw new InvalidOperationException($"动画配置 {name} 需要完整的地面待机、移动和空中上升、下落恢复状态。");
        if (ThrowAimEnabled && (string.IsNullOrWhiteSpace(ThrowAimBone) || !NonNegative(ThrowMoveBlendTime)
            || !NonNegative(ThrowAimRecoverTime)))
            throw new InvalidOperationException($"动画配置 {name} 的投掷上身骨骼或步态混合时间无效。");

        var referencedClips = GetReferencedClips();
        var configured = new HashSet<AnimationClip>();
        if (referencedClips.Count == 0 || Clips == null)
            throw new InvalidOperationException($"动画配置 {name} 没有有效动画槽位，请同步控制器片段。");
        foreach (ClipBinding binding in Clips)
        {
            if (binding.Original == null || !referencedClips.Contains(binding.Original)
                || !configured.Add(binding.Original))
                throw new InvalidOperationException($"动画配置 {name} 存在空、重复或未被引用的槽位，请同步动画槽位。");
            AnimationClip clip = binding.Replacement != null ? binding.Replacement : binding.Original;
            if (clip.legacy)
                throw new InvalidOperationException($"动画片段 {clip.name} 是 Legacy 动画，不能用于 Animator。");
        }
        if (configured.Count != referencedClips.Count)
            throw new InvalidOperationException($"动画配置 {name} 缺少被引用的片段槽位，请同步动画槽位。");

        var skillKeys = new HashSet<string>(StringComparer.Ordinal);
        foreach (SkillAnimationBinding binding in SkillAnimations ?? Array.Empty<SkillAnimationBinding>())
        {
            if (string.IsNullOrWhiteSpace(binding.Key)
                || binding.Clip == null || !skillKeys.Add(binding.Key)
                || binding.Layer < 0 || binding.ClipEndNormalized < 0f || float.IsNaN(binding.ClipEndNormalized)
                || float.IsInfinity(binding.ClipEndNormalized) || binding.ClipEndNormalized > 1f
                || !NonNegative(binding.EntryBlendTime) || !NonNegative(binding.MovingEntryBlendTime) || !NonNegative(binding.MovingLoopCycles)
                || !UnitWeight(binding.MovingInputThreshold) || !NonNegative(binding.AfterMovingLoopCycles))
                throw new InvalidOperationException($"动画配置 {name} 的技能动画 Key、片段、控制器层或结束进度无效。");

            if (binding.MovingMotion.HasMotion && binding.MovingLayer < 0)
                throw new InvalidOperationException($"动画配置 {name} 的移动技能状态或层无效。");
            ValidateMotion(binding.MovingMotion, binding.Key);
            ValidateMotion(binding.AfterMovingMotion, binding.Key);
            if (!binding.ExitUpperBody ? binding.ExitUpperLayer != 0
                : binding.ExitUpperLayer <= 0 || binding.Layer != 0)
                throw new InvalidOperationException($"动画配置 {name} 的退出上身状态与层必须配对，且源技能必须在基础层。");
            if (binding.Loop && ResolveClip(binding.Clip).length <= 0f)
                throw new InvalidOperationException($"动画配置 {name} 的循环技能片段长度必须大于零。");
        }

        var weaponLayers = new HashSet<string>(StringComparer.Ordinal);
        foreach (WeaponLayerWeight layer in WeaponLayerWeights ?? Array.Empty<WeaponLayerWeight>())
        {
            if (string.IsNullOrWhiteSpace(layer.Layer) || !weaponLayers.Add(layer.Layer) || layer.Mask == null || layer.MotionLayer < 0
                || !UnitWeight(layer.HoldWeight) || !UnitWeight(layer.SkillWeight))
                throw new InvalidOperationException($"动画配置 {name} 的武器层名称或权重无效。");
            foreach (var kind in layer.Kinds ?? Array.Empty<Zelda.Simulation.Configs.WeaponKind>())
                if (!Enum.IsDefined(typeof(Zelda.Simulation.Configs.WeaponKind), kind))
                    throw new InvalidOperationException($"动画配置 {name} 的武器层类型无效。");
        }
        if (!string.IsNullOrEmpty(WeaponLayer))
        {
            if (string.IsNullOrWhiteSpace(WeaponLayer) || !weaponLayers.Contains(WeaponLayer)
                || string.IsNullOrWhiteSpace(WeaponEmptyState) || string.IsNullOrWhiteSpace(WeaponIdleState)
                || string.IsNullOrWhiteSpace(WeaponMovingState))
                throw new InvalidOperationException($"动画配置 {name} 的武器主层或状态不完整。");
        }
        else if (weaponLayers.Count != 0)
            throw new InvalidOperationException($"动画配置 {name} 未指定武器主层。");
        foreach (var binding in SkillAnimations ?? Array.Empty<SkillAnimationBinding>())
        {
            var layers = new HashSet<string>(StringComparer.Ordinal);
            foreach (var weight in binding.LayerWeights ?? Array.Empty<SkillLayerWeight>())
                if (!weaponLayers.Contains(weight.Layer) || !layers.Add(weight.Layer) || !UnitWeight(weight.Weight))
                    throw new InvalidOperationException($"动画配置 {name} 的技能层权重覆盖无效：{binding.Key}。");
        }

        if (!Positive(WalkReferenceSpeed) || !Positive(RunReferenceSpeed)
            || !Positive(MinimumPlaybackRate) || !Positive(MaximumPlaybackRate)
            || MaximumPlaybackRate < MinimumPlaybackRate
            || !NonNegative(StartMovingSpeed) || !NonNegative(StopMovingSpeed)
            || StopMovingSpeed > StartMovingSpeed
            || !NonNegative(FacingSmoothTime) || !Positive(MaximumTurnSpeed)
            || !Positive(FullTurnAngle) || FullTurnAngle > 180f
            || !NonNegative(TurnDeadZone) || TurnDeadZone >= FullTurnAngle
            || !NonNegative(TurnDampingTime) || !NonNegative(SkillExitBlendTime)
            || !NonNegative(WeaponWaitBlendTime) || !NonNegative(WeaponMoveBlendTime))
            throw new InvalidOperationException($"动画配置 {name} 的速度、倍率或转向参数无效。");
    }

    /// <summary>只在绑定或重新绑定时创建映射；按片段对象匹配，不依赖片段名称。</summary>
    public List<KeyValuePair<AnimationClip, AnimationClip>> CreateOverrides()
    {
        Validate();
        var result = new List<KeyValuePair<AnimationClip, AnimationClip>>(Clips.Length);
        var controllerClips = new HashSet<AnimationClip>(BaseController.animationClips);
        foreach (ClipBinding binding in Clips)
            if (controllerClips.Contains(binding.Original))
                result.Add(new KeyValuePair<AnimationClip, AnimationClip>(binding.Original,
                    binding.Replacement != null ? binding.Replacement : binding.Original));
        return result;
    }

    public AnimationClip ResolveClip(AnimationClip clip)
    {
        foreach (ClipBinding binding in Clips)
            if (binding.Original == clip) return binding.Replacement != null ? binding.Replacement : clip;
        return clip;
    }

    public HashSet<AnimationClip> GetReferencedClips()
    {
        var result = new HashSet<AnimationClip>();
        if (BaseController != null) result.UnionWith(BaseController.animationClips);
        foreach (var binding in SkillAnimations ?? Array.Empty<SkillAnimationBinding>())
        {
            if (binding.Clip != null) result.Add(binding.Clip);
            Add(binding.MovingMotion);
            Add(binding.AfterMovingMotion);
        }
        return result;

        void Add(MotionRecipe recipe)
        {
            foreach (var node in recipe.Nodes ?? Array.Empty<MotionNode>())
                if (node.Clip != null) result.Add(node.Clip);
        }
    }

    private void ValidateMotion(MotionRecipe recipe, string key)
    {
        if (!recipe.HasMotion) return;
        for (int i = 0; i < recipe.Nodes.Length; i++)
        {
            var node = recipe.Nodes[i];
            if (node.Clip != null)
            {
                if (!string.IsNullOrEmpty(node.BlendParameter) || (node.Children != null && node.Children.Length > 0))
                    throw new InvalidOperationException($"动画配置 {name} 的片段节点不能同时配置混合：{key}。");
                continue;
            }
            if ((node.BlendParameter != "SkillMoveAmount" && node.BlendParameter != "SkillMoveAngle" && node.BlendParameter != "WeaponMoveAmount")
                || node.Children == null || node.Children.Length < 2)
                throw new InvalidOperationException($"动画配置 {name} 的一维混合参数或子节点无效：{key}。");
            float previous = float.NegativeInfinity;
            foreach (var child in node.Children)
            {
                if (child.Node <= i || child.Node >= recipe.Nodes.Length || float.IsNaN(child.Threshold)
                    || float.IsInfinity(child.Threshold) || child.Threshold <= previous)
                    throw new InvalidOperationException($"动画配置 {name} 的混合节点索引或阈值无效：{key}。");
                previous = child.Threshold;
            }
        }
    }

    private static bool NonNegative(float value) => !float.IsNaN(value) && !float.IsInfinity(value) && value >= 0f;
    private static bool Positive(float value) => NonNegative(value) && value > 0f;
    private static bool UnitWeight(float value) => NonNegative(value) && value <= 1f;
}
