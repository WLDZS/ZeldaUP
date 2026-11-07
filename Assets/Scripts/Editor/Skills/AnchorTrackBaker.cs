using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Zelda.Editor.Catalogs;
using Zelda.Simulation.Configs;
using Zelda.Simulation.Components;

namespace Zelda.Editor.Skills
{
    internal static class AnchorTrackBaker
    {
        internal static string DirectoryPath => Path.Combine(ConfigBuildProcessor.ConfigDirectory, "AnchorTracks");

        internal static AnchorTrackSetData Build(SkillPreviewProfile profile, string hash)
        {
            var actor = JsonUtility.FromJson<ActorConfig>(profile.ActorConfig.text);
            var paths = actor.Components.Where(c => c.Type == nameof(HurtboxComp))
                .SelectMany(c => c.Hurtbox.Bodies).Select(b => b.AnchorPath ?? "").Where(p => p.Length != 0)
                .Distinct(StringComparer.Ordinal).OrderBy(p => p, StringComparer.Ordinal).ToArray();
            var result = new AnchorTrackSetData { ActorConfigKey = SkillHitTrackBaker.ActorKey(profile), SourceHash = hash };
            if (paths.Length == 0) return result;
            if (profile.ReferenceClip == null) throw new InvalidDataException("受击体烘焙需要配置参考动画。 ");
            using var preview = new SkillHitPreview();
            foreach (string path in paths)
            {
                var reference = new AnchorTrackData { AnchorPath = path };
                preview.Refresh(profile, "", null, "", null, 0);
                reference.Poses.Add(Sample(preview, path, "参考姿态"));
                result.Tracks.Add(reference);
                foreach (var entry in SkillHitTrackBaker.SkillsFor(profile))
                {
                    var track = new AnchorTrackData { AnchorPath = path, SkillKey = entry.Key };
                    for (int tick = 0; tick < entry.Value.DurationTicks; tick++)
                    {
                        preview.Refresh(profile, entry.Key, entry.Value, "", null, tick);
                        track.Poses.Add(Sample(preview, path, $"{entry.Key} Tick {tick}"));
                    }
                    result.Tracks.Add(track);
                }
            }
            return result;
        }

        private static LocalPoseData Sample(SkillHitPreview preview, string path, string context)
        {
            var matrix = preview.GetAnchorActorMatrix(path);
            if (!string.IsNullOrEmpty(preview.Status) || !matrix.HasValue)
                throw new InvalidDataException($"{context} 挂点 {path} 无法烘焙：{preview.Status}");
            return SkillHitTrackBaker.Quantize(matrix.Value);
        }

        internal static void Save(AnchorTrackSetData data)
        {
            Directory.CreateDirectory(DirectoryPath);
            string file = Path.GetFileNameWithoutExtension(data.ActorConfigKey) + ".json";
            File.WriteAllText(Path.Combine(DirectoryPath, file), JsonUtility.ToJson(data, true) + "\n");
            AssetDatabase.ImportAsset(ConfigBuildProcessor.AssetDirectory + "/AnchorTracks/" + file);
        }
    }
}
