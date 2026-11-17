using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(CharacterAnimSet))]
public sealed class CharacterAnimSetEditor : Editor
{
    private SerializedProperty controller;
    private SerializedProperty clips;

    private void OnEnable()
    {
        controller = serializedObject.FindProperty("BaseController");
        clips = serializedObject.FindProperty("Clips");
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        using (new EditorGUI.DisabledScope(true))
            EditorGUILayout.PropertyField(serializedObject.FindProperty("m_Script"));

        EditorGUI.BeginChangeCheck();
        EditorGUILayout.PropertyField(controller);
        bool controllerChanged = EditorGUI.EndChangeCheck();
        bool synchronize = GUILayout.Button("同步动画槽位");
        if (controllerChanged || synchronize)
        {
            serializedObject.ApplyModifiedProperties();
            Undo.RecordObject(target, "同步动画槽位");
            SynchronizeClips((CharacterAnimSet)target);
            EditorUtility.SetDirty(target);
            serializedObject.Update();
        }

        EditorGUILayout.HelpBox("槽位包含基础控制器与技能配方引用的全部片段，右侧为空时使用原片段。技能 Key 直接选择片段与混合配方；动作层蒙版与权重在下方配置，基础移动和持武器混合树保留在 Controller。", MessageType.Info);
        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.LabelField("原始片段", EditorStyles.boldLabel, GUILayout.MinWidth(80));
            EditorGUILayout.LabelField("使用片段", EditorStyles.boldLabel, GUILayout.MinWidth(80));
        }
        for (int i = 0; i < clips.arraySize; i++)
        {
            SerializedProperty entry = clips.GetArrayElementAtIndex(i);
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(true))
                    EditorGUILayout.PropertyField(entry.FindPropertyRelative("Original"), GUIContent.none, GUILayout.MinWidth(80));
                EditorGUILayout.PropertyField(entry.FindPropertyRelative("Replacement"), GUIContent.none, GUILayout.MinWidth(80));
            }
        }

        EditorGUILayout.Space();
        DrawPropertiesExcluding(serializedObject, "m_Script", "BaseController", "Clips");
        serializedObject.ApplyModifiedProperties();
        try { ((CharacterAnimSet)target).Validate(); }
        catch (InvalidOperationException error) { EditorGUILayout.HelpBox(error.Message, MessageType.Error); }
    }

    /// <summary>保留仍存在的槽位及其替换片段；新增槽位默认使用原片段，按名称排序便于编辑。</summary>
    public static void SynchronizeClips(CharacterAnimSet settings)
    {
        var previous = new Dictionary<AnimationClip, AnimationClip>();
        foreach (var binding in settings.Clips)
            if (binding.Original != null && !previous.ContainsKey(binding.Original))
                previous.Add(binding.Original, binding.Replacement);

        settings.Clips = settings.GetReferencedClips().Where(clip => clip != null)
                .OrderBy(clip => clip.name, StringComparer.Ordinal)
                .Select(clip => new CharacterAnimSet.ClipBinding
                {
                    Original = clip,
                    Replacement = previous.TryGetValue(clip, out var replacement) ? replacement : clip
                }).ToArray();
    }
}
