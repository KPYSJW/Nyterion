using System;
using System.Collections.Generic;
using System.Reflection;
using Nytherion.Core.Data;
using UnityEditor;
using UnityEngine;

namespace Nytherion.Editor
{
    /// <summary>설정에서 선택한 해상도를 에디터의 Game 뷰에도 미리보기하고 창 크기에 맞게 배율을 조정합니다.</summary>
    [InitializeOnLoad]
    public static class SettingsResolutionPreview
    {
        private const string PreviousSizeKey = "Nytherion.Settings.PreviousGameViewSize";
        private const string PreviewLabel = "Nytherion 설정 미리보기";
        private const float DefaultRenderWidth = 1920f;
        private const float DefaultRenderHeight = 1080f;
        private const float FallbackToolbarHeight = 21f;
        private const float ResizeEpsilon = 0.5f;
        private const int MaxStartupRetries = 10;

        private static bool reflectionInitialized;
        private static Type gameViewType;
        private static PropertyInfo selectedSizeIndexProp;
        private static MethodInfo onSizeSelectedMethod;
        private static FieldInfo zoomAreaField;
        private static PropertyInfo viewInWindowProp;
        private static PropertyInfo targetSizeProp;
        private static PropertyInfo minScaleProp;
        private static MethodInfo zoomAreaSetTransformMethod;
        private static PropertyInfo zoomAreaRectProp;

        private static readonly Dictionary<int, Vector3> LastFittedWindowState = new Dictionary<int, Vector3>();
        private static readonly List<EditorWindow> TrackedViews = new List<EditorWindow>();
        private static int lastAppliedWidth;
        private static int lastAppliedHeight;
        private static int startupRetryCount;
        private static bool isDelayCallScheduled;

        static SettingsResolutionPreview()
        {
            UserSettings.ResolutionApplied += Apply;
            EditorApplication.playModeStateChanged += HandlePlayModeStateChanged;
            EditorApplication.update += WatchGameViewResize;
        }

        /// <summary>
        /// 렌더 해상도 전체가 Game 뷰 표시 영역 안에 16:9(원래 비율) 그대로 들어오는 최대 배율을 계산합니다.
        /// </summary>
        public static float CalculateFitScale(
            float viewportWidthPoints,
            float viewportHeightPoints,
            float renderWidthPixels,
            float renderHeightPixels,
            float pixelsPerPoint)
        {
            if (viewportWidthPoints <= 0f || viewportHeightPoints <= 0f ||
                renderWidthPixels <= 0f || renderHeightPixels <= 0f ||
                pixelsPerPoint <= 0f)
            {
                return 0f;
            }

            float viewportWidthPixels = viewportWidthPoints * pixelsPerPoint;
            float viewportHeightPixels = viewportHeightPoints * pixelsPerPoint;
            return Mathf.Min(viewportWidthPixels / renderWidthPixels, viewportHeightPixels / renderHeightPixels);
        }

