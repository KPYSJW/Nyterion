using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Nytherion.Editor
{
    /// <summary>
    /// 편집 모드 검증 중 로드된 일반 씬에 새로 생성된 루트 오브젝트를 정리하고,
    /// 검증 전 깨끗하던 씬의 dirty 상태를 가능한 한 복원합니다.
    /// </summary>
    public sealed class EditorSceneCleanupScope : IDisposable
    {
        private const int MaxCleanupPasses = 4;

        private static readonly MethodInfo ClearSceneDirtyMethod = typeof(EditorSceneManager).GetMethod(
            "ClearSceneDirty",
            BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic,
            null,
            new[] { typeof(Scene) },
            null);

        private readonly struct SceneSnapshot
        {
            public readonly Scene Scene;
            public readonly bool WasDirty;
            public readonly HashSet<GameObject> ExistingRoots;

            public SceneSnapshot(Scene scene, bool wasDirty, HashSet<GameObject> existingRoots)
            {
                Scene = scene;
                WasDirty = wasDirty;
                ExistingRoots = existingRoots;
            }
        }

        private readonly List<SceneSnapshot> snapshots = new List<SceneSnapshot>();
        private bool disposed;

        public EditorSceneCleanupScope()
        {
            int sceneCount = SceneManager.sceneCount;
            var rootBuffer = new List<GameObject>();

            for (int i = 0; i < sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (!scene.IsValid() || !scene.isLoaded || EditorSceneManager.IsPreviewScene(scene))
                {
                    continue;
                }

                rootBuffer.Clear();
                scene.GetRootGameObjects(rootBuffer);
                snapshots.Add(new SceneSnapshot(scene, scene.isDirty, new HashSet<GameObject>(rootBuffer)));
            }
        }

        public void Dispose()
        {
            if (disposed)
            {
                return;
            }
            disposed = true;

            var currentRoots = new List<GameObject>();

            for (int s = 0; s < snapshots.Count; s++)
            {
                SceneSnapshot snapshot = snapshots[s];
                if (!snapshot.Scene.IsValid() || !snapshot.Scene.isLoaded)
                {
                    continue;
                }

                // DestroyImmediate 중 OnDisable/OnDestroy에서 추가로 생성되는 루트까지 정리합니다.
                for (int pass = 0; pass < MaxCleanupPasses; pass++)
                {
                    currentRoots.Clear();
                    snapshot.Scene.GetRootGameObjects(currentRoots);

                    bool destroyedAny = false;
                    for (int i = currentRoots.Count - 1; i >= 0; i--)
                    {
                        GameObject root = currentRoots[i];
                        if (root == null || snapshot.ExistingRoots.Contains(root))
                        {
                            continue;
                        }

                        try
                        {
                            UnityEngine.Object.DestroyImmediate(root);
                            destroyedAny = true;
                        }
                        catch (Exception ex)
                        {
                            Debug.LogException(ex);
                        }
                    }

                    if (!destroyedAny)
                    {
                        break;
                    }
                }

                if (!snapshot.WasDirty && snapshot.Scene.isDirty)
                {
                    TryClearSceneDirty(snapshot.Scene);
                }
            }
        }

        private static void TryClearSceneDirty(Scene scene)
        {
            if (ClearSceneDirtyMethod == null || !scene.IsValid() || !scene.isLoaded)
            {
                return;
            }

            try
            {
                ClearSceneDirtyMethod.Invoke(null, new object[] { scene });
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
            }
        }
    }
}
