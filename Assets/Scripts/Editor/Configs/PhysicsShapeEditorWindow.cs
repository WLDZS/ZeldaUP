using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Zelda.Editor.Catalogs;
using Zelda.Editor.Skills;
using Zelda.Simulation.Configs;
using Zelda.Simulation.Math;
using Zelda.Simulation.Physics;

namespace Zelda.Editor.Configs
{
    internal sealed class PhysicsShapeDraft : ScriptableObject
    {
        public PhysicsShapeData Data = new PhysicsShapeData();
    }

    public sealed class PhysicsShapeEditorWindow : EditorWindow
    {
        [SerializeField] private string key = "", loadedText = "", savedJson = "";
        [SerializeField] private PhysicsShapeDraft draft;
        private PhysicsShapeData data { get => draft.Data; set => draft.Data = value; }
        private Vector2 scroll, listScroll;
        public static PhysicsShapeEditorWindow Open(string key)
        {
            var window = GetWindow<PhysicsShapeEditorWindow>("物理形状库");
            if (!string.IsNullOrEmpty(key) && key != window.key && window.ConfirmSwitch()) window.Load(key);
            window.Show(); return window;
        }
        private void OnEnable() { if (draft == null) { draft = CreateInstance<PhysicsShapeDraft>(); draft.hideFlags = HideFlags.HideAndDontSave; } minSize = new Vector2(480, 300); Undo.undoRedoPerformed += OnUndo; saveChangesMessage = "物理形状有未保存的修改。"; }
        private void OnDisable() { Undo.undoRedoPerformed -= OnUndo; }
        private void OnDestroy() { if (draft != null) { Undo.ClearUndo(draft); DestroyImmediate(draft); } }
        private void OnUndo() { Dirty(); Repaint(); }
        private void Dirty() => hasUnsavedChanges = JsonUtility.ToJson(data) != savedJson;
        private bool ConfirmSwitch()
        {
            if (!hasUnsavedChanges) return true;
            int result = EditorUtility.DisplayDialogComplex("保存形状？", saveChangesMessage, "保存", "取消", "放弃");
            return result == 2 || (result == 0 && Save());
        }
        private void Load(string selected)
        {
            string path = Path.Combine(PhysicsConfigFiles.ShapesDirectory, selected + ".json");
            loadedText = File.ReadAllText(path); data = JsonUtility.FromJson<PhysicsShapeData>(loadedText);
            key = selected; savedJson = JsonUtility.ToJson(data); hasUnsavedChanges = false; Undo.ClearUndo(draft);
        }
        private bool Save()
        {
            try
            {
                SkillConfigFiles.ValidateKey(key); _ = data.ToShape();
                Directory.CreateDirectory(PhysicsConfigFiles.ShapesDirectory);
                string path = Path.Combine(PhysicsConfigFiles.ShapesDirectory, key + ".json");
                if (File.Exists(path) && File.ReadAllText(path) != loadedText) throw new IOException("文件已被外部修改，请刷新后再保存。");
                string json = JsonUtility.ToJson(data, true) + "\n"; File.WriteAllText(path, json);
                loadedText = json; savedJson = JsonUtility.ToJson(data); hasUnsavedChanges = false;
                AssetDatabase.ImportAsset(ConfigBuildProcessor.AssetDirectory + "/PhysicsShapes/" + key + ".json"); return true;
            }
            catch (Exception e) { EditorUtility.DisplayDialog("保存失败", e.Message, "确定"); return false; }
        }
        public override void SaveChanges() { if (Save()) base.SaveChanges(); }
        private static float F(long value) => Fix64.FromRaw(value).ToFloat();
        private static long R(float value) => PhysicsConfigGUI.Raw(value);
        private void OnGUI()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            if (GUILayout.Button("新建", EditorStyles.toolbarButton) && ConfirmSwitch()) { key = ""; data = new PhysicsShapeData(); loadedText = ""; savedJson = ""; Dirty(); }
            if (GUILayout.Button("保存", EditorStyles.toolbarButton)) Save();
            if (GUILayout.Button("刷新", EditorStyles.toolbarButton) && ConfirmSwitch() && !string.IsNullOrEmpty(key) && File.Exists(Path.Combine(PhysicsConfigFiles.ShapesDirectory,key+".json"))) Load(key);
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.BeginHorizontal();
            listScroll = EditorGUILayout.BeginScrollView(listScroll, GUILayout.Width(Mathf.Clamp(position.width * .3f, 135, 190)), GUILayout.ExpandHeight(true));
            foreach (string item in PhysicsConfigFiles.LoadShapes().Keys.OrderBy(x => x, StringComparer.Ordinal))
                if (GUILayout.Button(item) && item != key && ConfirmSwitch()) Load(item);
            EditorGUILayout.EndScrollView();
            scroll = EditorGUILayout.BeginScrollView(scroll);
            if (string.IsNullOrEmpty(loadedText)) key = EditorGUILayout.TextField("Key", key); else EditorGUILayout.LabelField("Key", key);
            EditorGUI.BeginChangeCheck();
            var shape = (ShapeKind)EditorGUILayout.EnumPopup("形状", data.Shape);
            var pos = EditorGUILayout.Vector3Field("偏移", new Vector3(F(data.PositionXRaw),F(data.PositionYRaw),F(data.PositionZRaw)));
            var q = new Quaternion(F(data.RotationXRaw),F(data.RotationYRaw),F(data.RotationZRaw),F(data.RotationWRaw));
            var rotation = EditorGUILayout.Vector3Field("旋转", q.eulerAngles);
            var size = new Vector3(F(data.SizeXRaw),F(data.SizeYRaw),F(data.SizeZRaw));
            float radius = F(data.RadiusRaw), height = F(data.HeightRaw); int axis = data.Axis;
            if (shape == ShapeKind.Box) size = EditorGUILayout.Vector3Field("尺寸", size);
            else { radius = EditorGUILayout.FloatField("半径", radius); if (shape == ShapeKind.Capsule) { height = EditorGUILayout.FloatField("高度", height); axis = EditorGUILayout.Popup("轴", axis, new[]{"X","Y","Z"}); } }
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(draft, "修改物理形状"); data.Shape=shape;
                data.PositionXRaw=R(pos.x); data.PositionYRaw=R(pos.y); data.PositionZRaw=R(pos.z);
                if (rotation != q.eulerAngles) { q=Quaternion.Euler(rotation); data.RotationXRaw=R(q.x); data.RotationYRaw=R(q.y); data.RotationZRaw=R(q.z); data.RotationWRaw=R(q.w); }
                data.SizeXRaw=R(size.x);data.SizeYRaw=R(size.y);data.SizeZRaw=R(size.z);data.RadiusRaw=R(radius);data.HeightRaw=R(height);data.Axis=axis;Dirty();
            }
            EditorGUILayout.EndScrollView(); EditorGUILayout.EndHorizontal();
        }
    }
}
