using System.Collections;
using UnityEngine;
using Nytherion.Data.ScriptableObjects.Enemy;

namespace Nytherion.GamePlay.Characters.Enemy
{
    [DisallowMultipleComponent]
    public sealed class TreeMeleeAttackEffect : MonoBehaviour
    {
        [SerializeField] private GameObject effectObject;
        [SerializeField] private Animator effectAnimator;
        [SerializeField, Min(0.01f)] private float effectDuration = 1.34f;

        private Coroutine hideRoutine;
        private Vector3 originalScale;
        private EnemyBase owner;

        private void Awake()
        {
            owner = GetComponent<EnemyBase>();
            if (effectObject != null) originalScale = effectObject.transform.localScale;
            HideEffect();
        }

        public void PlayTreeMeleeEffect()
        {
            if (effectObject == null || effectAnimator == null)
                return;

            if (hideRoutine != null)
                StopCoroutine(hideRoutine);

            effectObject.SetActive(true);
            effectObject.transform.localScale = originalScale *
                (owner != null && owner.HasElitePattern(EliteAttackPattern.MeleeTree)
                    ? Mathf.Max(1f, owner.EliteSettings.rangeMultiplier) : 1f);
            effectAnimator.Play(0, 0, 0f);
            effectAnimator.Update(0f);
            hideRoutine = StartCoroutine(HideAfterDuration());
        }

        private IEnumerator HideAfterDuration()
        {
            yield return new WaitForSeconds(effectDuration);
            hideRoutine = null;
            HideEffect();
        }

        private void OnDisable()
        {
            if (hideRoutine != null)
            {
                StopCoroutine(hideRoutine);
                hideRoutine = null;
            }

            HideEffect();
        }

        private void HideEffect()
        {
            if (effectObject != null)
            {
                effectObject.SetActive(false);
                effectObject.transform.localScale = originalScale;
            }
        }

        private void OnValidate()
        {
            effectDuration = Mathf.Max(0.01f, effectDuration);
        }
    }
}
