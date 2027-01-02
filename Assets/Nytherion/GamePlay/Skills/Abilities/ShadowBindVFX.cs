using Nytherion.Core.Managers;
using Nytherion.Data.ScriptableObjects.Skill;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.GamePlay.Combat;
using UnityEngine;
using UnityEngine.Rendering;

namespace Nytherion.GamePlay.Skills
{
    /// <summary>등장 5장(20fps) → 유지 8장 반복(10fps) → 해제 6장(12.5fps)을 앞(+1)·뒤(-1) 동시 프레임으로 재생합니다.</summary>
    [DefaultExecutionOrder(1100)]
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class ShadowBindVFX : MonoBehaviour
    {
        private enum Phase
        {
            Appear,
            Hold,
            Release
        }

        [SerializeField] private SpriteRenderer groundVisual;
        private ShadowBindSkillData data;
        private ShadowBindEffect binding;
        private EnemyBase target;
        private SpriteRenderer body;
        private SpriteRenderer visual;
        private ObjectPoolManager pool;

        private Phase phase;
        private float appearElapsed;
        private float holdElapsed;
        private float releaseElapsed;

        private Vector3 lastPosition;
        private int bodySortingLayer;
        private int bodySortingOrder;
        private float bodyScale = 1f;

        public void Begin(ShadowBindSkillData skill, EnemyBase enemy, ShadowBindEffect effect, ObjectPoolManager effectPool)
        {
            data = skill;
            binding = effect;
            target = enemy;
            body = enemy != null ? enemy.BodyRenderer : null;
            pool = effectPool;

            phase = Phase.Appear;
            appearElapsed = 0f;
            holdElapsed = 0f;
            releaseElapsed = 0f;
            bodyScale = 1f;

            visual = GetComponent<SpriteRenderer>();
            if (data == null || !data.HasValidFrames || body == null || body.sprite == null)
            {
                ReturnEffect();
                return;
            }

            lastPosition = enemy.transform.position;
            gameObject.SetActive(true);
            visual.color = Color.white;
            if (groundVisual != null) groundVisual.color = Color.white;
            UpdateVisual();
        }

        public void Release()
        {
            if (phase == Phase.Release || data == null) return;
            phase = Phase.Release;
            releaseElapsed = 0f;
            UpdateVisual();
        }

        private void LateUpdate() => Advance(Time.deltaTime);

        private void Advance(float deltaTime)
        {
            if (data == null) return;
            float dt = Mathf.Max(0f, deltaTime);

            if (phase == Phase.Release)
            {
                releaseElapsed += dt;
                if (releaseElapsed >= data.ReleaseDuration)
                {
                    ReturnEffect();
                    return;
                }
            }
            else if (binding == null || binding.IsRemoved || target == null || target.isDead || !target.gameObject.activeInHierarchy)
            {
                Release();
                return;
            }
            else if (phase == Phase.Appear)
            {
                appearElapsed += dt;
                if (binding.IsBinding)
                {
                    phase = Phase.Hold;
                    holdElapsed = 0f;
                }
            }
            else
            {
                // 유지 반복 시간은 VFX가 독립 누적해 갱신 시에도 끊김 없이 이어집니다.
                holdElapsed += dt;
            }

            UpdateVisual();
        }

        private void UpdateVisual()
        {
            if (body != null && target != null && !target.isDead && target.gameObject.activeInHierarchy && body.sprite != null)
            {
                Bounds bounds = HolyVisibleSpriteBounds.GetWorldBounds(body);
                lastPosition = new Vector3(bounds.center.x, bounds.min.y, body.transform.position.z);
                bodyScale = Mathf.Max(
                    bounds.size.x / Mathf.Max(0.01f, data.nativeVisualSize.x),
                    bounds.size.y / Mathf.Max(0.01f, data.nativeVisualSize.y));
                // 대상이 GroundDepthSorting 등의 외부 SortingGroup 안에 있으면 그룹 기준으로 앞(+1)·뒤(-1)를 맞춥니다.
                SortingGroup outerGroup = FindOutermostSortingGroup(body.transform);
                if (outerGroup != null)
                {
                    bodySortingLayer = outerGroup.sortingLayerID;
                    bodySortingOrder = outerGroup.sortingOrder;
                }
                else
                {
                    bodySortingLayer = body.sortingLayerID;
                    bodySortingOrder = body.sortingOrder;
                }
            }
            else
            {
                target = null;
                body = null;
            }

            transform.SetPositionAndRotation(lastPosition + (Vector3)data.visualOffset, Quaternion.identity);
            Vector3 parentScale = transform.parent != null ? transform.parent.lossyScale : Vector3.one;
            float scale = Mathf.Max(0.01f, bodyScale * data.visualScale);
            transform.localScale = new Vector3(scale / SafeScale(parentScale.x), scale / SafeScale(parentScale.y), 1f);

            Sprite frontSprite;
            Sprite backSprite;
            if (phase == Phase.Release)
            {
                int count = data.releaseFrontFrames.Length;
                int index = Mathf.Min(count - 1, Mathf.FloorToInt(releaseElapsed * Mathf.Max(1f, data.releaseFps)));
                frontSprite = data.releaseFrontFrames[index];
                backSprite = data.releaseBackFrames[index];
            }
            else if (phase == Phase.Hold)
            {
                int count = data.holdFrontFrames.Length;
                int index = Mathf.FloorToInt(holdElapsed * Mathf.Max(1f, data.holdFps)) % count;
                frontSprite = data.holdFrontFrames[index];
                backSprite = data.holdBackFrames[index];
            }
            else
            {
                int count = data.appearFrontFrames.Length;
                float effectiveAppear = binding != null ? Mathf.Max(appearElapsed, binding.Elapsed) : appearElapsed;
                int index = Mathf.Min(count - 1, Mathf.FloorToInt(effectiveAppear * Mathf.Max(1f, data.appearFps)));
                frontSprite = data.appearFrontFrames[index];
                backSprite = data.appearBackFrames[index];
            }

            visual.sprite = frontSprite;
            visual.sortingLayerID = bodySortingLayer;
            visual.sortingOrder = bodySortingOrder + 1;
            visual.enabled = true;

            if (groundVisual != null)
            {
                groundVisual.sprite = backSprite;
                groundVisual.sortingLayerID = bodySortingLayer;
                groundVisual.sortingOrder = bodySortingOrder - 1;
                groundVisual.enabled = backSprite != null;
            }
        }

        private static SortingGroup FindOutermostSortingGroup(Transform start)
        {
            SortingGroup outermost = null;
            for (Transform current = start; current != null; current = current.parent)
            {
                if (current.TryGetComponent(out SortingGroup group) && group.enabled)
                {
                    outermost = group;
                }
            }
            return outermost;
        }

        private static float SafeScale(float value) => Mathf.Abs(value) < 0.001f ? 0.001f : value;

        private void ReturnEffect()
        {
            ObjectPoolManager effectPool = pool;
            pool = null;
            if (effectPool != null && effectPool.TryGetPoolTag(gameObject, out string tag))
                effectPool.ReturnToPool(tag, gameObject);
            else if (Application.isPlaying)
                Destroy(gameObject);
            else
                DestroyImmediate(gameObject);
        }

        private void OnDisable()
        {
            if (groundVisual != null) groundVisual.enabled = false;
            phase = Phase.Appear;
            appearElapsed = 0f;
            holdElapsed = 0f;
            releaseElapsed = 0f;
            data = null;
            binding = null;
            target = null;
            body = null;
            pool = null;
        }
    }
}
