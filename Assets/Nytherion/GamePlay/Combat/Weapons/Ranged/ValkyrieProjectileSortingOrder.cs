using UnityEngine;

namespace Nytherion.GamePlay.Combat
{
    /// <summary>
    /// 발키리 투사체가 총구에서 스프라이트 절반 길이만큼 나아가기 전에는 SpriteRenderer를 숨겨
    /// 중앙 피벗 탄의 뒤쪽 꼬리가 총열 아래나 불꽃 뿌리 밖으로 삐져나오지 않게 하고,
    /// 절반 길이 이상 나아가면 원래 정렬 순서로 즉시 표시합니다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ValkyrieProjectileSortingOrder : MonoBehaviour
    {
        private SpriteRenderer spriteRenderer;
        private Vector2 spawnPosition;
        private float restoreDistanceSqr;
        private int normalSortingOrder;
        private bool awaitingReveal;

        public bool IsAwaitingRestore => awaitingReveal;
        public int NormalSortingOrder => normalSortingOrder;

        public void ConfigureSpawnOrder(Vector2 muzzlePosition, float halfLength, int spawnOrder, int targetNormalOrder)
        {
            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
            spawnPosition = muzzlePosition;
            float threshold = Mathf.Max(0.05f, halfLength);
            restoreDistanceSqr = threshold * threshold;
            normalSortingOrder = targetNormalOrder;
            awaitingReveal = true;

            if (spriteRenderer != null)
            {
                spriteRenderer.sortingOrder = targetNormalOrder;
                spriteRenderer.enabled = false;
            }
        }

        public void StepSortingCheck()
        {
            if (!awaitingReveal || spriteRenderer == null) return;
            Vector2 delta = (Vector2)transform.position - spawnPosition;
            if (delta.sqrMagnitude >= restoreDistanceSqr)
            {
                spriteRenderer.sortingOrder = normalSortingOrder;
                spriteRenderer.enabled = true;
                awaitingReveal = false;
            }
        }

        private void LateUpdate()
        {
            StepSortingCheck();
        }

        private void OnDisable()
        {
            awaitingReveal = false;
            if (spriteRenderer != null)
            {
                spriteRenderer.enabled = true;
            }
        }
    }
}
