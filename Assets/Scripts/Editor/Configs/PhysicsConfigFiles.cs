using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using Zelda.Editor.Catalogs;
using Zelda.Editor.Skills;
using Zelda.Simulation.Configs;

namespace Zelda.Editor.Configs
{
    public static class PhysicsConfigFiles
    {
        public static string ShapesDirectory => Path.Combine(ConfigBuildProcessor.ConfigDirectory, "PhysicsShapes");
        public static Dictionary<string, PhysicsShapeData> LoadShapes()
        {
            var result = new Dictionary<string, PhysicsShapeData>(StringComparer.Ordinal);
            if (!Directory.Exists(ShapesDirectory)) return result;
            foreach (string path in Directory.GetFiles(ShapesDirectory, "*.json").OrderBy(p => p, StringComparer.Ordinal))
            {
                string key = Path.GetFileNameWithoutExtension(path);
                SkillConfigFiles.ValidateKey(key);
                result.Add(key, JsonUtility.FromJson<PhysicsShapeData>(File.ReadAllText(path)) ?? throw new InvalidDataException("形状配置无效：" + path));
            }
            return result;
        }
    }
}
