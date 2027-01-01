using Nytherion.Core.Managers;
using UnityEngine;

namespace Nytherion.GamePlay.Combat
{
    /// <summary>총구를 따라가는 스프라이트 발사 애니메이션을 풀에서 재사용합니다.</summary>
    [DefaultExecutionOrder(1100)]
    [RequireComponent(typeof(Animator), typeof(SpriteRenderer))]
    public class SpriteMuzzleFlashEffect : MonoBehaviour
    {
        [SerializeField] private AnimationClip animationClip;
        [SerializeField] private Vector3 muzzleOffset = new Vector3(-0.06f, 0f, 0f);

        [Tooltip("총구의 로컬 위치 오프셋·크기·좌우 반전을 함께 따릅니다.")]
        [SerializeField] private bool inheritMuzzleTransform;

        [Tooltip("프리팹 루트의 Position을 발사 지점 기준 오프셋으로 사용합니다.")]
        [SerializeField] private bool usePrefabPositionOffset;

        [Tooltip("왼쪽으로 발사할 때 이미지의 위아래 방향을 유지합니다.")]
        [SerializeField] private bool preserveVerticalOrientation;

        [Tooltip("발사 순간의 회전·정렬 순서를 유지하고, 발키리 방향이 바뀌면 새 총구로 순간이동하지 않고 소유자 이동만 따라갑니다.")]
        [SerializeField] private bool lockPoseAndSortingOnPlay;

        [Header("표시 순서")]
        [SerializeField] private int sortingOrderOffset = 2;
        [SerializeField] private int minimumSortingOrder = -32768;

        [Header("교대 애니메이션 상태 (비어 있으면 기본 상태 재생)")]
        [SerializeField] private string[] alternateStateNames;

        private static int globalAlternateCounter;

        public float Duration => animationClip != null ? animationClip.length : 0f;

        private Animator effectAnimator;
        private SpriteRenderer effectRenderer;
        private SpriteRenderer weaponRenderer;
        private WeaponBase ownerWeapon;
        private ValkyrieEscortDrone ownerEscortDrone;
        private ObjectPoolManager pool;
        private Transform muzzle;
        private bool hasMuzzle;
        private bool playing;
        private int spawnFrame;
        private float elapsed;
        private Vector3 effectScale;
        private Vector3 positionOffset;
        private bool hasLockedSnapshot;
        private Quaternion lockedRotation = Quaternion.identity;
        private bool lockedFlipY;
        private int lockedSortingLayerId;
        private int lockedSortingOrder;
        private Transform ownerRootTransform;
        private bool hasLockedFacing;
        private ValkyrieFacing lockedFacing;
        private bool lockedFlipX;
        private Vector3 lockedOwnerOffset;
        private bool detachedFromMuzzle;

        public bool LockPoseAndSortingOnPlay => lockPoseAndSortingOnPlay;

