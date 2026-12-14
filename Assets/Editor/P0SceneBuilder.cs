using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace P0.EditorTools
{
    /// <summary>
    /// 一键生成 P0 战斗沙盒场景。整个场景只需要一个挂了 P0Bootstrap 的空物体，
    /// 房间、玩家、盾卫、神龛、相机全部在运行时生成。
    /// </summary>
    public static class P0SceneBuilder
    {
        private const string ScenePath = "Assets/Scenes/P0_Boot.unity";

        [MenuItem("Tools/P0/生成 P0 战斗沙盒场景", false, 0)]
        public static void CreateScene()
        {
            BuildScene(true);
        }

        [MenuItem("Tools/P0/生成并直接 Play", false, 1)]
        public static void CreateAndPlay()
        {
            if (BuildScene(true))
                EditorApplication.isPlaying = true;
        }

        /// <summary>命令行入口：Unity -batchmode -executeMethod P0.EditorTools.P0SceneBuilder.CreateSceneBatch</summary>
        public static void CreateSceneBatch()
        {
            if (!BuildScene(false))
                EditorApplication.Exit(2);
            else
                EditorApplication.Exit(0);
        }

        private static bool BuildScene(bool interactive)
        {
            if (interactive && File.Exists(ScenePath) &&
                !EditorUtility.DisplayDialog("P0", "P0_Boot.unity 已存在，要覆盖吗？", "覆盖", "取消"))
                return false;

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var bootstrapGo = new GameObject("P0 Bootstrap");
            bootstrapGo.AddComponent<P0Bootstrap>();

            if (!Directory.Exists("Assets/Scenes"))
                Directory.CreateDirectory("Assets/Scenes");

            if (!EditorSceneManager.SaveScene(scene, ScenePath))
            {
                Debug.LogError("P0 场景保存失败：" + ScenePath);
                return false;
            }
            AssetDatabase.Refresh();
            AddToBuildSettings();

            Debug.Log("P0_SCENE_OK " + ScenePath);
            if (interactive)
            {
                EditorUtility.DisplayDialog("P0 沙盒已生成",
                    "场景：" + ScenePath + "\n\n按 Play 开始。\n\nF1 调参面板 / F2 调试信息 / Tab 锁定 / R 回神龛 / Esc 释放鼠标。",
                    "好");
            }
            return true;
        }

        private static void AddToBuildSettings()
        {
            var scenes = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            foreach (EditorBuildSettingsScene s in scenes)
            {
                if (s.path == ScenePath)
                    return;
            }
            scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
