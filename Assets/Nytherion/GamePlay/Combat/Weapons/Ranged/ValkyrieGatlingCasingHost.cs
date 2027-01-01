using UnityEngine;

namespace Nytherion.GamePlay.Combat
{
    /// <summary>
    /// 회전 총열(개틀링) 발사 시 총 옆으로 튀어 포물선으로 떨어지는 탄피 연출을 고정 버퍼(최대 24개)로 관리합니다.
    /// 물리·충돌체 없이 동작하며 매 프레임 GC 할당을 발생시키지 않습니다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ValkyrieGatlingCasingHost : MonoBehaviour
    {
        public const int MaxCasings = 24;
        private const float DefaultLifetime = 0.5f;
        private const float Gravity = -9.5f;
        private const float FrameDuration = 0.06f;

        private struct CasingSlot
        {
            public bool Active;
            public GameObject Obj;
            public SpriteRenderer Renderer;
            public Sprite[] Frames;
            public Vector2 Position;
            public Vector2 Velocity;
            public float Elapsed;
            public float Lifetime;
            public int StartFrame;
        }

        private readonly CasingSlot[] slots = new CasingSlot[MaxCasings];
        private Material spriteMaterial;
        private int nextSlotCursor;
        private int activeCount;

        public int ActiveCount => activeCount;

        public static ValkyrieGatlingCasingHost Create(UnityEngine.SceneManagement.Scene targetScene, Material sharedSpriteMaterial)
        {
            GameObject hostObj = new GameObject("ValkyrieGatlingCasingHost");
            hostObj.transform.position = Vector3.zero;
            hostObj.transform.rotation = Quaternion.identity;
            hostObj.transform.localScale = Vector3.one;
            if (targetScene.IsValid() && hostObj.scene != targetScene)
            {
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(hostObj, targetScene);
            }

            ValkyrieGatlingCasingHost host = hostObj.AddComponent<ValkyrieGatlingCasingHost>();
            host.spriteMaterial = sharedSpriteMaterial;
            return host;
        }

        public void SpawnCasing(
            Vector3 worldPosition,
            Vector2 outwardDirection,
            Sprite[] frames,
            int sortingLayerId,
            int sortingOrder)
        {
            if (frames == null || frames.Length == 0 || frames[0] == null) return;

            int index = AllocateSlotIndex();
            EnsureSlotObject(index);

            Vector2 dir = outwardDirection.sqrMagnitude > 0.0001f ? outwardDirection.normalized : Vector2.right;
            float horizSpeed = Random.Range(1.4f, 2.2f);
            float upBoost = Random.Range(1.3f, 2.1f);
            Vector2 vel = dir * horizSpeed + new Vector2(Random.Range(-0.25f, 0.25f), upBoost);

            ref CasingSlot slot = ref slots[index];
            if (!slot.Active) activeCount++;
            slot.Active = true;
            slot.Frames = frames;
            slot.Position = new Vector2(worldPosition.x, worldPosition.y);
            slot.Velocity = vel;
            slot.Elapsed = 0f;
            slot.Lifetime = DefaultLifetime;
            slot.StartFrame = Random.Range(0, frames.Length);

            slot.Obj.transform.position = new Vector3(slot.Position.x, slot.Position.y, 0f);
            slot.Obj.transform.rotation = Quaternion.identity;
            slot.Obj.transform.localScale = Vector3.one;

            slot.Renderer.sprite = frames[slot.StartFrame];
            slot.Renderer.color = Color.white;
            slot.Renderer.sortingLayerID = sortingLayerId;
            slot.Renderer.sortingOrder = sortingOrder;
            slot.Renderer.enabled = true;
            slot.Obj.SetActive(true);
        }

        public void Step(float deltaTime)
        {
            if (deltaTime <= 0f || activeCount <= 0) return;

            for (int i = 0; i < MaxCasings; i++)
            {
                ref CasingSlot slot = ref slots[i];
                if (!slot.Active) continue;

                slot.Elapsed += deltaTime;
                if (slot.Elapsed >= slot.Lifetime)
                {
                    DeactivateSlot(ref slot);
                    continue;
                }

                slot.Velocity.y += Gravity * deltaTime;
                slot.Position += slot.Velocity * deltaTime;
                slot.Obj.transform.position = new Vector3(slot.Position.x, slot.Position.y, 0f);

                if (slot.Frames != null && slot.Frames.Length > 0)
                {
                    int frameIdx = (slot.StartFrame + Mathf.FloorToInt(slot.Elapsed / FrameDuration)) % slot.Frames.Length;
                    Sprite nextSprite = slot.Frames[frameIdx];
                    if (nextSprite != null && slot.Renderer.sprite != nextSprite)
                    {
                        slot.Renderer.sprite = nextSprite;
                    }
                }

                float remaining = slot.Lifetime - slot.Elapsed;
                if (remaining < 0.12f)
                {
                    float alpha = Mathf.Clamp01(remaining / 0.12f);
                    slot.Renderer.color = new Color(1f, 1f, 1f, alpha);
                }
            }
        }

        public void ClearAll()
        {
            for (int i = 0; i < MaxCasings; i++)
            {
                if (slots[i].Active)
                {
                    DeactivateSlot(ref slots[i]);
                }
            }
            activeCount = 0;
        }

        private void Update()
        {
            if (Time.timeScale <= 0f) return;
            Step(Time.deltaTime);
        }

        private int AllocateSlotIndex()
        {
            for (int i = 0; i < MaxCasings; i++)
            {
                int idx = (nextSlotCursor + i) % MaxCasings;
                if (!slots[idx].Active)
                {
                    nextSlotCursor = (idx + 1) % MaxCasings;
                    return idx;
                }
            }

            // 24개 버퍼가 가득 차면 가장 오래된 슬롯을 재사용합니다.
            int oldestIdx = 0;
            float maxElapsed = -1f;
            for (int i = 0; i < MaxCasings; i++)
            {
                if (slots[i].Elapsed > maxElapsed)
                {
                    maxElapsed = slots[i].Elapsed;
                    oldestIdx = i;
                }
            }
            nextSlotCursor = (oldestIdx + 1) % MaxCasings;
            return oldestIdx;
        }

        private void EnsureSlotObject(int index)
        {
            if (slots[index].Obj != null) return;
            GameObject obj = new GameObject("GatlingCasing");
            obj.transform.SetParent(transform, false);
            SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();
            if (spriteMaterial != null) sr.sharedMaterial = spriteMaterial;
            sr.color = Color.white;
            obj.SetActive(false);
            slots[index].Obj = obj;
            slots[index].Renderer = sr;
        }

        private void DeactivateSlot(ref CasingSlot slot)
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