        public void Play(ObjectPoolManager effectPool, Transform firePoint, Vector3 prefabOffset = default)
        {
            if (effectAnimator == null) effectAnimator = GetComponent<Animator>();
            if (effectRenderer == null) effectRenderer = GetComponent<SpriteRenderer>();
            pool = effectPool;
            muzzle = firePoint;
            hasMuzzle = muzzle != null;
            WeaponBase weapon = hasMuzzle ? muzzle.GetComponentInParent<WeaponBase>() : null;
            ownerWeapon = weapon;
            ownerEscortDrone = weapon == null && hasMuzzle ? muzzle.GetComponentInParent<ValkyrieEscortDrone>() : null;
            ownerRootTransform = weapon != null
                ? weapon.transform
                : (ownerEscortDrone != null ? ownerEscortDrone.transform : (hasMuzzle ? muzzle.parent : null));
            weaponRenderer = weapon != null ? weapon.GetComponent<SpriteRenderer>() : null;
            if (weaponRenderer == null && weapon != null && inheritMuzzleTransform)
                weaponRenderer = weapon.GetComponentInChildren<SpriteRenderer>();
            if (weaponRenderer == null && ownerEscortDrone != null)
                weaponRenderer = ownerEscortDrone.BodyRenderer;
            if (weaponRenderer == null && hasMuzzle)
                weaponRenderer = muzzle.GetComponentInParent<SpriteRenderer>();
            effectScale = transform.localScale;
            positionOffset = usePrefabPositionOffset ? prefabOffset : muzzleOffset;
            hasLockedSnapshot = false;
            hasLockedFacing = false;
            detachedFromMuzzle = false;
            if (animationClip == null || effectAnimator.runtimeAnimatorController == null)
            {
                ReturnEffect();
                return;
            }

            elapsed = 0f;
            spawnFrame = Time.frameCount;
            playing = true;
            effectRenderer.enabled = true;
            effectRenderer.color = Color.white;
            // 자동 진행을 끄고 직접 갱신해 풀 재사용 때 항상 첫 프레임부터 표시합니다.
            effectAnimator.enabled = false;
            effectAnimator.speed = 1f;
            effectAnimator.Rebind();
            if (alternateStateNames != null && alternateStateNames.Length > 0)
            {
                int stateIdx = weapon is ValkyrieWeapon valkyrie
                    ? valkyrie.ConsumeGatlingMuzzleVariant(alternateStateNames.Length)
                    : (ownerEscortDrone != null
                        ? ownerEscortDrone.ConsumeMuzzleVariant(alternateStateNames.Length)
                        : (globalAlternateCounter++ % alternateStateNames.Length));
                string stateName = alternateStateNames[stateIdx];
                if (!string.IsNullOrEmpty(stateName))
                    effectAnimator.Play(stateName, 0, 0f);
                else
                    effectAnimator.Play(0, 0, 0f);
            }
            else
            {
                effectAnimator.Play(0, 0, 0f);
            }
            effectAnimator.Update(0f);
            FollowMuzzle();
            if (lockPoseAndSortingOnPlay)
            {
                CaptureLockedSnapshot();
            }
        }

        private void CaptureLockedSnapshot()
        {
            hasLockedSnapshot = true;
            lockedRotation = transform.rotation;
            lockedFlipY = effectRenderer != null && effectRenderer.flipY;
            if (effectRenderer != null)
            {
                lockedSortingLayerId = effectRenderer.sortingLayerID;
                lockedSortingOrder = effectRenderer.sortingOrder;
            }
            if (ownerWeapon is ValkyrieWeapon valkyrie)
            {
                hasLockedFacing = true;
                lockedFacing = valkyrie.CurrentFacing;
                lockedFlipX = valkyrie.CurrentFlipX;
            }
            else if (ownerEscortDrone != null)
            {
                hasLockedFacing = true;
                lockedFacing = ownerEscortDrone.CurrentFacing;
                lockedFlipX = ownerEscortDrone.CurrentFlipX;
            }
            if (ownerRootTransform != null)
            {
                lockedOwnerOffset = transform.position - ownerRootTransform.position;
            }
            detachedFromMuzzle = false;
        }

        private void LateUpdate()
        {
            if (!playing) return;
            if (hasMuzzle && (muzzle == null || !muzzle.gameObject.activeInHierarchy))
            {
                ReturnEffect();
                return;
            }
            if (Time.frameCount != spawnFrame)
            {
                elapsed += Time.deltaTime;
                effectAnimator.Update(Time.deltaTime);
                // 이벤트가 삭제되어도 연출 인스턴스가 계속 남지 않도록 반환합니다.
                if (playing && elapsed >= Duration + 0.05f) ReturnEffect();
            }
            if (playing) FollowMuzzle();
        }

