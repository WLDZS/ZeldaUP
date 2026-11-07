using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Zelda.Editor.Catalogs;
using Zelda.Editor.Configs;
using Zelda.Simulation.Components;
using Zelda.Simulation.Configs;
using Zelda.Simulation.Math;

namespace Zelda.Editor.Skills
{
    /// <summary>将配置的模型/动画挂点按逻辑 Tick 烘焙为两端共用的定点命中轨迹。</summary>
    public static class SkillHitTrackBaker
    {
        public static string Bake(SkillPreviewProfile profile)
        {
            string actorKey = ActorKey(profile);
            AssetDatabase.SaveAssetIfDirty(profile);
            var skills = SkillsFor(profile);
            var detectors = SkillConfigFiles.LoadDetectors();
            var output = new HitTrackSetData { ActorConfigKey = actorKey, SourceHash = SourceHash(profile) };
            var anchors = AnchorTrackBaker.Build(profile, output.SourceHash);
            using (var preview = new SkillHitPreview())
            {
                foreach (var entry in skills)
                {
                    var skill = entry.Value;
                    for (int index = 0; index < skill.Modules.Count; index++)
                    {
                        var module = skill.Modules[index];
                        if (module.Type != "Hit" || string.IsNullOrEmpty(module.DetectorKey)) continue;
                        var detector = detectors[module.DetectorKey];
                        var track = new HitTrackData
                        {
                            SkillKey = entry.Key, ModuleIndex = index, DetectorKey = module.DetectorKey,
                            StartTick = module.StartTick
                        };
                        for (int tick = module.StartTick; tick < module.EndTick; tick++)
                        {
                            preview.Refresh(profile, entry.Key, skill, module.DetectorKey, detector, tick);
                            if (!string.IsNullOrEmpty(preview.Status) || !preview.DetectorActorMatrix.HasValue)
                                throw new InvalidDataException($"{entry.Key} Tick {tick} 无法烘焙：{preview.Status}");
                            track.Poses.Add(Quantize(preview.DetectorActorMatrix.Value));
                        }
                        output.Tracks.Add(track);
                    }
                }
            }
            Directory.CreateDirectory(SkillConfigFiles.TracksDirectory);
            string path = Path.Combine(SkillConfigFiles.TracksDirectory, Path.GetFileNameWithoutExtension(actorKey) + ".json");
            File.WriteAllText(path, JsonUtility.ToJson(output, true) + "\n");
            AssetDatabase.ImportAsset(ConfigBuildProcessor.AssetDirectory + "/HitTracks/" + Path.GetFileName(path));
            AnchorTrackBaker.Save(anchors);
            return $"已烘焙 {output.Tracks.Count} 条命中轨迹及 {anchors.Tracks.Count} 条挂点轨迹：{actorKey}";
        }

        public static void ValidateProfiles()
        {
            var tracks = SkillConfigFiles.LoadTracks().Values.ToDictionary(t => t.ActorConfigKey, StringComparer.Ordinal);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (string guid in AssetDatabase.FindAssets("t:SkillPreviewProfile"))
            {
                var profile = AssetDatabase.LoadAssetAtPath<SkillPreviewProfile>(AssetDatabase.GUIDToAssetPath(guid));
                if (profile.ActorConfig == null) continue;
                if (EditorUtility.IsDirty(profile)) throw new InvalidDataException($"{profile.name} 存在未保存的预览配置，请保存并重新烘焙命中轨迹。");
                string key = ActorKey(profile);
                if (!seen.Add(key)) throw new InvalidDataException($"角色 {key} 配置了多个轨迹来源，请只保留一份。 ");
                if (!tracks.TryGetValue(key, out var baked) || baked.SourceHash != SourceHash(profile))
                    throw new InvalidDataException($"{profile.name} 命中轨迹尚未烘焙或已过期，请在 Skill 配置面板点击“烘焙命中轨迹”。");
                string anchorPath = Path.Combine(AnchorTrackBaker.DirectoryPath, Path.GetFileNameWithoutExtension(key) + ".json");
                if (!File.Exists(anchorPath) || JsonUtility.FromJson<AnchorTrackSetData>(File.ReadAllText(anchorPath))?.SourceHash != baked.SourceHash)
                    throw new InvalidDataException($"{profile.name} 受击挂点轨迹尚未烘焙或已过期，请重新烘焙判定轨迹。");
            }
        }

