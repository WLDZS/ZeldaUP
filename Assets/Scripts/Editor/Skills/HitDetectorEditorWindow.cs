using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using Zelda.Editor.Catalogs;
using Zelda.Simulation.Configs;
using Zelda.Simulation.Components;
using Zelda.Simulation.Math;

namespace Zelda.Editor.Skills
{
    public sealed class HitDetectorEditorWindow : EditorWindow
    {
        private const string PrefabPreference = "Zelda.SkillHitPreviewPrefab";
        [SerializeField] private HitDetectorDraft draft;
        [SerializeField] private string path = "", loadedText = "", savedJson = "";
        [SerializeField] private GameObject prefab;
        [SerializeField] private CharacterAnimSet animationSet;
        [SerializeField] private string skillKey = "";
        [SerializeField] private int tick;
        private SkillConfigData skill;
        private SkillHitPreview preview;
        private IMGUIContainer previewContainer;
        private Dictionary<string, HitDetectorData> detectors = new Dictionary<string, HitDetectorData>(StringComparer.Ordinal);
        private List<string> keys = new List<string>();
        private ListView list;
        private VisualElement fields;
        private Label status;
        private IntegerField tickField;
        private bool refreshing;
        public event Action Saved;
        public event Action<string, HitDetectorData> Changed;
        public event Action<GameObject, CharacterAnimSet> PreviewTargetChanged;
        private HitDetectorData Data => draft.Data;
        private string Key => draft.Key;
        public HitDetectorData PreviewData => Data;
        public string SelectedKey => Key;

        public static HitDetectorEditorWindow Open(string detectorKey, string skillKey, SkillConfigData skill, int tick)
        {
            var window = GetWindow<HitDetectorEditorWindow>();
            window.SetContext(skillKey, skill, tick);
            if (!string.IsNullOrEmpty(detectorKey) && detectorKey != window.Key && window.ConfirmSwitch()) window.Load(detectorKey);
            window.Show();
            return window;
        }

        public void SetContext(string skillKey, SkillConfigData skill, int tick)
        {
            bool changed = this.skillKey != (skillKey ?? "");
            this.skillKey = skillKey ?? ""; this.skill = skill;
            SetTick(tick);
            if (changed && fields != null) RebuildFields();
        }

        public void SetTick(int tick)
        {
            this.tick = Mathf.Clamp(tick, 0, Mathf.Max(0, skill?.DurationTicks ?? tick));
            tickField?.SetValueWithoutNotify(this.tick);
            RefreshPreview();
        }

        public void SetPreviewTarget(GameObject prefab, CharacterAnimSet animations)
        {
            this.prefab = prefab;
            animationSet = animations != null ? animations : DefaultAnimationSet(prefab);
            RefreshPreview();
            if (fields != null) RebuildFields();
        }

        private void OnEnable()
        {
            titleContent = new GUIContent("命中检测配置");
            minSize = new Vector2(620, 420);
            saveChangesMessage = "命中检测配置有未保存的修改。";
            if (draft == null) { draft = CreateInstance<HitDetectorDraft>(); draft.hideFlags = HideFlags.HideAndDontSave; }
            if (prefab == null)
            {
                string prefabPath = AssetDatabase.GUIDToAssetPath(EditorPrefs.GetString(PrefabPreference, ""));
                prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                if (prefab == null) prefab = DefaultPrefab();
            }
            if (animationSet == null) animationSet = DefaultAnimationSet(prefab);
            preview = new SkillHitPreview();
            Undo.undoRedoPerformed += OnUndo;
            ReloadLibrary();
            if (string.IsNullOrEmpty(Key) && keys.Count > 0) Load(keys[0]);
            RefreshPreview();
        }

        private void OnDisable()
        {
            Undo.undoRedoPerformed -= OnUndo;
            Changed?.Invoke(Key, null);
            preview?.Dispose(); preview = null;
        }
        private void OnDestroy()
        {
            preview?.Dispose(); preview = null;
            if (draft != null) { Undo.ClearUndo(draft); DestroyImmediate(draft); }
        }

