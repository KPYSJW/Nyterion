using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Nytherion.Editor
{
    [InitializeOnLoad]
    public static class Batch5SceneHelper
    {
        private const string OutputDir = "output/batch5";
        private const string ReloadRequestPath = OutputDir + "/reload-gamescene.request";
        private const string ReloadResultPath = OutputDir + "/reload-gamescene.txt";
        private const string ScenePath = "Assets/Scenes/GameScene.unity";

        static Batch5SceneHelper() => EditorApplication.update += Update;

        private static void Update()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            if (!File.Exists(ReloadRequestPath)) return;
            File.Delete(ReloadRequestPath);

            Directory.CreateDirectory(OutputDir);
            try
            {
                Scene reopened = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                bool hasFireStormHit = reopened.GetRootGameObjects().Any(g => g.name == "FireStormHit");
                File.WriteAllText(
                    ReloadResultPath,
                    $"OK path={reopened.path} isDirty={reopened.isDirty} hasFireStormHit={hasFireStormHit}",
                    Encoding.UTF8);
            }
            catch (Exception ex)
            {
                File.WriteAllText(ReloadResultPath, "FAIL " + ex, Encoding.UTF8);
                Debug.LogException(ex);
            }
        }
    }
}
