using UnityEngine;

namespace Nytherion.GamePlay.Combat
{
    /// <summary>
    /// 회전 총열 과열 시 양쪽 총구에서 피어오르는 연기를 고정 버퍼로 관리합니다.
    /// 월드 좌표에 머물며 드론을 따라오지 않고 회전시키지 않습니다. 매 프레임 GC 할당을 발생시키지 않습니다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ValkyrieHeatSmokeHost : MonoBehaviour
    {
        public const int MaxSmokePuffs = 32;
        public const float DefaultDuration = 0.63f;
        public const float DefaultRiseDistance = 0.35f;
        public const int FramesPerSet = 7;

        private struct SmokeSlot
        {
            public bool Active;
            public GameObject Obj;
            public SpriteRenderer Renderer;
            public Sprite[] Frames;
            public int FrameStartIndex;
            public int FrameCount;
            public Vector3 Position;
            public float Elapsed;
            public float Duration;
            public float RiseSpeed;
        }

        private readonly SmokeSlot[] slots = new SmokeSlot[MaxSmokePuffs];
        private Material spriteMaterial;
        private int nextCursor;
        private int activeCount;
        private int totalSpawnedCount;

        public int ActiveCount => activeCount;
        public int TotalSpawnedCount => totalSpawnedCount;

        public static ValkyrieHeatSmokeHost Create(UnityEngine.SceneManagement.Scene targetScene, Material sharedSpriteMaterial)
        {
            GameObject hostObj = new GameObject("ValkyrieHeatSmokeHost");
            hostObj.transform.position = Vector3.zero;
            hostObj.transform.rotation = Quaternion.identity;
            hostObj.transform.localScale = Vector3.one;
            if (targetScene.IsValid() && hostObj.scene != targetScene)
            {
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(hostObj, targetScene);
            }

            ValkyrieHeatSmokeHost host = hostObj.AddComponent<ValkyrieHeatSmokeHost>();
            host.spriteMaterial = sharedSpriteMaterial;
            return host;
        }

        public void SpawnSmoke(
            Vector3 worldPosition,
            Sprite[] allFrames,
            int setIndex,
            int sortingLayerId,
            int sortingOrder,
            float duration = DefaultDuration,
            float riseDistance = DefaultRiseDistance)
        {
            if (allFrames == null || allFrames.Length == 0) return;

            int frameStart = 0;
            int frameCount = allFrames.Length;
            if (allFrames.Length >= FramesPerSet * 2)
            {
                frameStart = (setIndex & 1) * FramesPerSet;
                frameCount = FramesPerSet;
            }
            else if (allFrames.Length >= FramesPerSet)
            {
                frameStart = 0;
                frameCount = FramesPerSet;
            }

            Sprite firstSprite = allFrames[frameStart];
            if (firstSprite == null) return;

            int index = AllocateSlotIndex();
            EnsureSlotObject(index);

            float safeDuration = Mathf.Max(0.05f, duration);
            ref SmokeSlot slot = ref slots[index];
            if (!slot.Active) activeCount++;
            slot.Active = true;
            slot.Frames = allFrames;
            slot.FrameStartIndex = frameStart;
            slot.FrameCount = frameCount;
            slot.Position = new Vector3(worldPosition.x, worldPosition.y, 0f);
            slot.Elapsed = 0f;
            slot.Duration = safeDuration;
            slot.RiseSpeed = riseDistance / safeDuration;

            slot.Obj.transform.position = slot.Position;
            slot.Obj.transform.rotation = Quaternion.identity;
            slot.Obj.transform.localScale = Vector3.one;

            slot.Renderer.sprite = firstSprite;
            slot.Renderer.color = Color.white;
            slot.Renderer.sortingLayerID = sortingLayerId;
            slot.Renderer.sortingOrder = sortingOrder;
            slot.Renderer.enabled = true;
            slot.Obj.SetActive(true);
            totalSpawnedCount++;
        }

        public void Step(float deltaTime)
        {
            if (deltaTime <= 0f || activeCount <= 0) return;

            for (int i = 0; i < MaxSmokePuffs; i++)
            {
                ref SmokeSlot slot = ref slots[i];
                if (!slot.Active) continue;

                slot.Elapsed += deltaTime;
                if (slot.Elapsed >= slot.Duration)
                {
                    DeactivateSlot(ref slot);
                    continue;
                }

                slot.Position.y += slot.RiseSpeed * deltaTime;
                slot.Obj.transform.position = slot.Position;

                if (slot.Frames != null && slot.FrameCount > 0)
                {
                    float progress = Mathf.Clamp01(slot.Elapsed / slot.Duration);
                    int localIdx = Mathf.Min(slot.FrameCount - 1, Mathf.FloorToInt(progress * slot.FrameCount));
                    int globalIdx = slot.FrameStartIndex + localIdx;
                    if (globalIdx >= 0 && globalIdx < slot.Frames.Length)
                    {
                        Sprite nextSprite = slot.Frames[globalIdx];
                        if (nextSprite != null && slot.Renderer.sprite != nextSprite)
                        {
                            slot.Renderer.sprite = nextSprite;
                        }
                    }
                }
            }
        }

        public void ClearAll()
        {
            for (int i = 0; i < MaxSmokePuffs; i++)
            {
                if (slots[i].Active)
                {
                    DeactivateSlot(ref slots[i]);
                }
            }
            activeCount = 0;
        }

        public void ResetStats()
        {
            totalSpawnedCount = 0;
        }

        private void Update()
        {
            if (Time.timeScale <= 0f) return;
            Step(Time.deltaTime);
        }

        private int AllocateSlotIndex()
        {
            for (int i = 0; i < MaxSmokePuffs; i++)
            {
                int idx = (nextCursor + i) % MaxSmokePuffs;
                if (!slots[idx].Active)
                {
                    nextCursor = (idx + 1) % MaxSmokePuffs;
                    return idx;
                }
            }

            int oldestIdx = 0;
            float maxElapsed = -1f;
            for (int i = 0; i < MaxSmokePuffs; i++)
            {
                if (slots[i].Elapsed > maxElapsed)
                {
                    maxElapsed = slots[i].Elapsed;
                    oldestIdx = i;
                }
            }
            nextCursor = (oldestIdx + 1) % MaxSmokePuffs;
            return oldestIdx;
        }

        private void EnsureSlotObject(int index)
        {
            if (slots[index].Obj != null) return;
            GameObject obj = new GameObject("HeatSmoke");
            obj.transform.SetParent(transform, false);
            SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();
            if (spriteMaterial != null) sr.sharedMaterial = spriteMaterial;
            sr.color = Color.white;
            obj.SetActive(false);
            slots[index].Obj = obj;
            slots[index].Renderer = sr;
        }

        private void DeactivateSlot(ref SmokeSlot slot)
        {
            if (!slot.Active) return;
            slot.Active = false;
            slot.Frames = null;
            slot.FrameStartIndex = 0;
            slot.FrameCount = 0;
            slot.Elapsed = 0f;
            if (slot.Renderer != null)
            {
                slot.Renderer.sprite = null;
                slot.Renderer.enabled = false;
            }
            if (slot.Obj != null) slot.Obj.SetActive(false);
            activeCount = Mathf.Max(0, activeCount - 1);
        }

        private void OnDisable()
        {
            ClearAll();
        }
    }
}