        public void CreateGUI()
        {
            rootVisualElement.Clear();
            rootVisualElement.AddToClassList("editor-button-controls");
            rootVisualElement.styleSheets.Add(AssetDatabase.LoadAssetAtPath<StyleSheet>("Assets/Scripts/Editor/Styles/EditorButtons.uss"));
            var toolbar = new Toolbar();
            toolbar.Add(new ToolbarButton(New) { text = "新建" });
            toolbar.Add(new ToolbarButton(Copy) { text = "复制" });
            toolbar.Add(new ToolbarButton(() => Save()) { text = "保存" });
            toolbar.Add(new ToolbarButton(RefreshDocument) { text = "刷新" });
            toolbar.Add(new ToolbarButton(() => { preview?.FrameModel(); previewContainer?.MarkDirtyRepaint(); }) { text = "框选模型" });
            rootVisualElement.Add(toolbar);
            var split = new TwoPaneSplitView(0, 200, TwoPaneSplitViewOrientation.Horizontal);
            split.style.flexGrow = 1;
            list = new ListView { fixedItemHeight = 32, selectionType = SelectionType.Single };
            list.AddToClassList("editor-button-list");
            list.makeItem = () =>
            {
                var item = new VisualElement();
                var label = new Label(); label.AddToClassList("editor-button-item");
                item.Add(label); return item;
            };
            list.bindItem = (element, index) => ((Label)element[0]).text = keys[index];
            list.selectionChanged += _ =>
            {
                if (refreshing || list.selectedIndex < 0 || list.selectedIndex >= keys.Count) return;
                string selected = keys[list.selectedIndex];
                if (selected != Key && ConfirmSwitch()) Load(selected); else RefreshList();
            };
            split.Add(list);
            var details = new TwoPaneSplitView(1, 220, TwoPaneSplitViewOrientation.Vertical);
            details.style.minHeight = 0;
            var scroll = new ScrollView();
            scroll.style.minHeight = 0;
            fields = new VisualElement(); scroll.Add(fields); details.Add(scroll);
            previewContainer = new IMGUIContainer(() =>
            {
                Rect rect = GUILayoutUtility.GetRect(1, 10000, 1, 10000, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
                preview?.Draw(rect);
            });
            previewContainer.style.minHeight = 150;
            details.Add(previewContainer); split.Add(details);
            rootVisualElement.Add(split);
            status = new Label(); rootVisualElement.Add(status);
            RefreshList(); RebuildFields(); RefreshPreview();
        }

        private void RebuildFields()
        {
            fields.Clear();
            var keyField = new TextField("Key") { value = Key, isDelayed = true };
            keyField.SetEnabled(string.IsNullOrEmpty(path));
            keyField.RegisterValueChangedCallback(e => Edit("修改检测器 Key", () => draft.Key = e.newValue));
            fields.Add(keyField);
            var title = new TextField("名称") { value = Data.DisplayName, isDelayed = true };
            title.RegisterValueChangedCallback(e => Edit("修改名称", () => Data.DisplayName = e.newValue)); fields.Add(title);
            var prefabField = new ObjectField("预览角色") { objectType = typeof(GameObject), allowSceneObjects = false, value = prefab };
            prefabField.RegisterValueChangedCallback(e =>
            {
                prefab = e.newValue as GameObject;
                animationSet = DefaultAnimationSet(prefab);
                EditorPrefs.SetString(PrefabPreference, prefab == null ? "" : AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(prefab)));
                RefreshPreview(); RebuildFields(); PreviewTargetChanged?.Invoke(prefab, animationSet);
            });
            fields.Add(prefabField);
            var animationField = new ObjectField("预览动画配置") { objectType = typeof(CharacterAnimSet), allowSceneObjects = false, value = animationSet };
            animationField.RegisterValueChangedCallback(e => { animationSet = e.newValue as CharacterAnimSet; RefreshPreview(); PreviewTargetChanged?.Invoke(prefab, animationSet); });
            fields.Add(animationField);
            var paths = AnchorPaths();
            if (!paths.Contains(Data.AnchorPath)) paths.Add(Data.AnchorPath);
            var anchor = new PopupField<string>("挂点", paths, Math.Max(0, paths.IndexOf(Data.AnchorPath)), value => value == "" ? "角色根" : Path.GetFileName(value), value => value == "" ? "角色根" : value)
                { tooltip = string.IsNullOrEmpty(Data.AnchorPath) ? "角色根" : Data.AnchorPath };
            anchor.RegisterValueChangedCallback(e => Edit("修改挂点", () => Data.AnchorPath = e.newValue)); fields.Add(anchor);
            var shape = new EnumField("形状", Data.Shape);
            shape.RegisterValueChangedCallback(e => Edit("修改形状", () => Data.Shape = (HitDetectorShape)e.newValue)); fields.Add(shape);
            AddVector("位置", new Vector3(F(Data.PositionXRaw), F(Data.PositionYRaw), F(Data.PositionZRaw)), v =>
            { Data.PositionXRaw = R(v.x); Data.PositionYRaw = R(v.y); Data.PositionZRaw = R(v.z); });
            var q = new Quaternion(F(Data.RotationXRaw), F(Data.RotationYRaw), F(Data.RotationZRaw), F(Data.RotationWRaw));
            AddVector("旋转", q.eulerAngles, v =>
            { var n = Quaternion.Euler(v); Data.RotationXRaw = R(n.x); Data.RotationYRaw = R(n.y); Data.RotationZRaw = R(n.z); Data.RotationWRaw = R(n.w); });
            if (Data.Shape == HitDetectorShape.Box)
                AddVector("尺寸", new Vector3(F(Data.SizeXRaw), F(Data.SizeYRaw), F(Data.SizeZRaw)), v =>
                { Data.SizeXRaw = R(v.x); Data.SizeYRaw = R(v.y); Data.SizeZRaw = R(v.z); });
            else
            {
                AddFloat("半径", F(Data.RadiusRaw), v => Data.RadiusRaw = R(v));
                if (Data.Shape == HitDetectorShape.Capsule)
                {
                    AddFloat("高度", F(Data.HeightRaw), v => Data.HeightRaw = R(v));
                    var axis = new PopupField<string>("方向", new List<string> { "X", "Y", "Z" }, Mathf.Clamp(Data.Axis, 0, 2));
                    axis.RegisterValueChangedCallback(e => Edit("修改方向", () => Data.Axis = axis.index)); fields.Add(axis);
                }
            }
            tickField = new IntegerField("预览 Tick") { value = tick, isDelayed = true, tooltip = "与技能时间轴同步；命中窗口包含开始 Tick，不包含结束 Tick。" };
            tickField.RegisterValueChangedCallback(e => SetTick(e.newValue)); fields.Add(tickField);
            UpdateStatus();
        }

