using UnityEngine;
using Nytherion.Core.Managers;
using UnityEngine.Rendering;

namespace Nytherion.GamePlay.Combat
{
    public static class WeaponVFXHelper
    {
        // 적 본체와 비행 적(정렬 순서 10)보다 앞에 타격 효과를 표시합니다.
        public const int HitEffectSortingOrder = 100;
        // 바닥 타일(-10) 위, 적 렌더러(-5 이상) 아래에 광선을 표시합니다.
        public const int BackgroundBeamSortingOrder = -8;

        public static void ConfigureBeamSorting(GameObject root, Renderer beam, SpriteRenderer start, SpriteRenderer impact,
            int sortingOrder = BackgroundBeamSortingOrder)
        {
            if (!root.TryGetComponent(out SortingGroup group)) group = root.AddComponent<SortingGroup>();
            group.sortAtRoot = true;
            group.sortingLayerID = beam.sortingLayerID;
            group.sortingOrder = sortingOrder;
            beam.sortingOrder = sortingOrder;
            if (start != null)
            {
                start.sortingLayerID = beam.sortingLayerID;
                start.sortingOrder = sortingOrder + 1;
            }
            if (impact == null) return;
            // 타격 효과는 공격 본체의 그룹에서 독립시켜 적보다 앞에 표시합니다.
            if (!impact.TryGetComponent(out SortingGroup impactGroup)) impactGroup = impact.gameObject.AddComponent<SortingGroup>();
            impactGroup.sortAtRoot = true;
            impactGroup.sortingLayerID = beam.sortingLayerID;
            impactGroup.sortingOrder = HitEffectSortingOrder;
            impact.sortingLayerID = beam.sortingLayerID;
            impact.sortingOrder = HitEffectSortingOrder;
        }

        public static void ApplyHitEffectSorting(GameObject effect)
        {
            foreach (Renderer effectRenderer in effect.GetComponentsInChildren<Renderer>(true))
                effectRenderer.sortingOrder = Mathf.Max(HitEffectSortingOrder, effectRenderer.sortingOrder);
        }

        public static void PlayHitEffect(GameObject effectPrefab, Vector3 position, float chargePercent = 0f, Vector3? direction = null,
            bool alignToDirection = false, Transform contactTarget = null, float? fixedScale = null, bool mirrored = false, Sprite[] frames = null)
        {
            if (effectPrefab == null) return;

            // 일반 공격(chargePercent=0) 시 0.6 ~ 1.0
            // 최대 차징(chargePercent=1) 시 1.0 ~ 1.4
            float minScale = Mathf.Lerp(0.6f, 1.0f, chargePercent);
            float maxScale = Mathf.Lerp(1.0f, 1.4f, chargePercent);
            bool keepTransform = effectPrefab.TryGetComponent<PooledVFXAnimationEvent>(out var effectSettings) &&
                effectSettings.DisableRandomTransform;
            float randomScale = fixedScale ?? (keepTransform ? 1f : Random.Range(minScale, maxScale));
            
            Quaternion targetRotation = keepTransform
                ? Quaternion.identity
                : Quaternion.Euler(0, 0, Random.Range(0f, 360f));
            if (alignToDirection && direction.HasValue && ((Vector2)direction.Value).sqrMagnitude > 0.000001f)
            {
                Vector3 facing = direction.Value;
                targetRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(facing.y, facing.x) * Mathf.Rad2Deg);
            }

            GameObject effectObj = null;
            if (ObjectPoolManager.Instance != null)
            {
                effectObj = ObjectPoolManager.Instance.SpawnFromPool(effectPrefab, position, targetRotation);
            }
            else
            {
                effectObj = Object.Instantiate(effectPrefab, position, targetRotation);
            }

            if (effectObj != null)
            {
                ApplyHitEffectSorting(effectObj);

                Vector3 originalScale = effectPrefab.transform.localScale;
                effectObj.transform.localScale = new Vector3(originalScale.x * randomScale, originalScale.y * randomScale, originalScale.z);

                if (alignToDirection && direction.HasValue &&
                    effectObj.TryGetComponent<PooledVFXAnimationEvent>(out var directionalEffect) &&
                    directionalEffect.UseUprightTravelDirection)
                {
                    // 충돌 코드에서 받은 입사 방향의 반대가 실제 탄환 진행 방향입니다.
                    directionalEffect.AlignToTravelDirection(-(Vector2)direction.Value, mirrored);
                    directionalEffect.FollowContact(contactTarget, position);
                }

                if (frames != null && frames.Length > 0 && effectObj.TryGetComponent<MeleeHitFrameEffect>(out var frameEffect))
                {
                    frameEffect.Play(frames);
                }

                // 종료 이벤트 또는 자체 프레임 재생기가 타격 효과의 수명을 관리합니다.
                if (effectObj.TryGetComponent<PooledVFXAnimationEvent>(out _) ||
                    effectObj.TryGetComponent<PyrofallHitEffect>(out _)) return;

                // AutoReturnToPool 컴포넌트 검사 및 대기 지연 초기화
                AutoReturnToPool autoReturn;
                if (!effectObj.TryGetComponent<AutoReturnToPool>(out autoReturn))
                {
                    autoReturn = effectObj.AddComponent<AutoReturnToPool>();
                    autoReturn.InitializeDelay(0.5f); // 기본 0.5초 대기 후 풀 반환
                }
            }
        }

        public static void PlayFireEffect(GameObject effectPrefab, Vector3 position, Quaternion rotation, Transform parent = null)
        {
            if (effectPrefab == null) return;

            GameObject effectObj = null;
            if (ObjectPoolManager.Instance != null)
            {
                effectObj = ObjectPoolManager.Instance.SpawnFromPool(effectPrefab, position, rotation);
            }
            else
            {
                effectObj = Object.Instantiate(effectPrefab, position, rotation);
            }

            if (effectObj != null)
            {
                if (effectObj.TryGetComponent<SpriteMuzzleFlashEffect>(out var spriteFlash))
                {
                    spriteFlash.Play(ObjectPoolManager.Instance, parent, effectPrefab.transform.localPosition);
                    return;
                }

                if (parent != null)
                {
                    effectObj.transform.SetParent(parent);
                }

                // AutoReturnToPool 컴포넌트 검사 및 대기 지연 초기화
                AutoReturnToPool autoReturn;
                if (!effectObj.TryGetComponent<AutoReturnToPool>(out autoReturn))
                {
                    autoReturn = effectObj.AddComponent<AutoReturnToPool>();
                    autoReturn.InitializeDelay(0.5f); // 기본 0.5초 대기 후 풀 반환
                }
            }
        }
    }
}