        private static void HandlePlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredEditMode)
            {
                LastFittedWindowState.Clear();
                TrackedViews.Clear();
                startupRetryCount = 0;
                isDelayCallScheduled = false;
                Restore();
            }
            else if (state == PlayModeStateChange.EnteredPlayMode)
            {
                LastFittedWindowState.Clear();
                startupRetryCount = 0;
                ScheduleFitAll(forceRefit: true);
            }
        }

        private static void EnsureReflectionCache()
        {
            if (reflectionInitialized) return;
            reflectionInitialized = true;

            Assembly editorAssembly = typeof(EditorWindow).Assembly;
            gameViewType = editorAssembly.GetType("UnityEditor.GameView");
            if (gameViewType == null) return;

            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            selectedSizeIndexProp = gameViewType.GetProperty("selectedSizeIndex", flags);
            onSizeSelectedMethod = gameViewType.GetMethod("OnSizeSelected", flags);
            zoomAreaField = gameViewType.GetField("m_ZoomArea", flags);
            viewInWindowProp = gameViewType.GetProperty("viewInWindow", flags);
            targetSizeProp = gameViewType.GetProperty("targetSize", flags);
            minScaleProp = gameViewType.GetProperty("minScale", flags);
        }

        private static void EnsureZoomAreaCache(object zoomArea)
        {
            if (zoomArea == null) return;
            if (zoomAreaSetTransformMethod == null)
            {
                zoomAreaSetTransformMethod = zoomArea.GetType().GetMethod(
                    "SetTransform",
                    new[] { typeof(Vector2), typeof(Vector2) });
            }
            if (zoomAreaRectProp == null)
            {
                zoomAreaRectProp = zoomArea.GetType().GetProperty(
                    "rect",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            }
        }

        private static void RefreshTrackedViews()
        {
            TrackedViews.Clear();
            EnsureReflectionCache();
            if (gameViewType == null) return;
            foreach (UnityEngine.Object obj in Resources.FindObjectsOfTypeAll(gameViewType))
            {
                if (obj is EditorWindow window && window != null)
                {
                    TrackedViews.Add(window);
                }
            }
        }

        private static void ScheduleFitAll(bool forceRefit)
        {
            if (forceRefit)
            {
                LastFittedWindowState.Clear();
            }
            if (isDelayCallScheduled) return;
            isDelayCallScheduled = true;
            EditorApplication.delayCall += RunScheduledFit;
        }

        private static void RunScheduledFit()
        {
            isDelayCallScheduled = false;
            if (!EditorApplication.isPlaying) return;

            RefreshTrackedViews();
            bool anyNeedsRetry = false;
            for (int i = 0; i < TrackedViews.Count; i++)
            {
                EditorWindow view = TrackedViews[i];
                if (view == null) continue;
                if (!TryFitGameView(view, forceRefit: true))
                {
                    anyNeedsRetry = true;
                }
            }

            if ((TrackedViews.Count == 0 || anyNeedsRetry) && startupRetryCount < MaxStartupRetries)
            {
                startupRetryCount++;
                ScheduleFitAll(forceRefit: false);
            }
        }

        private static void WatchGameViewResize()
        {
            if (!EditorApplication.isPlaying) return;
            if (TrackedViews.Count == 0)
            {
                RefreshTrackedViews();
                if (TrackedViews.Count == 0) return;
            }

            float ppp = EditorGUIUtility.pixelsPerPoint;
            for (int i = TrackedViews.Count - 1; i >= 0; i--)
            {
                EditorWindow view = TrackedViews[i];
                if (view == null)
                {
                    TrackedViews.RemoveAt(i);
                    continue;
                }

                Vector2 winSize = view.position.size;
                if (winSize.x <= 0f || winSize.y <= 0f) continue;

                int id = view.GetInstanceID();
                Vector3 currentState = new Vector3(winSize.x, winSize.y, ppp);
                if (LastFittedWindowState.TryGetValue(id, out Vector3 prevState) &&
                    Mathf.Abs(prevState.x - currentState.x) < ResizeEpsilon &&
                    Mathf.Abs(prevState.y - currentState.y) < ResizeEpsilon &&
                    Mathf.Abs(prevState.z - currentState.z) < 0.001f)
                {
                    continue;
                }

                TryFitGameView(view, forceRefit: false);
            }
        }

        private static bool TryFitGameView(EditorWindow view, bool forceRefit)
        {
            try
            {
                EnsureReflectionCache();
                if (gameViewType == null || zoomAreaField == null)
                {
                    throw new MissingFieldException("UnityEditor.GameView", "m_ZoomArea");
                }

                object zoomArea = zoomAreaField.GetValue(view);
                if (zoomArea == null)
                {
                    return false;
                }

                EnsureZoomAreaCache(zoomArea);
                if (zoomAreaSetTransformMethod == null)
                {
                    throw new MissingMethodException(zoomArea.GetType().FullName, "SetTransform");
                }

                Vector2 viewportPoints = GetViewportSizePoints(view, zoomArea);
                if (viewportPoints.x <= 1f || viewportPoints.y <= 1f)
                {
                    return false;
                }

                Vector2 renderPixels = GetRenderSizePixels(view);
                float ppp = Mathf.Max(0.1f, EditorGUIUtility.pixelsPerPoint);
                float scale = CalculateFitScale(viewportPoints.x, viewportPoints.y, renderPixels.x, renderPixels.y, ppp);
                if (scale <= 0f && minScaleProp != null)
                {
                    scale = Convert.ToSingle(minScaleProp.GetValue(view));
                }
                if (scale <= 0f)
                {
                    return false;
                }

                int id = view.GetInstanceID();
                Vector2 winSize = view.position.size;
                Vector3 currentState = new Vector3(winSize.x, winSize.y, ppp);
                if (!forceRefit &&
                    LastFittedWindowState.TryGetValue(id, out Vector3 prevState) &&
                    Mathf.Abs(prevState.x - currentState.x) < ResizeEpsilon &&
                    Mathf.Abs(prevState.y - currentState.y) < ResizeEpsilon &&
                    Mathf.Abs(prevState.z - currentState.z) < 0.001f)
                {
                    return true;
                }

                zoomAreaSetTransformMethod.Invoke(zoomArea, new object[] { Vector2.zero, Vector2.one * scale });
                LastFittedWindowState[id] = currentState;
                view.Repaint();
                return true;
            }
            catch (Exception error)
            {
                Debug.LogWarning("[설정] Game 뷰 창 맞춤 배율 적용 실패: " + error.Message);
                return true;
            }
        }

        private static Vector2 GetViewportSizePoints(EditorWindow view, object zoomArea)
        {
            if (viewInWindowProp != null)
            {
                Rect rect = (Rect)viewInWindowProp.GetValue(view);
                if (rect.width > 1f && rect.height > 1f)
                {
                    return rect.size;
                }
            }

            if (zoomAreaRectProp != null)
            {
                Rect rect = (Rect)zoomAreaRectProp.GetValue(zoomArea);
                if (rect.width > 1f && rect.height > 1f)
                {
                    return rect.size;
                }
            }

            Vector2 fallback = view.position.size;
            float toolbarHeight = EditorStyles.toolbar != null && EditorStyles.toolbar.fixedHeight > 0f
                ? EditorStyles.toolbar.fixedHeight
                : FallbackToolbarHeight;
            return new Vector2(fallback.x, Mathf.Max(0f, fallback.y - toolbarHeight));
        }

        private static Vector2 GetRenderSizePixels(EditorWindow view)
        {
            if (targetSizeProp != null)
            {
                Vector2 size = (Vector2)targetSizeProp.GetValue(view);
                if (size.x > 0f && size.y > 0f)
                {
                    return size;
                }
            }

            if (lastAppliedWidth > 0 && lastAppliedHeight > 0)
            {
                return new Vector2(lastAppliedWidth, lastAppliedHeight);
            }

            return new Vector2(DefaultRenderWidth, DefaultRenderHeight);
        }

        private static void Apply(int width, int height)
        {
            lastAppliedWidth = width;
            lastAppliedHeight = height;
            if (!EditorApplication.isPlayingOrWillChangePlaymode) return;
            try
            {
                EnsureReflectionCache();
                if (gameViewType == null || selectedSizeIndexProp == null) return;

                EditorWindow view = EditorWindow.GetWindow(gameViewType);
                if (SessionState.GetInt(PreviousSizeKey, -1) < 0)
                    SessionState.SetInt(PreviousSizeKey, (int)selectedSizeIndexProp.GetValue(view));

                Type sizesType = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameViewSizes");
                object sizes = typeof(ScriptableSingleton<>).MakeGenericType(sizesType)
                    .GetProperty("instance").GetValue(null);
                object groupType = sizesType.GetProperty("currentGroupType").GetValue(sizes);
                object group = sizesType.GetMethod("GetGroup").Invoke(sizes, new[] { groupType });
                Type groupClass = group.GetType();
                int count = (int)groupClass.GetMethod("GetBuiltinCount").Invoke(group, null) +
                    (int)groupClass.GetMethod("GetCustomCount").Invoke(group, null);
                MethodInfo getSize = groupClass.GetMethod("GetGameViewSize");
                object size = null;
                int index;
                for (index = 0; index < count; index++)
                {
                    object candidate = getSize.Invoke(group, new object[] { index });
                    if ((string)candidate.GetType().GetProperty("baseText").GetValue(candidate) == PreviewLabel)
                    {
                        size = candidate;
                        break;
                    }
                }
                if (size == null)
                {
                    Type sizeType = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameViewSize");
                    Type kind = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameViewSizeType");
                    size = Activator.CreateInstance(sizeType,
                        new[] { Enum.ToObject(kind, 1), (object)width, height, PreviewLabel });
                    groupClass.GetMethod("AddCustomSize").Invoke(group, new[] { size });
                }
                else
                {
                    size.GetType().GetProperty("width").SetValue(size, width);
                    size.GetType().GetProperty("height").SetValue(size, height);
                }
                selectedSizeIndexProp.SetValue(view, index);
                onSizeSelectedMethod?.Invoke(view, new object[] { index, null });
                view.Repaint();

                startupRetryCount = 0;
                ScheduleFitAll(forceRefit: true);
            }
            catch (Exception error)
            {
                Debug.LogWarning("[설정] Game 뷰 미리보기 변경 실패: " + error.Message);
            }
        }

        private static void Restore()
        {
            int index = SessionState.GetInt(PreviousSizeKey, -1);
            if (index < 0) return;
            SessionState.EraseInt(PreviousSizeKey);
            try
            {
                EnsureReflectionCache();
                if (gameViewType == null || selectedSizeIndexProp == null) return;
                foreach (UnityEngine.Object view in Resources.FindObjectsOfTypeAll(gameViewType))
                {
                    selectedSizeIndexProp.SetValue(view, index);
                    ((EditorWindow)view).Repaint();
                }
            }
            catch (Exception error)
            {
                Debug.LogWarning("[설정] Game 뷰 크기 복원 실패: " + error.Message);
            }
        }
    }
}