        private void AddVector(string label, Vector3 value, Action<Vector3> apply)
        {
            var field = new Vector3Field(label) { value = value };
            field.RegisterValueChangedCallback(e => Edit("修改" + label, () => apply(e.newValue))); fields.Add(field);
        }
        private void AddFloat(string label, float value, Action<float> apply)
        {
            var field = new FloatField(label) { value = value, isDelayed = true };
            field.RegisterValueChangedCallback(e => Edit("修改" + label, () => apply(e.newValue))); fields.Add(field);
        }
        private static float F(long raw) => Fix64.FromRaw(raw).ToFloat();
        private static long R(float value) => Fix64.FromFloat(value).RawValue;

        private void Edit(string description, Action change)
        {
            string before = JsonUtility.ToJson(draft);
            try { Undo.RecordObject(draft, description); change(); }
            catch (Exception error) { JsonUtility.FromJsonOverwrite(before, draft); ShowError(error.Message); }
            hasUnsavedChanges = JsonUtility.ToJson(Data) != savedJson || (string.IsNullOrEmpty(path) && !string.IsNullOrEmpty(Key));
            RebuildFields(); RefreshPreview(); Changed?.Invoke(Key, Data);
        }
        private void OnUndo() { hasUnsavedChanges = JsonUtility.ToJson(Data) != savedJson || (string.IsNullOrEmpty(path) && !string.IsNullOrEmpty(Key)); if (fields != null) RebuildFields(); RefreshPreview(); Changed?.Invoke(Key, Data); }

        private static CharacterAnimSet DefaultAnimationSet(GameObject target)
        {
            var view = target != null ? target.GetComponent<PlayerAnimView>() : null;
            return view != null ? new SerializedObject(view).FindProperty("animationSet").objectReferenceValue as CharacterAnimSet : null;
        }

