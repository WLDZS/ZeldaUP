using System;
using System.IO;
using System.Linq;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using Zelda.Editor.Catalogs;
using Zelda.Simulation.Configs;

namespace Zelda.Editor.Physics
{
    internal sealed class PhysicsLayerDraft : ScriptableObject
    {
        public PhysicsLayerConfig Config = new PhysicsLayerConfig();
    }

    // 编辑器缓存跨 Play 保留；控件订阅由面板挂载和卸载管理。
    [NoAutoStaticsCleanup]
    public static class PhysicsLayerSettings
    {
        private static string FilePath => Path.Combine(ConfigBuildProcessor.ConfigDirectory, PhysicsLayerConfig.FileName);
        internal static string AssetPath => ConfigBuildProcessor.AssetDirectory + "/" + PhysicsLayerConfig.FileName;
        private static event Action NamesChanged;
        private static string[] cachedChoices;

        internal static void RefreshNames()
        {
            cachedChoices = null;
            NamesChanged?.Invoke();
        }

        private static PhysicsLayerConfig Load()
        {
            var data = JsonUtility.FromJson<PhysicsLayerConfig>(File.ReadAllText(FilePath));
            if (data == null) throw new InvalidDataException("物理层配置为空。");
            data.Validate();
            return data;
        }

        private static string[] Choices()
        {
            if (cachedChoices != null) return cachedChoices;
            var data = Load();
            return cachedChoices = data.Names.Select((name, index) => string.IsNullOrEmpty(name) ? $"Layer {index}" : $"{index} · {name}").ToArray();
        }

        public static MaskField CreateMaskField(string label, uint value, Action<uint> changed = null)
        {
            var field = new MaskField(label, Choices().ToList(), unchecked((int)value));
            if (changed != null) field.RegisterValueChangedCallback(evt => changed(unchecked((uint)evt.newValue)));
            void Refresh() => field.choices = Choices().ToList();
            field.RegisterCallback<AttachToPanelEvent>(_ => NamesChanged += Refresh);
            field.RegisterCallback<DetachFromPanelEvent>(_ => NamesChanged -= Refresh);
            return field;
        }

        public static uint DrawMaskField(string label, uint value) =>
            unchecked((uint)EditorGUILayout.MaskField(label, unchecked((int)value), Choices()));

        [SettingsProvider]
        public static SettingsProvider CreateProvider()
        {
            PhysicsLayerDraft draft = null;
            VisualElement root = null;
            Label status = null;
            void ShowError(string message) { if (status != null) status.text = message; }
            void RefreshFields()
            {
                if (root == null || draft == null) return;
                var scroll = root.Q<ScrollView>("layers");
                if (scroll == null) return;
                scroll.Clear();
                for (int i = 0; i < 32; i++)
                {
                    int index = i;
                    var field = new TextField($"{i}") { isDelayed = true, value = draft.Config.Names[i] ?? "" };
                    field.RegisterValueChangedCallback(evt => { Undo.RecordObject(draft, "修改物理层名称"); draft.Config.Names[index] = evt.newValue; });
                    scroll.Add(field);
                }
            }
            void Reload()
            {
                try { var config = Load(); Undo.RecordObject(draft, "还原物理层名称"); draft.Config = config; RefreshFields(); ShowError(""); }
                catch (Exception e) when (e is ArgumentException || e is IOException) { ShowError(e.Message); }
            }
            return new SettingsProvider("Project/Zelda/Physics Layers", SettingsScope.Project)
            {
                label = "Physics Layers",
                activateHandler = (_, element) =>
                {
                    root = element; root.Clear(); draft = ScriptableObject.CreateInstance<PhysicsLayerDraft>(); draft.hideFlags = HideFlags.HideAndDontSave;
                    var toolbar = new VisualElement(); toolbar.style.flexDirection = FlexDirection.Row;
                    toolbar.Add(new Button(() =>
                    {
                        try
                        {
                            draft.Config.Validate();
                            File.WriteAllText(FilePath, JsonUtility.ToJson(draft.Config, true) + "\n");
                            AssetDatabase.ImportAsset(AssetPath); ShowError("");
                        }
                        catch (Exception e) when (e is ArgumentException || e is IOException) { ShowError(e.Message); }
                    }) { text = "保存" });
                    toolbar.Add(new Button(Reload) { text = "还原" }); root.Add(toolbar);
                    status = new Label(); root.Add(status);
                    var scroll = new ScrollView { name = "layers" }; scroll.style.flexGrow = 1; root.Add(scroll);
                    Undo.undoRedoPerformed += RefreshFields;
                    Reload();
                },
                deactivateHandler = () =>
                {
                    Undo.undoRedoPerformed -= RefreshFields;
                    if (draft != null) { Undo.ClearUndo(draft); UnityEngine.Object.DestroyImmediate(draft); draft = null; }
                    root = null; status = null;
                }
            };
        }
    }

    internal sealed class PhysicsLayerImporter : AssetPostprocessor
    {
        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (Array.IndexOf(imported, PhysicsLayerSettings.AssetPath) >= 0) PhysicsLayerSettings.RefreshNames();
        }
    }
}
