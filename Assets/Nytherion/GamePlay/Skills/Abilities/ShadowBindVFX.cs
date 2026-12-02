using Nytherion.Core.Managers;
using Nytherion.Data.ScriptableObjects.Skill;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.GamePlay.Combat;
using UnityEngine;

namespace Nytherion.GamePlay.Skills
{
    /// <summary>1~4프레임 등장, 4프레임 유지, 해제 시 5~10프레임을 재생합니다.</summary>
    [DefaultExecutionOrder(1100)]
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class ShadowBindVFX : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer groundVisual;
        private ShadowBindSkillData data;
        private ShadowBindEffect binding;
        private EnemyBase target;
        private SpriteRenderer body;
        private SpriteRenderer visual;
        private ObjectPoolManager pool;
        private bool releasing;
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
            releasing = false;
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
            if (releasing || data == null) return;
            releasing = true;
            releaseElapsed = 0f;
            UpdateVisual();
        }

        private void LateUpdate() => Advance(Time.deltaTime);

        private void Advance(float deltaTime)
        {
            if (data == null) return;
            if (releasing)
            {
                releaseElapsed += Mathf.Max(0f, deltaTime);
                if (releaseElapsed >= 6f / Mathf.Max(1f, data.framesPerSecond))
                {
                    ReturnEffect();
                    return;
                }
            }
            else if (binding == null || binding.IsRemoved || target == null || target.isDead || !target.gameObject.activeInHierarchy)
                Release();
            UpdateVisual();
        }

        private void UpdateVisual()
        {
            if (body != null && target != null && !target.isDead && target.gameObject.activeInHierarchy && body.sprite != null)
            {
                Bounds bounds = GetVisibleBodyBounds(body);
                lastPosition = new Vector3(bounds.center.x, bounds.min.y, body.transform.position.z);
                // 가로·세로 중 더 큰 배율로 몸체를 감싸며 메인·바닥 이미지 비율은 유지합니다.
                bodyScale = Mathf.Max(bounds.size.x / Mathf.Max(0.01f, data.nativeVisualSize.x),
                    bounds.size.y / Mathf.Max(0.01f, data.nativeVisualSize.y));
                bodySortingLayer = body.sortingLayerID;
                bodySortingOrder = body.sortingOrder;
            }
            else { target = null; body = null; }
            transform.SetPositionAndRotation(lastPosition + (Vector3)data.visualOffset, Quaternion.identity);
            Vector3 parentScale = transform.parent != null ? transform.parent.lossyScale : Vector3.one;
            float scale = Mathf.Max(0.01f, bodyScale * data.visualScale);
            transform.localScale = new Vector3(scale / SafeScale(parentScale.x), scale / SafeScale(parentScale.y), 1f);
            int index = releasing
                ? 4 + Mathf.Min(5, Mathf.FloorToInt(releaseElapsed * Mathf.Max(1f, data.framesPerSecond)))
                : binding != null && binding.IsBinding ? 3
                : Mathf.Min(3, Mathf.FloorToInt((binding != null ? binding.Elapsed : 0f) * Mathf.Max(1f, data.framesPerSecond)));
            visual.sprite = data.frames[index];
            bool inFront = index >= 1 && index <= 6;
            visual.sortingLayerID = bodySortingLayer;
            visual.sortingOrder = bodySortingOrder + (inFront ? 1 : -1);
            visual.enabled = true;
            if (groundVisual != null)
            {
                groundVisual.sprite = data.groundSprite;
                groundVisual.sortingLayerID = bodySortingLayer;
                groundVisual.sortingOrder = bodySortingOrder - 1;
                groundVisual.enabled = inFront && data.groundSprite != null;
            }
        }

        private static Bounds GetVisibleBodyBounds(SpriteRenderer source)
        {
            Bounds local = HolyVisibleSpriteBounds.GetLocalBounds(source.sprite);
            Vector3 center = local.center;
            if (source.flipX) center.x = -center.x;
            if (source.flipY) center.y = -center.y;
            Bounds world = new Bounds(source.transform.TransformPoint(center), Vector3.zero);
            for (int i = 0; i < 4; i++)
                world.Encapsulate(source.transform.TransformPoint(center + new Vector3(
                    (i % 2 == 0 ? -1f : 1f) * local.extents.x,
                    (i < 2 ? -1f : 1f) * local.extents.y, 0f)));
            return world;
        }

        private static float SafeScale(float value) => Mathf.Abs(value) < 0.001f ? 0.001f : value;

        private void ReturnEffect()
        {
            ObjectPoolManager effectPool = pool;
            pool = null;
            if (effectPool != null && effectPool.TryGetPoolTag(gameObject, out string tag))
                effectPool.ReturnToPool(tag, gameObject);
            else Destroy(gameObject);
        }

        private void OnDisable()
        {
            if (groundVisual != null) groundVisual.enabled = false;
            data = null;
            binding = null;
            target = null;
            body = null;
            pool = null;
        }
    }
}