        internal static string ActorKey(SkillPreviewProfile profile)
        {
            if (profile == null || profile.ActorConfig == null || profile.Prefab == null || profile.AnimationSet == null)
                throw new InvalidDataException("预览配置需要指定角色配置、模型和动画配置。");
            string path = AssetDatabase.GetAssetPath(profile.ActorConfig);
            string prefix = ConfigBuildProcessor.AssetDirectory + "/Actors/";
            if (!path.StartsWith(prefix, StringComparison.Ordinal) || path.Substring(prefix.Length).Contains('/'))
                throw new InvalidDataException("角色配置必须是共享 Actors 目录中的 JSON。");
            return "Actors/" + Path.GetFileName(path);
        }

        internal static SortedDictionary<string, SkillConfigData> SkillsFor(SkillPreviewProfile profile)
        {
            ActorKey(profile);
            var actor = JsonUtility.FromJson<ActorConfig>(profile.ActorConfig.text);
            var skillComp = actor.Components.SingleOrDefault(c => c.Type == nameof(SkillComp));
            var result = new SortedDictionary<string, SkillConfigData>(StringComparer.Ordinal);
            if (skillComp == null) return result;
            if (string.IsNullOrEmpty(skillComp.SkillGraphKey))
                throw new InvalidDataException("技能轨迹烘焙需要为 SkillComp 指定连携图。");
            var graph = SkillConfigFiles.LoadGraphs()[skillComp.SkillGraphKey];
            var skills = SkillConfigFiles.LoadSkills();
            foreach (string key in graph.Nodes.Where(n => !string.IsNullOrEmpty(n.SkillKey)).Select(n => n.SkillKey).Distinct())
                result.Add(key, skills[key]);
            return result;
        }

        internal static string SourceHash(SkillPreviewProfile profile)
        {
            var text = new StringBuilder();
            text.Append(profile.ActorConfig.text);
            foreach (UnityEngine.Object asset in new UnityEngine.Object[] { profile, profile.Prefab, profile.AnimationSet })
                text.Append(AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(asset)));
            var detectors = SkillConfigFiles.LoadDetectors();
            var shapes = PhysicsConfigFiles.LoadShapes();
            var actor = JsonUtility.FromJson<ActorConfig>(profile.ActorConfig.text);
            foreach (var body in actor.Components.Where(c => c.Type == nameof(HurtboxComp)).SelectMany(c => c.Hurtbox.Bodies))
                text.Append(body.ShapeKey).Append(JsonUtility.ToJson(shapes[body.ShapeKey]));
            foreach (var skill in SkillsFor(profile))
            {
                text.Append(skill.Key).Append(JsonUtility.ToJson(skill.Value));
                foreach (var module in skill.Value.Modules.Where(m => m.Type == "Hit" && !string.IsNullOrEmpty(m.DetectorKey)))
                    text.Append(module.DetectorKey).Append(JsonUtility.ToJson(detectors[module.DetectorKey]));
            }
            return Hash128.Compute(text.ToString()).ToString();
        }

        internal static LocalPoseData Quantize(Matrix4x4 matrix)
        {
            Vector3 x = matrix.GetColumn(0), y = matrix.GetColumn(1), z = matrix.GetColumn(2);
            float scale = x.magnitude;
            // 共享检测器支持刚性变换及均匀缩放；拒绝剪切/镜像，避免预览与实际判定不同。
            if (scale <= 0 || Mathf.Abs(y.magnitude - scale) > scale * .001f || Mathf.Abs(z.magnitude - scale) > scale * .001f
                || Mathf.Abs(Vector3.Dot(x.normalized, y.normalized)) > .001f
                || Mathf.Abs(Vector3.Dot(x.normalized, z.normalized)) > .001f
                || Mathf.Abs(Vector3.Dot(y.normalized, z.normalized)) > .001f
                || Vector3.Dot(Vector3.Cross(x, y), z) <= 0)
                throw new InvalidDataException("命中挂点包含非均匀缩放、剪切或镜像，无法按当前形状精确烘焙。");
            Vector3 position = matrix.GetColumn(3);
            Quaternion rotation = Quaternion.LookRotation(z, y);
            return new LocalPoseData
            {
                PositionXRaw = Raw(position.x), PositionYRaw = Raw(position.y), PositionZRaw = Raw(position.z),
                RotationXRaw = Raw(rotation.x), RotationYRaw = Raw(rotation.y), RotationZRaw = Raw(rotation.z), RotationWRaw = Raw(rotation.w),
                ScaleRaw = Raw(scale)
            };
        }

        private static long Raw(float value) => Fix64.FromFloat(value).RawValue;
    }
}
