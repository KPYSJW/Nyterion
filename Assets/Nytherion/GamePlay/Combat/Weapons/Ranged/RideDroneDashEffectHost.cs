using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Nytherion.GamePlay.Combat
{
    /// <summary>
    /// 탑승 드론 전용 대시 출발 분사(DashBurst)와 잔상(DashGhost)을 월드 고정으로 풀링 재생합니다.
    /// SortingGroup(P-2, Y=-10000)을 사용해 그림자보다 앞, 드론 몸체·캐릭터보다 뒤에서
    /// 출발 분사 < 이전 잔상 < 나중 잔상 순서를 방향과 무관하게 보장합니다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RideDroneDashEffectHost : MonoBehaviour
    {
        private sealed class ActiveEffect
        {
            public GameObject Obj;
            public SpriteRenderer Renderer;
            public Sprite[] Frames;
            public float FrameDuration;
            public float Elapsed;
            public bool IsBurst;
            public int SortingOrder;
        }

        private const float FixedAnchorY = -10000f;

        private SortingGroup sortingGroup;
        private Material spriteMaterial;
        private readonly List<ActiveEffect> activeEffects = new List<ActiveEffect>(16);
        private readonly Stack<ActiveEffect> inactivePool = new Stack<ActiveEffect>(16);
        private int nextChildSortingOrder;

        public int ActiveBurstCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < activeEffects.Count; i++)
                {
                    if (activeEffects[i].IsBurst) count++;
                }
                return count;
            }
        }

        public int ActiveGhostCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < activeEffects.Count; i++)
                {
                    if (!activeEffects[i].IsBurst) count++;
                }
                return count;
            }
        }

        public int TotalActiveCount => activeEffects.Count;
        public string LastBurstSpriteName { get; private set; }
        public string LastGhostSpriteName { get; private set; }
        public int LastBurstSortingOrder { get; private set; }
        public int LastGhostSortingOrder { get; private set; }

        public static RideDroneDashEffectHost Create(SceneReferenceAnchor anchor, Material sharedSpriteMaterial)
        {
            GameObject hostObj = new GameObject("RideDroneDashEffectHost");
            hostObj.transform.position = new Vector3(0f, FixedAnchorY, 0f);
            hostObj.transform.rotation = Quaternion.identity;
            hostObj.transform.localScale = Vector3.one;
            if (anchor.TargetScene.IsValid() && hostObj.scene != anchor.TargetScene)
            {
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(hostObj, anchor.TargetScene);
            }

            RideDroneDashEffectHost host = hostObj.AddComponent<RideDroneDashEffectHost>();
            host.spriteMaterial = sharedSpriteMaterial;
            host.EnsureSortingGroup();
            return host;
        }

        public readonly struct SceneReferenceAnchor
        {
            public readonly UnityEngine.SceneManagement.Scene TargetScene;

            public SceneReferenceAnchor(UnityEngine.SceneManagement.Scene scene)
            {
                TargetScene = scene;
            }
        }

        public void SyncGroupSorting(int sortingLayerId, int playerSortingOrder)
        {
            EnsureSortingGroup();
            sortingGroup.sortingLayerID = sortingLayerId;
            // 드론 Back(P-1), Player(P), Front(P+1)보다 뒤, Shadow(P-2, Y=playerY)보다 앞(Y=-10000)
            sortingGroup.sortingOrder = playerSortingOrder - 2;
        }

        public void SpawnBurst(
            Vector3 worldPosition,
            Vector2 moveDirection,
            Sprite[] frames,
            float frameDuration,
            int sortingLayerId,
            int playerSortingOrder)
        {
            if (frames == null || frames.Length == 0 || frames[0] == null) return;
            SyncGroupSorting(sortingLayerId, playerSortingOrder);

            Vector2 dir = moveDirection.sqrMagnitude > 0.0001f ? moveDirection.normalized : Vector2.right;
            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;

            ActiveEffect entry = RentEffect();
            entry.IsBurst = true;
            entry.Frames = frames;
            entry.FrameDuration = Mathf.Max(0.01f, frameDuration);
            entry.Elapsed = 0f;
            entry.SortingOrder = AllocateChildOrder();

            Transform t = entry.Obj.transform;
            t.position = new Vector3(worldPosition.x, worldPosition.y, 0f);
            t.rotation = Quaternion.AngleAxis(angle, Vector3.forward);
            t.localScale = Vector3.one;

            SpriteRenderer sr = entry.Renderer;
            sr.sprite = frames[0];
            sr.color = Color.white;
            sr.flipX = false;
            sr.flipY = dir.x < 0f;
            sr.sortingLayerID = sortingLayerId;
            sr.sortingOrder = entry.SortingOrder;
            sr.enabled = true;
            entry.Obj.SetActive(true);

            activeEffects.Add(entry);
            LastBurstSpriteName = frames[0].name;
            LastBurstSortingOrder = entry.SortingOrder;
        }

        public void SpawnGhost(
            Vector3 worldPosition,
            bool flipX,
            Sprite[] frames,
            float frameDuration,
            int sortingLayerId,
            int playerSortingOrder)
        {
            if (frames == null || frames.Length == 0 || frames[0] == null) return;
            SyncGroupSorting(sortingLayerId, playerSortingOrder);

            ActiveEffect entry = RentEffect();
            entry.IsBurst = false;
            entry.Frames = frames;
            entry.FrameDuration = Mathf.Max(0.01f, frameDuration);
            entry.Elapsed = 0f;
            entry.SortingOrder = AllocateChildOrder();

            Transform t = entry.Obj.transform;
            t.position = new Vector3(worldPosition.x, worldPosition.y, 0f);
            t.rotation = Quaternion.identity;
            t.localScale = Vector3.one;

            SpriteRenderer sr = entry.Renderer;
            sr.sprite = frames[0];
            sr.color = Color.white;
            sr.flipX = flipX;
            sr.flipY = false;
            sr.sortingLayerID = sortingLayerId;
            sr.sortingOrder = entry.SortingOrder;
            sr.enabled = true;
            entry.Obj.SetActive(true);

            activeEffects.Add(entry);
            LastGhostSpriteName = frames[0].name;
            LastGhostSortingOrder = entry.SortingOrder;
        }

        public void ClearAll()
        {
            for (int i = activeEffects.Count - 1; i >= 0; i--)
            {
                ReturnEffect(activeEffects[i]);
            }
            activeEffects.Clear();
            nextChildSortingOrder = 0;
        }

        public void Step(float deltaTime)
        {
            if (deltaTime <= 0f || activeEffects.Count == 0) return;

            for (int i = activeEffects.Count - 1; i >= 0; i--)
            {
                ActiveEffect entry = activeEffects[i];
                entry.Elapsed += deltaTime;
                int frameIndex = Mathf.FloorToInt(entry.Elapsed / entry.FrameDuration);
                if (frameIndex >= entry.Frames.Length)
                {
                    ReturnEffect(entry);
                    activeEffects.RemoveAt(i);
                    continue;
                }

                Sprite nextSprite = entry.Frames[frameIndex];
                if (nextSprite != null && entry.Renderer.sprite != nextSprite)
                {
                    entry.Renderer.sprite = nextSprite;
                }
            }

            if (activeEffects.Count == 0)
            {
                nextChildSortingOrder = 0;
            }
        }

        private void Update()
        {
            // 일시정지 시 대시 잔상과 출발 분사가 화면에 남지 않도록 즉시 정리합니다.
            if (Time.timeScale <= 0f)
            {
                if (activeEffects.Count > 0) ClearAll();
                return;
            }

            Step(Time.deltaTime);
        }

        private int AllocateChildOrder()
        {
            if (nextChildSortingOrder > 30000)
            {
                nextChildSortingOrder = 0;
            }
            return nextChildSortingOrder++;
        }

        private ActiveEffect RentEffect()
        {
            if (inactivePool.Count > 0)
            {
                return inactivePool.Pop();
            }

            GameObject obj = new GameObject("DashEffectSprite");
            obj.transform.SetParent(transform, false);
            SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();
            if (spriteMaterial != null) sr.sharedMaterial = spriteMaterial;
            sr.color = Color.white;
            obj.SetActive(false);

            return new ActiveEffect
            {
                Obj = obj,
                Renderer = sr
            };
        }

        private void ReturnEffect(ActiveEffect entry)
        {
            if (entry == null || entry.Obj == null) return;
            entry.Frames = null;
            entry.Elapsed = 0f;
            if (entry.Renderer != null)
            {
                entry.Renderer.sprite = null;
                entry.Renderer.enabled = false;
            }
            entry.Obj.SetActive(false);
            inactivePool.Push(entry);
        }

        private void EnsureSortingGroup()
        {
            if (sortingGroup == null)
            {
                sortingGroup = GetComponent<SortingGroup>();
                if (sortingGroup == null) sortingGroup = gameObject.AddComponent<SortingGroup>();
            }
            sortingGroup.sortAtRoot = true;
        }

        private void OnDisable()
        {
            ClearAll();
        }
    }
}
