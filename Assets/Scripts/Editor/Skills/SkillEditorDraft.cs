using System;
using System.Collections.Generic;
using UnityEngine;
using Zelda.Simulation.Configs;

namespace Zelda.Editor.Skills
{
    /// <summary>内存中的可撤销草稿；保存基线由窗口持有，不随 Undo 回退。</summary>
    internal sealed class SkillEditorDraft : ScriptableObject
    {
        public string Key = "";
        public SkillConfigData Skill = new();
        public SkillGraphConfigData Graph = new();
        public GraphLayout Layout = new();

        [Serializable]
        public sealed class GraphLayout
        {
            public List<SkillNodeLayout> Nodes = new();
        }
    }
}
