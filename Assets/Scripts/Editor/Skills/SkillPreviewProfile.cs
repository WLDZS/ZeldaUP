using System;
using UnityEngine;

namespace Zelda.Editor.Skills
{
    [Serializable]
    public sealed class PreviewWeaponBinding
    {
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
        [InspectorName("角色配置"), Tooltip("用于将动画命中轨迹烘焙到对应 Actor；选择共享 Actors 目录中的 JSON。")]
        public TextAsset ActorConfig;
        [InspectorName("模型预制体")]
        public GameObject Prefab;
        [InspectorName("动画配置")]
        public CharacterAnimSet AnimationSet;
        [InspectorName("参考动画"), Tooltip("无技能时受击体使用此动画固定姿态；不会跟随待机或行走动画。")]
        public AnimationClip ReferenceClip;
        [InspectorName("参考动画相位"), Range(0f, 1f)]
        public float ReferencePhase;
        [InspectorName("预览武器挂载"), Tooltip("路径均相对于模型预制体根节点；未配置时保留预制体原始挂载。")]
        public PreviewWeaponBinding[] Weapons = Array.Empty<PreviewWeaponBinding>();
    }
}
