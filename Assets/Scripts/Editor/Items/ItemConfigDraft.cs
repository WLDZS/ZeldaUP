using UnityEngine;
using Zelda.Simulation.Configs;

namespace Zelda.Editor.Items
{
    /// <summary>可撤销的内存草稿；磁盘基线留在窗口，避免撤销改变外部修改检查。</summary>
    internal sealed class ItemConfigDraft : ScriptableObject
    {
        public string Key = "";
        public ItemConfigData Item = new();
        public WeaponDefinitionData Weapon = new();
    }
}
