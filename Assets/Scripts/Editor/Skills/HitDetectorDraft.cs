using UnityEngine;
using Zelda.Simulation.Configs;

namespace Zelda.Editor.Skills
{
    /// <summary>可撤销的检测器草稿；预览选择与文件保存基线由窗口持有。</summary>
    internal sealed class HitDetectorDraft : ScriptableObject
    {
        public string Key = "";
        public HitDetectorData Data = new HitDetectorData();
    }
}
