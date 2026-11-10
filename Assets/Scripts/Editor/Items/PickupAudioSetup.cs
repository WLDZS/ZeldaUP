using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace Zelda.Editor.Items
{
    /// <summary>显式绑定已导入的原版拾取录音；不重新提取、导入或修改场景。</summary>
    public static class PickupAudioSetup
    {
        public static object Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("请在编辑模式绑定拾取音效。");
            string source = Path.GetFullPath(Path.Combine(Application.dataPath, "../../output/PickupAudio"));
            var plan = JObject.Parse(File.ReadAllText(Path.Combine(source, "UnityImportPlan.json")));
            var recording = plan["audio"].Single(entry => (string)entry["name"] == "SYS_ItemGet_Common");
            var nativeEvent = recording["events"].Single(entry => (string)entry["user"] == "UI_GlobalSound"
                && (string)entry["event"] == "PickUp_Default");
            string clipPath = (string)recording["unityPath"];
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(clipPath);
            if (clip == null || clip.samples != (int)recording["samples"]
                || clip.channels != (int)recording["channels"] || clip.frequency != (int)recording["sampleRate"])
                throw new InvalidDataException("原版拾取录音缺失或采样格式不匹配，请先显式导入 PickupAudio。");

            const string libraryPath = "Assets/GameAsset/Effects/Link/LinkCueLibrary.asset";
            var library = AssetDatabase.LoadAssetAtPath<CueLibrary>(libraryPath);
            if (library == null) throw new InvalidDataException("缺少角色表现资源库：" + libraryPath);
            var binding = new CueBinding
            {
                Key = "item.pickup", AudioClips = new[] { clip },
                Volume = (float)nativeEvent["volume"], Pitch = (float)nativeEvent["pitch"],
                SpatialBlend = 0f, LocalOnly = true, Socket = "", RotationSource = CueRotationSource.World
            };
            var entries = library.Entries.ToList();
            int index = entries.FindIndex(entry => entry.Key == binding.Key);
            if (index < 0) entries.Add(binding); else entries[index] = binding;
            Undo.RecordObject(library, "接入物品拾取声音");
            library.Entries = entries.ToArray();
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssetIfDirty(library);

            const string metadataPath = "Assets/GameAsset/Audio/Pickup/Metadata/PlaybackBinding.json";
            var metadata = new JObject
            {
                ["key"] = binding.Key, ["clip"] = clipPath, ["pcmSha256"] = recording["pcmSha256"].DeepClone(),
                ["nativeUser"] = "UI_GlobalSound", ["nativeEvent"] = "PickUp_Default",
                ["equivalentDeclaredWeaponEvent"] = "PickUp_Weapon",
                ["volume"] = binding.Volume, ["pitch"] = binding.Pitch,
                ["spatialBlend"] = binding.SpatialBlend, ["localOnly"] = binding.LocalOnly,
                ["confirmedOnly"] = true, ["loop"] = false,
                ["trigger"] = "PickupSystem successful inventory transfer; keyboard and mobile share InteractSequence.",
                ["boundary"] = "Original recording and event gain; native final bus mix and Player.Get action audio are not reproduced by this binding."
            };
            File.WriteAllText(metadataPath, metadata.ToString() + "\n");
            AssetDatabase.ImportAsset(metadataPath);
            return new { binding.Key, clip = clip.name, binding.Volume, binding.Pitch, binding.SpatialBlend, binding.LocalOnly };
        }
    }
}
