using UnityEngine;

namespace Nytherion.GamePlay.Combat
{
    /// <summary>
    /// 유도 미사일의 연기 꼬리를 고정 버퍼로 관리합니다. 매 프레임 GC 할당 없이 5프레임 연기를 재생합니다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ValkyrieMissileSmokeHost : MonoBehaviour
    {
        public const int MaxSmokePuffs = 256;
        private const float DefaultDuration = 0.45f;
        private const float RiseSpeed = 0.35f;

        private struct SmokeSlot
        {
            public bool Active;
            public GameObject Obj;
            public SpriteRenderer Renderer;
            public Sprite[] Frames;
            public Vector3 Position;
            public float Elapsed;
            public float Duration;
        }

        private readonly SmokeSlot[] slots = new SmokeSlot[MaxSmokePuffs];
        private Material spriteMaterial;
        private int nextCursor;
        private int activeCount;
        private int overwriteReuseCount;

        public int ActiveCount => activeCount;
        public int OverwriteReuseCount => overwriteReuseCount;

        public static ValkyrieMissileSmokeHost Create(UnityEngine.SceneManagement.Scene targetScene, Material sharedSpriteMaterial)
        {
            GameObject hostObj = new GameObject("ValkyrieMissileSmokeHost");
            hostObj.transform.position = Vector3.zero;
            hostObj.transform.rotation = Quaternion.identity;
            hostObj.transform.localScale = Vector3.one;
            if (targetScene.IsValid() && hostObj.scene != targetScene)
            {
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(hostObj, targetScene);
            }

            ValkyrieMissileSmokeHost host = hostObj.AddComponent<ValkyrieMissileSmokeHost>();
            host.spriteMaterial = sharedSpriteMaterial;
            return host;
        }

        public void SpawnSmoke(
            Vector3 worldPosition,
            Sprite[] frames,
            int sortingLayerId,
            int sortingOrder)
        {
            if (frames == null || frames.Length == 0 || frames[0] == null) return;

            int index = AllocateSlotIndex();
            EnsureSlotObject(index);

            ref SmokeSlot slot = ref slots[index];
            if (!slot.Active) activeCount++;
            slot.Active = true;
            slot.Frames = frames;
            slot.Position = new Vector3(worldPosition.x, worldPosition.y, 0f);
            slot.Elapsed = 0f;
            slot.Duration = DefaultDuration;

            slot.Obj.transform.position = slot.Position;
            slot.Obj.transform.rotation = Quaternion.identity;
            slot.Obj.transform.localScale = Vector3.one;

            slot.Renderer.sprite = frames[0];
            slot.Renderer.color = Color.white;
            slot.Renderer.sortingLayerID = sortingLayerId;
            slot.Renderer.sortingOrder = sortingOrder;
            slot.Renderer.enabled = true;
            slot.Obj.SetActive(true);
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

                slot.Position.y += RiseSpeed * deltaTime;
                slot.Obj.transform.position = slot.Position;

                if (slot.Frames != null && slot.Frames.Length > 0)
                {
                    float progress = Mathf.Clamp01(slot.Elapsed / slot.Duration);
                    int frameIdx = Mathf.Min(slot.Frames.Length - 1, Mathf.FloorToInt(progress * slot.Frames.Length));
                    Sprite nextSprite = slot.Frames[frameIdx];
                    if (nextSprite != null && slot.Renderer.sprite != nextSprite)
                    {
                        slot.Renderer.sprite = nextSprite;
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
            overwriteReuseCount = 0;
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
            overwriteReuseCount++;
            nextCursor = (oldestIdx + 1) % MaxSmokePuffs;
            return oldestIdx;
        }

        private void EnsureSlotObject(int index)
        {
            if (slots[index].Obj != null) return;
            GameObject obj = new GameObject("MissileSmoke");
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
