using System;
using UnityEngine;
using Zelda.Simulation.Configs;

namespace Zelda.Editor.Skills
{
    [Serializable]
    public sealed class PreviewWeaponBinding
    {
        [InspectorName("独立武器预制体")]
        public GameObject Prefab;
        [InspectorName("武器类型")]
        public WeaponKind Kind;
        [InspectorName("武器对象路径")]
        public string ObjectPath = "";
        [InspectorName("持武器挂点路径")]
        public string DrawnParentPath = "";
        [InspectorName("收纳挂点路径")]
        public string StoredParentPath = "";
        [InspectorName("初始持武器")]
        public bool InitiallyDrawn;
    }

    [CreateAssetMenu(menuName = "Zelda/技能预览配置", fileName = "SkillPreviewProfile")]
    public sealed class SkillPreviewProfile : ScriptableObject
    {
        [InspectorName("武器类型")]
        public WeaponKind WeaponKind;
        [InspectorName("角色配置"), Tooltip("用于将动画命中轨迹烘焙到对应 Actor；选择共享 Actors 目录中的 JSON。")]
        public TextAsset ActorConfig;
        [InspectorName("仅用于预览"), Tooltip("此配置只用于查看动作，不单独烘焙；点击烘焙时使用同一角色唯一的正式轨迹来源。")]
        public bool PreviewOnly;
        [InspectorName("模型预制体")]
        public GameObject Prefab;
        [InspectorName("动画配置")]
        public CharacterAnimSet AnimationSet;
        [InspectorName("参考动画"), Tooltip("无技能时受击体使用此动画固定姿态；不会跟随待机或行走动画。")]
        public AnimationClip ReferenceClip;
        [InspectorName("参考动画相位"), Range(0f, 1f)]
        public float ReferencePhase;
        [InspectorName("预览武器挂载"), Tooltip("外部武器只在编辑器预览中生成；路径相对于角色根节点，不要求角色预制体内预埋武器。")]
        public PreviewWeaponBinding[] Weapons = Array.Empty<PreviewWeaponBinding>();
    }
}