        private void FollowMuzzle()
        {
            if (lockPoseAndSortingOnPlay && hasLockedSnapshot)
            {
                if (!detachedFromMuzzle && hasLockedFacing)
                {
                    if (ownerWeapon is ValkyrieWeapon valk &&
                        (valk.CurrentFacing != lockedFacing || valk.CurrentFlipX != lockedFlipX))
                    {
                        detachedFromMuzzle = true;
                    }
                    else if (ownerEscortDrone != null &&
                        (ownerEscortDrone.CurrentFacing != lockedFacing || ownerEscortDrone.CurrentFlipX != lockedFlipX))
                    {
                        detachedFromMuzzle = true;
                    }
                }

                if (!detachedFromMuzzle && muzzle != null)
                {
                    if (inheritMuzzleTransform)
                    {
                        transform.position = muzzle.position + lockedRotation * Vector3.Scale(positionOffset, muzzle.lossyScale);
                        transform.localScale = Vector3.Scale(effectScale, muzzle.lossyScale);
                    }
                    else
                    {
                        transform.position = muzzle.position + lockedRotation * positionOffset;
                    }
                    if (ownerRootTransform != null)
                    {
                        lockedOwnerOffset = transform.position - ownerRootTransform.position;
                    }
                }
                else if (ownerRootTransform != null)
                {
                    transform.position = ownerRootTransform.position + lockedOwnerOffset;
                }

                transform.rotation = lockedRotation;
                if (effectRenderer != null)
                {
                    effectRenderer.sortingLayerID = lockedSortingLayerId;
                    effectRenderer.sortingOrder = lockedSortingOrder;
                    if (preserveVerticalOrientation)
                    {
                        effectRenderer.flipY = lockedFlipY;
                    }
                }
                return;
            }

            if (muzzle != null)
            {
                if (inheritMuzzleTransform)
                {
                    transform.position = muzzle.TransformPoint(positionOffset);
                    transform.rotation = muzzle.rotation;
                    transform.localScale = Vector3.Scale(effectScale, muzzle.lossyScale);
                }
                else
                {
                    transform.position = muzzle.position + muzzle.rotation * positionOffset;
                    transform.rotation = muzzle.rotation;
                }
            }
            if (ownerWeapon is ValkyrieWeapon valkyrie && valkyrie.ShouldDrawMuzzleBehindBack() && valkyrie.BackRenderer != null)
            {
                effectRenderer.sortingLayerID = valkyrie.BackRenderer.sortingLayerID;
                effectRenderer.sortingOrder = valkyrie.BackRenderer.sortingOrder - 1;
            }
            else if (weaponRenderer != null)
            {
                effectRenderer.sortingLayerID = weaponRenderer.sortingLayerID;
                effectRenderer.sortingOrder = Mathf.Max(minimumSortingOrder, weaponRenderer.sortingOrder + sortingOrderOffset);
            }
            if (preserveVerticalOrientation)
            {
                // 왼쪽 조준의 180도 회전에 의한 상하 반전만 보정합니다.
                effectRenderer.flipY = transform.right.x < 0f;
            }
        }

        // 마지막 스프라이트 프레임의 Animation Event에서 호출합니다.
        public void AnimationFinished()
        {
            if (playing) ReturnEffect();
        }

        private void ReturnEffect()
        {
            ObjectPoolManager effectPool = pool;
            ClearState();
            if (effectPool != null)
                effectPool.ReturnToPool(gameObject.name.Replace("(Clone)", "").Trim(), gameObject);
            else Destroy(gameObject);
        }

        private void ClearState()
        {
            playing = false;
            pool = null;
            muzzle = null;
            hasMuzzle = false;
            weaponRenderer = null;
            ownerWeapon = null;
            ownerEscortDrone = null;
            ownerRootTransform = null;
            hasLockedSnapshot = false;
            hasLockedFacing = false;
            detachedFromMuzzle = false;
            if (effectRenderer != null)
            {
                effectRenderer.enabled = false;
                effectRenderer.sprite = null;
            }
        }

        private void OnDisable() => ClearState();
    }
}
