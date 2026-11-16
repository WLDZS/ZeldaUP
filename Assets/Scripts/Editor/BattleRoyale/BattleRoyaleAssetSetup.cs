using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Zelda.Editor.BattleRoyaleUI;

namespace Zelda.Editor.BattleRoyale
{
    /// <summary>四道具、原素材适配、HUD及地图的显式统一生成入口。</summary>
    public static class BattleRoyaleAssetSetup
    {
        [MenuItem("Tools/Zelda/大逃杀/生成全部首版资产")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new InvalidOperationException("请在脚本编译完成的编辑模式生成资产。");
            Scene active = SceneManager.GetActiveScene();
            UnityEngine.Object[] selection = Selection.objects;
            Scene stage = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(stage);
            string stagePath = "Temp/BattleRoyaleStage_" + Guid.NewGuid().ToString("N") + ".unity";
            string stageFile = Path.GetFullPath(Path.Combine(Application.dataPath, "../" + stagePath));
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(stageFile));
                if (!EditorSceneManager.SaveScene(stage, stagePath)) throw new IOException("无法保存独立临时工作场景。");
                BattleRoyaleItemImporter.Build();
                BattleRoyaleCueImporter.Build();
                BattleRoyaleAnimationSetup.Build();
                BattleRoyaleUIBuilder.Build();
                BattleRoyaleMapBuilder.Build();
            }
            finally
            {
                if (active.IsValid() && active.isLoaded) SceneManager.SetActiveScene(active);
                EditorSceneManager.CloseScene(stage, true);
                if (File.Exists(stageFile)) File.Delete(stageFile);
                Selection.objects = selection;
            }
        }
    }
}
