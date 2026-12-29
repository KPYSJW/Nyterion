using Nytherion.Data.ScriptableObjects.Weapons;
using UnityEngine;

namespace Nytherion.GamePlay.Combat
{
    /// <summary>
    /// 같은 투사체 프리팹과 풀을 유지한 채 무기 등급에 맞는 외형만 교체합니다.
    /// 풀에서 다시 꺼낼 때마다 프리팹 기본 외형으로 되돌려 이전 등급의 외형이 남지 않습니다.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer), typeof(Animator))]
    public class ProjectileRarityVisual : MonoBehaviour
    {
        private SpriteRenderer spriteRenderer;
        private Animator animator;
        private Sprite defaultSprite;
        private RuntimeAnimatorController defaultController;
        private RuntimeAnimatorController currentOverride;
        private bool isInitialized;

        private void Awake()
        {
            EnsureInitialized();
        }

        private void OnEnable()
        {
            EnsureInitialized();
            if (currentOverride == null) return;
            currentOverride = null;
            animator.runtimeAnimatorController = defaultController;
            spriteRenderer.sprite = defaultSprite;
        }

        private void EnsureInitialized()
        {
            if (isInitialized) return;
            spriteRenderer = GetComponent<SpriteRenderer>();
            animator = GetComponent<Animator>();
            defaultSprite = spriteRenderer != null ? spriteRenderer.sprite : null;
            defaultController = animator != null ? animator.runtimeAnimatorController : null;
            isInitialized = true;
        }

        /// <summary>발사한 무기의 현재 등급 외형을 적용합니다. 등급별 외형이 없으면 기본 외형을 유지합니다.</summary>
        public static void Apply(GameObject projectile, WeaponData weapon, bool charged)
        {
            if (projectile == null || weapon == null) return;
            RuntimeAnimatorController controller = weapon.GetRarityProjectileAnimator(charged);
            if (controller == null && !charged &&
                weapon.rarityProjectileAnimationVariants != null &&
                weapon.rarityProjectileAnimationVariants.Length > 0)
            {
                controller = weapon.GetProjectileAnimationVariant(0);
            }
            if (controller != null && projectile.TryGetComponent(out ProjectileRarityVisual visual))
                visual.SetOverride(controller);
        }

        /// <summary>도탄·분열·투사체 관문처럼 복제된 탄이 원본 탄의 등급 외형을 이어받게 합니다.</summary>
        public static void Copy(Component source, GameObject projectile)
        {
            if (source != null && projectile != null &&
                source.TryGetComponent(out ProjectileRarityVisual original) && original.currentOverride != null &&
                projectile.TryGetComponent(out ProjectileRarityVisual visual))
                visual.SetOverride(original.currentOverride);
        }

        /// <summary>투사체의 외형 컨트롤러를 지정된 컨트롤러로 교체하고 복제 탄환에도 이어지도록 기록합니다.</summary>
        public void SetOverride(RuntimeAnimatorController controller)
        {
            if (controller == null) return;
            EnsureInitialized();
            if (animator == null) return;
            currentOverride = controller;
            animator.runtimeAnimatorController = controller;
            animator.Rebind();
            animator.Update(0f);
        }
    }
}
