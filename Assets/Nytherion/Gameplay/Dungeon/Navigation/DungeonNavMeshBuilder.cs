using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using NavMeshPlus.Components;
using NavMeshPlus.Extensions;
public class DungeonNavMeshBuilder : MonoBehaviour
{
    [SerializeField] private NavMeshSurface navMeshSurface;
    [SerializeField] private NavMeshSurface batNavMeshSurface;
    [SerializeField] private NavMeshSurface mediumNavMeshSurface;
    [SerializeField] private NavMeshSurface largeNavMeshSurface;
    [SerializeField] private NavMeshSurface bossNavMeshSurface;
    [SerializeField] private CollectSources2d collectSources2D;
    [SerializeField, Min(0f)] private float runtimeRebuildDelay = 0.1f;

    private Coroutine runtimeUpdate;
    private bool rebuildRequested;
    private bool buildingDungeon;
    private AsyncOperation activeOperation;
    private NavMeshData activeData;

    private void Reset()
    {
        navMeshSurface=GetComponent<NavMeshSurface>();
        collectSources2D=GetComponent<CollectSources2d>();
        
    }

    public IEnumerator RebuildNavMeshCoroutine(System.Action<float> onProgress = null)
    {
        BeginDungeonBuild();
        if (navMeshSurface == null)
        {
            buildingDungeon = false;
            Debug.LogError("[DungeonNavMeshBuilder] NavMeshSurface reference is missing.");
            yield break;
        }
        try
        {
            yield return null;
            // Loading transitions pause simulation; FixedUpdate does not run at timeScale zero.
            if (Time.timeScale > 0f)
                yield return new WaitForFixedUpdate();
            else
                yield return null;
            Physics2D.SyncTransforms();

            List<NavMeshSurface> surfaces = GetActiveSurfaces();
            int total = surfaces.Count;
            for (int i = 0; i < total; i++)
            {
                NavMeshSurface surface = surfaces[i];
                if (surface == null || !surface.isActiveAndEnabled) continue;

                // Spread source collection across frames so loading animation stays responsive.
                yield return null;
                surface.hideEditorLogs = true;
                activeOperation = surface.BuildNavMeshAsync();
                activeData = surface.navMeshData;
                if (activeOperation != null)
                {
                    yield return activeOperation;
                }
                activeOperation = null;
                activeData = null;

                onProgress?.Invoke((i + 1f) / total);
            }
        }
        finally
        {
            activeOperation = null;
            activeData = null;
            buildingDungeon = false;
        }
    }

    public void RebuildNow()
    {
        if (navMeshSurface == null)
        {
            Debug.LogError("[DungeonNavMeshBuilder] NavMeshSurface reference is missing.");
            return;
        }
        BeginDungeonBuild();
        try
        {
            Physics2D.SyncTransforms();
            BuildNavMeshes();
        }
        finally { buildingDungeon = false; }
    }

    public void BeginDungeonBuild()
    {
        CancelPendingUpdates();
        buildingDungeon = true;
    }

    public void RequestRebuild()
    {
        if (!isActiveAndEnabled || buildingDungeon || navMeshSurface == null) return;
        rebuildRequested = true;
        if (runtimeUpdate == null) runtimeUpdate = StartCoroutine(UpdateRuntimeNavMeshes());
    }

    private IEnumerator UpdateRuntimeNavMeshes()
    {
        try
        {
            while (rebuildRequested)
            {
                // All breaks in this window share a single batch. Requests during a build
                // remain dirty and trigger another batch after the in-flight operation finishes.
                yield return new WaitForSecondsRealtime(Mathf.Max(0f, runtimeRebuildDelay));
                rebuildRequested = false;
                Physics2D.SyncTransforms();
                foreach (NavMeshSurface surface in GetActiveSurfaces())
                {
                    // Source collection is synchronous even for an async bake. Spread it
                    // across frames instead of collecting all five agent types in one frame.
                    yield return null;
                    if (surface == null || !surface.isActiveAndEnabled) continue;
                    surface.hideEditorLogs = true;
                    activeOperation = surface.navMeshData != null
                        ? surface.UpdateNavMesh(surface.navMeshData)
                        : surface.BuildNavMeshAsync();
                    activeData = surface.navMeshData;
                    if (activeOperation != null) yield return activeOperation;
                    activeOperation = null;
                    activeData = null;
                }
            }
        }
        finally
        {
            runtimeUpdate = null;
            activeOperation = null;
            activeData = null;
        }
    }

    private List<NavMeshSurface> GetActiveSurfaces()
    {
        var surfaces = new List<NavMeshSurface>();
        var unique = new HashSet<NavMeshSurface>();
        foreach (var surface in new[] { navMeshSurface, batNavMeshSurface, mediumNavMeshSurface, largeNavMeshSurface, bossNavMeshSurface })
            if (surface != null && surface.isActiveAndEnabled && unique.Add(surface)) surfaces.Add(surface);
        return surfaces;
    }

    private void BuildNavMeshes()
    {
        foreach (var surface in GetActiveSurfaces())
        {
            surface.hideEditorLogs = true;
            surface.BuildNavMesh();
        }
    }

    private void CancelPendingUpdates()
    {
        rebuildRequested = false;
        if (activeData != null && activeOperation != null && !activeOperation.isDone)
            NavMeshBuilder.Cancel(activeData);
        if (runtimeUpdate != null) StopCoroutine(runtimeUpdate);
        runtimeUpdate = null;
        activeOperation = null;
        activeData = null;
    }

    private void OnDisable()
    {
        CancelPendingUpdates();
        buildingDungeon = false;
    }
}