        private List<string> AnchorPaths()
        {
            var result = new List<string> { "" };
            if (prefab != null)
                foreach (Transform t in prefab.GetComponentsInChildren<Transform>(true))
                    if (t != prefab.transform) result.Add(AnimationUtility.CalculateTransformPath(t, prefab.transform));
            return result;
        }
        private static GameObject DefaultPrefab()
        {
            try
            {
                string file = Path.Combine(ConfigBuildProcessor.ConfigDirectory, "Actors", "Player.json");
                var actor = JsonUtility.FromJson<ActorConfig>(File.ReadAllText(file));
                string key = actor.Components.FirstOrDefault(c => c.Type == nameof(PrefabComp))?.Prefab?.PrefabKey;
                return AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(key));
            }
            catch (Exception) { return null; }
        }
        private void ReloadLibrary()
        {
            try { detectors = SkillConfigFiles.LoadDetectors(); keys = detectors.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList(); }
            catch (Exception error) { ShowError(error.Message); }
        }
        private void RefreshList()
        {
            if (list == null) return;
            refreshing = true; list.itemsSource = keys; list.Rebuild();
            int index = keys.IndexOf(Key);
            list.SetSelectionWithoutNotify(index < 0 ? Array.Empty<int>() : new[] { index }); refreshing = false;
        }
        private void Load(string key)
        {
            try
            {
                SkillConfigFiles.ValidateKey(key);
                string file = Path.Combine(SkillConfigFiles.DetectorsDirectory, key + ".json");
                string text = File.ReadAllText(file);
                var data = JsonUtility.FromJson<HitDetectorData>(text) ?? throw new InvalidDataException("无法读取检测器配置。");
                Undo.ClearUndo(draft); draft.Key = key; draft.Data = data; path = file; loadedText = text; savedJson = JsonUtility.ToJson(data);
                hasUnsavedChanges = false; RefreshList(); if (fields != null) RebuildFields(); RefreshPreview(); Changed?.Invoke(Key, Data);
            }
            catch (Exception error) { ShowError(error.Message); }
        }
        private void New()
        {
            if (!ConfirmSwitch()) return;
            Changed?.Invoke(Key, null);
            Undo.ClearUndo(draft); draft.Key = ""; draft.Data = new HitDetectorData(); path = loadedText = ""; savedJson = JsonUtility.ToJson(Data);
            hasUnsavedChanges = false; RefreshList(); RebuildFields(); RefreshPreview();
        }
        private void Copy()
        {
            Changed?.Invoke(Key, null);
            Undo.RecordObject(draft, "复制检测器"); draft.Key = Key + "_copy"; path = loadedText = ""; savedJson = "";
            hasUnsavedChanges = true; RefreshList(); RebuildFields(); RefreshPreview();
        }
        private void RefreshDocument() { if (ConfirmSwitch()) { ReloadLibrary(); if (!string.IsNullOrEmpty(path)) Load(Key); RefreshList(); } }
        private bool Save()
        {
            try
            {
                SkillConfigFiles.ValidateKey(Key);
                Data.ToConfig(Key);
                var all = SkillConfigFiles.LoadDetectors(); all[Key] = Data;
                SkillConfigFiles.BuildLibrary(SkillConfigFiles.LoadSkills(), SkillConfigFiles.LoadGraphs(), all);
                string destination = Path.Combine(SkillConfigFiles.DetectorsDirectory, Key + ".json");
                if (string.IsNullOrEmpty(path) && File.Exists(destination)) throw new IOException("Key 已存在，请更换 Key。");
                if (!string.IsNullOrEmpty(path) && (!File.Exists(path) || File.ReadAllText(path) != loadedText))
                    throw new IOException("文件已被外部修改，请刷新或复制为新配置。");
                Directory.CreateDirectory(SkillConfigFiles.DetectorsDirectory);
                string text = JsonUtility.ToJson(Data, true) + "\n";
                File.WriteAllText(destination, text);
                path = destination; loadedText = text; savedJson = JsonUtility.ToJson(Data); hasUnsavedChanges = false;
                Saved?.Invoke();
                AssetDatabase.Refresh(); ReloadLibrary(); RefreshList(); RefreshPreview(); return true;
            }
            catch (Exception error) { ShowError("保存失败：" + error.Message); return false; }
        }
        public override void SaveChanges() { if (Save()) base.SaveChanges(); }
        private bool ConfirmSwitch()
        {
            if (!hasUnsavedChanges) return true;
            int result = EditorUtility.DisplayDialogComplex("未保存的修改", "保存当前检测器的修改？", "保存", "取消", "放弃");
            return result == 2 || (result == 0 && Save());
        }
        private void ShowError(string message) { if (status != null) status.text = message; else Debug.LogWarning(message); }
        private void UpdateStatus()
        {
            if (status == null) return;
            status.text = preview == null ? "" : !string.IsNullOrEmpty(preview.Status) ? preview.Status
                : $"Tick {tick} · {(preview.IsHitActive ? "命中窗口生效" : "命中窗口未生效")}";
        }
        private void RefreshPreview()
        {
            if (preview == null) return;
            preview.Refresh(prefab, skillKey, skill, Key, Data, tick, animationSet);
            previewContainer?.MarkDirtyRepaint(); UpdateStatus();
        }
    }
}
