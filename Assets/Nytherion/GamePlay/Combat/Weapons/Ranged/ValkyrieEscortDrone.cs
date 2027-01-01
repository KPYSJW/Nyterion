using Nytherion.Core.Data;
using Nytherion.Core.Enums;
using Nytherion.Core.Managers;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.Gameplay.Relics.Modules;
using System.Collections.Generic;
using UnityEngine;

namespace Nytherion.GamePlay.Combat
{
    /// <summary>
    /// 공군(Air Force) 세트 4/6효과로 발키리를 호위하며 함께 공격하는 소형 드론입니다.
    /// 충돌체가 없어 피격되지 않으며, 발키리가 과열로 멈춰도 공격 입력 유지 중 계속 발사합니다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ValkyrieEscortDrone : MonoBehaviour
    {
        public const float BaseDamageRatio = 0.30f;
        public const float RotaryCooldownDivisor = 1.8f;
        public const float PlasmaExplosionRadiusScale = 0.60f;
        public const float FollowSmoothTime = 0.12f;
        public const float BobAmplitude = 0.05f;
        public const float BobPeriod = 1.6f;
        public const float GatlingSpinFps = 20f;
        public const float GatlingSpinDownDuration = 0.4f;
        public const float DefaultSideOffsetX = 0.94f;
        public const float DefaultBaseOffsetY = 0.50f;
        public const float OppositeAimShiftX = 0.20f;
        public const float OppositeAimShiftY = 0.12f;
        public const float RearHorizontalLiftY = 0.44f;

        // 방향별 기본 총구 로컬 좌표 (드론 중심 기준, flipX 시 X 반전)
        private static readonly Vector2 BaseLeftMuzzleDown = new Vector2(0.206f, -0.165f);
        private static readonly Vector2 BaseRightMuzzleDown = new Vector2(-0.206f, -0.165f);
        private static readonly Vector2 BaseLeftMuzzleDownRight = new Vector2(0.333f, -0.038f);
        private static readonly Vector2 BaseRightMuzzleDownRight = new Vector2(0.027f, -0.208f);
        private static readonly Vector2 BaseLeftMuzzleRight = new Vector2(0.269f, 0.127f);
        private static readonly Vector2 BaseRightMuzzleRight = new Vector2(0.269f, -0.127f);
        private static readonly Vector2 BaseLeftMuzzleUpRight = new Vector2(0.027f, 0.208f);
        private static readonly Vector2 BaseRightMuzzleUpRight = new Vector2(0.333f, 0.038f);
        private static readonly Vector2 BaseLeftMuzzleUp = new Vector2(-0.206f, 0.165f);
        private static readonly Vector2 BaseRightMuzzleUp = new Vector2(0.206f, 0.165f);

        // 방향별 개틀링 총구 로컬 좌표 (드론 중심 기준, flipX 시 X 반전)
        private static readonly Vector2 GatLeftMuzzleDown = new Vector2(0.219f, -0.189f);
        private static readonly Vector2 GatRightMuzzleDown = new Vector2(-0.219f, -0.189f);
        private static readonly Vector2 GatLeftMuzzleDownRight = new Vector2(0.367f, -0.050f);
        private static readonly Vector2 GatRightMuzzleDownRight = new Vector2(0.042f, -0.230f);
        private static readonly Vector2 GatLeftMuzzleRight = new Vector2(0.306f, 0.135f);
        private static readonly Vector2 GatRightMuzzleRight = new Vector2(0.306f, -0.135f);
        private static readonly Vector2 GatLeftMuzzleUpRight = new Vector2(0.042f, 0.230f);
        private static readonly Vector2 GatRightMuzzleUpRight = new Vector2(0.367f, 0.050f);
        private static readonly Vector2 GatLeftMuzzleUp = new Vector2(-0.219f, 0.189f);
        private static readonly Vector2 GatRightMuzzleUp = new Vector2(0.219f, 0.189f);

        private static readonly List<EquipmentTrait> EmptyTraits = new List<EquipmentTrait>(0);

        [Header("렌더러 및 총구")]
        [SerializeField] private SpriteRenderer bodyRenderer;
        [SerializeField] private SpriteRenderer shadowRenderer;
        [SerializeField] private Transform leftMuzzle;
        [SerializeField] private Transform rightMuzzle;

        [Header("스프라이트 시트 (5행x5열: 행=Down/DownRight/Right/UpRight/Up, 열=기본0/개틀링1~4)")]
        [SerializeField] private Sprite[] escortFrames;
        [SerializeField] private Sprite shadowSprite;
        [SerializeField] private Vector3 shadowScale = new Vector3(0.5f, 0.5f, 1f);

        private Vector3 anchorPosition;
        private bool hasInitializedPosition;
        private float bobElapsed;
        private float bobPhaseOffset;
        private ValkyrieFacing currentFacing = ValkyrieFacing.Right;
        private bool currentFlipX;
        private bool isRotaryVisual;
        private float gatlingSpinSpeed;
        private float gatlingSpinPhase;
        private int gatlingFrameIndex;
        private bool nextFireLeft = true;
        private float fireCooldownTimer;
        private int muzzleVariantCounter;
        private int totalShotsFired;

        public SpriteRenderer BodyRenderer => bodyRenderer;
        public SpriteRenderer ShadowRenderer => shadowRenderer;
        public Transform LeftMuzzle => leftMuzzle;
        public Transform RightMuzzle => rightMuzzle;
        public ValkyrieFacing CurrentFacing => currentFacing;
        public bool CurrentFlipX => currentFlipX;
        public bool IsRotaryVisual => isRotaryVisual;
        public int GatlingFrameIndex => gatlingFrameIndex;
        public int TotalShotsFired => totalShotsFired;
        public Vector3 AnchorPosition => anchorPosition;

        public static Vector2 ComputeSlotOffset(
            int slotIndex,
            int totalDrones,
            Vector2 aimDir,
            ValkyrieFacing facing,
            bool flipX)
        {
            Vector2 normAim = aimDir.sqrMagnitude > 0.0001f
                ? aimDir.normalized
                : (flipX ? Vector2.left : Vector2.right);

            float sideSign;
            if (totalDrones <= 1)
            {
                // 한 대일 때는 뒤쪽/왼쪽 자리
                if (normAim.x < -0.05f) sideSign = 1f;
                else sideSign = -1f;
            }
            else
            {
                sideSign = slotIndex == 0 ? -1f : 1f;
            }

            float x = sideSign * DefaultSideOffsetX - normAim.x * OppositeAimShiftX;
            float y = DefaultBaseOffsetY - normAim.y * OppositeAimShiftY;

            // 정확히 Right/Left를 볼 때 조준 반대쪽(뒤) 드론은 0.44유닛 더 위로 올려 탄이 플레이어 머리를 지나지 않게 합니다.
            if (facing == ValkyrieFacing.Right)
            {
                bool isRearSide = flipX ? (sideSign > 0f) : (sideSign < 0f);
                if (isRearSide)
                {
                    y += RearHorizontalLiftY;
                }
            }

            return new Vector2(x, y);
        }

        public static void GetMuzzleLocalOffsets(
            ValkyrieFacing facing,
            bool flipX,
            bool rotary,
            out Vector2 leftOffset,
            out Vector2 rightOffset)
        {
            if (rotary)
            {
                switch (facing)
                {
                    case ValkyrieFacing.Down:
                        leftOffset = GatLeftMuzzleDown;
                        rightOffset = GatRightMuzzleDown;
                        break;
                    case ValkyrieFacing.DownRight:
                        leftOffset = GatLeftMuzzleDownRight;
                        rightOffset = GatRightMuzzleDownRight;
                        break;
                    case ValkyrieFacing.UpRight:
                        leftOffset = GatLeftMuzzleUpRight;
                        rightOffset = GatRightMuzzleUpRight;
                        break;
                    case ValkyrieFacing.Up:
                        leftOffset = GatLeftMuzzleUp;
                        rightOffset = GatRightMuzzleUp;
                        break;
                    default:
                        leftOffset = GatLeftMuzzleRight;
                        rightOffset = GatRightMuzzleRight;
                        break;
                }
            }
            else
            {
                switch (facing)
                {
                    case ValkyrieFacing.Down:
                        leftOffset = BaseLeftMuzzleDown;
                        rightOffset = BaseRightMuzzleDown;
                        break;
                    case ValkyrieFacing.DownRight:
                        leftOffset = BaseLeftMuzzleDownRight;
                        rightOffset = BaseRightMuzzleDownRight;
                        break;
                    case ValkyrieFacing.UpRight:
                        leftOffset = BaseLeftMuzzleUpRight;
                        rightOffset = BaseRightMuzzleUpRight;
                        break;
                    case ValkyrieFacing.Up:
                        leftOffset = BaseLeftMuzzleUp;
                        rightOffset = BaseRightMuzzleUp;
                        break;
                    default:
                        leftOffset = BaseLeftMuzzleRight;
                        rightOffset = BaseRightMuzzleRight;
                        break;
                }
            }

            if (flipX)
            {
                leftOffset.x = -leftOffset.x;
                rightOffset.x = -rightOffset.x;
            }
        }

        public void ConfigureSlot(float phaseOffsetRadians, float initialFireDelay)
        {
            bobPhaseOffset = phaseOffsetRadians;
            fireCooldownTimer = Mathf.Max(0f, initialFireDelay);
        }

        public void SnapToPosition(Vector3 targetWorldPos, Vector3 playerPos)
        {
            anchorPosition = new Vector3(targetWorldPos.x, targetWorldPos.y, 0f);
            hasInitializedPosition = true;
            ApplyPositions(playerPos);
        }

        /// <summary>다른 드론이 방금 쏘았을 때 반 박자가 거의 남지 않았다면 반 박자를 기다립니다.</summary>
        public void HoldFireForHalfBeat(float cooldown)
        {
            float halfBeat = cooldown * 0.5f;
            if (fireCooldownTimer < halfBeat * 0.5f) fireCooldownTimer = halfBeat;
        }

        public int ConsumeMuzzleVariant(int variantCount)
        {
            if (variantCount <= 1) return 0;
            int idx = muzzleVariantCounter % variantCount;
            muzzleVariantCounter = (muzzleVariantCounter + 1) % variantCount;
            return idx;
        }

        public void StepMotionAndVisuals(
            float deltaTime,
            Vector3 playerPos,
            Vector3 targetWorldPos,
            bool snapImmediate,
            ValkyrieFacing facing,
            bool flipX,
            bool rotaryActive,
            bool isFiring,
            int sortingLayerId,
            int playerSortingGroupOrder)
        {
            currentFacing = facing;
            currentFlipX = flipX;
            isRotaryVisual = rotaryActive;

            if (!hasInitializedPosition || snapImmediate)
            {
                anchorPosition = new Vector3(targetWorldPos.x, targetWorldPos.y, 0f);
                hasInitializedPosition = true;
            }
            else if (deltaTime > 0f)
            {
                float t = 1f - Mathf.Exp(-deltaTime / Mathf.Max(0.01f, FollowSmoothTime));
                anchorPosition = Vector3.Lerp(anchorPosition, new Vector3(targetWorldPos.x, targetWorldPos.y, 0f), t);
            }

            if (deltaTime > 0f)
            {
                bobElapsed += deltaTime;
                if (rotaryActive)
                {
                    if (isFiring)
                    {
                        gatlingSpinSpeed = GatlingSpinFps;
                    }
                    else if (gatlingSpinSpeed > 0f)
                    {
                        gatlingSpinSpeed = Mathf.Max(0f, gatlingSpinSpeed - (GatlingSpinFps / GatlingSpinDownDuration) * deltaTime);
                    }

                    if (gatlingSpinSpeed > 0.001f)
                    {
                        gatlingSpinPhase += gatlingSpinSpeed * deltaTime;
                        gatlingFrameIndex = Mathf.FloorToInt(gatlingSpinPhase) & 3;
                    }
                }
                else
                {
                    gatlingSpinSpeed = 0f;
                }
            }

            ApplyPositions(playerPos);
            ApplyMuzzleOffsets();
            ApplySpriteAndSorting(sortingLayerId, playerSortingGroupOrder);
        }

        public bool StepAttack(
            float deltaTime,
            bool attackHeld,
            Vector3 aimWorldPos,
            float effectiveCooldown,
            float shotDamage,
            float projectileSpeed,
            bool plasmaActive,
            float plasmaExplosionDamageRatio,
            float plasmaExplosionRadius,
            GameObject projectilePrefab,
            GameObject muzzlePrefab,
            ObjectPoolManager pool,
            Transform ownerTransform)
        {
            // 한 프레임 이내로 넘친 시간은 다음 발에 이어 주어 프레임 간격 때문에 연사가 느려지지 않게 합니다.
            if (deltaTime > 0f)
            {
                fireCooldownTimer = Mathf.Max(-deltaTime, fireCooldownTimer - deltaTime);
            }

            if (!attackHeld || fireCooldownTimer > 0.00001f || projectilePrefab == null)
            {
                return false;
            }

            fireCooldownTimer = Mathf.Max(0.02f, effectiveCooldown) + Mathf.Min(0f, fireCooldownTimer);

            bool useLeft = nextFireLeft;
            nextFireLeft = !nextFireLeft;
            Transform activeMuzzle = useLeft ? leftMuzzle : rightMuzzle;
            if (activeMuzzle == null) activeMuzzle = transform;

            Vector3 spawnPos = new Vector3(activeMuzzle.position.x, activeMuzzle.position.y, 0f);
            Vector2 toTarget = (Vector2)aimWorldPos - (Vector2)spawnPos;
            Vector2 shotDir = toTarget.sqrMagnitude > 0.0001f
                ? toTarget.normalized
                : (currentFlipX ? Vector2.left : Vector2.right);
            float angle = Mathf.Atan2(shotDir.y, shotDir.x) * Mathf.Rad2Deg;
            Quaternion rot = Quaternion.AngleAxis(angle, Vector3.forward);
            activeMuzzle.rotation = rot;

            // 총구 불꽃 (고정 옵션 활성화 프리팹, 풀 재사용)
            if (muzzlePrefab != null)
            {
                GameObject flashObj = pool != null
                    ? pool.SpawnFromPool(muzzlePrefab, spawnPos, rot, 8)
                    : Instantiate(muzzlePrefab, spawnPos, rot);
                if (flashObj != null)
                {
                    if (flashObj.scene != gameObject.scene)
                    {
                        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(flashObj, gameObject.scene);
                    }
                    if (flashObj.TryGetComponent(out SpriteMuzzleFlashEffect flashEffect))
                    {
                        flashEffect.Play(pool, activeMuzzle, Vector3.zero);
                    }
                }
            }

            // 투사체 (풀 재사용, isChainDamage=true, 온힛/연쇄 과발동 방지)
            GameObject projObj = pool != null
                ? pool.SpawnFromPool(projectilePrefab, spawnPos, rot, 24)
                : Instantiate(projectilePrefab, spawnPos, rot);
            if (projObj == null) return false;

            if (projObj.scene != gameObject.scene)
            {
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(projObj, gameObject.scene);
            }

            projObj.transform.rotation = rot;
            if (projObj.TryGetComponent(out Rigidbody2D rb))
            {
                rb.position = spawnPos;
                rb.rotation = angle;
                rb.angularVelocity = 0f;
                rb.velocity = shotDir * Mathf.Max(1f, projectileSpeed);
            }

            if (projObj.TryGetComponent(out CollisionObject col))
            {
                col.SetProjectileOwner(ownerTransform);
                col.isChainDamage = true;
                col.Configure(
                    shotDamage,
                    EmptyTraits,
                    0f,
                    col.hitEffectPrefab,
                    CombatModifierSnapshot.Empty,
                    secondaryProjectile: true,
                    disableBounce: true);
            }

            if (projObj.TryGetComponent(out PlasmaExplosionModifier plasmaMod))
            {
                if (plasmaActive && plasmaExplosionDamageRatio > 0f && plasmaExplosionRadius > 0f)
                {
                    plasmaMod.Configure(plasmaExplosionDamageRatio, plasmaExplosionRadius * PlasmaExplosionRadiusScale);
                }
                else
                {
                    plasmaMod.ResetState();
                }
            }

            if (projObj.TryGetComponent(out SpriteRenderer projSr) && bodyRenderer != null)
            {
                projSr.sortingLayerID = bodyRenderer.sortingLayerID;
                int projectileOrder = Mathf.Max(10, bodyRenderer.sortingOrder + 2);
                projSr.sortingOrder = projectileOrder;
                if (projSr.sprite != null && projObj.TryGetComponent(out ValkyrieProjectileSortingOrder reveal))
                {
                    // 탄 꼬리가 총구 뒤로 비치지 않도록 그림 절반 길이만큼 나아간 뒤 표시합니다.
                    float halfLength = projSr.sprite.rect.width / Mathf.Max(1f, projSr.sprite.pixelsPerUnit) * 0.5f;
                    reveal.ConfigureSpawnOrder(spawnPos, halfLength, projectileOrder, projectileOrder);
                }
            }

            totalShotsFired++;
            return true;
        }

        private void ApplyPositions(Vector3 playerPos)
        {
            float bobY = Mathf.Sin((bobElapsed / Mathf.Max(0.1f, BobPeriod)) * Mathf.PI * 2f + bobPhaseOffset) * BobAmplitude;
            transform.position = new Vector3(anchorPosition.x, anchorPosition.y + bobY, 0f);
            transform.rotation = Quaternion.identity;

            if (shadowRenderer != null)
            {
                // 발밑 높이에 작은 그림자 유지
                shadowRenderer.transform.position = new Vector3(anchorPosition.x, playerPos.y, 0f);
                shadowRenderer.transform.rotation = Quaternion.identity;
                shadowRenderer.transform.localScale = shadowScale;
                if (shadowSprite != null && shadowRenderer.sprite != shadowSprite)
                {
                    shadowRenderer.sprite = shadowSprite;
                }
            }
        }

        private void ApplyMuzzleOffsets()
        {
            GetMuzzleLocalOffsets(currentFacing, currentFlipX, isRotaryVisual, out Vector2 leftOff, out Vector2 rightOff);
            if (leftMuzzle != null) leftMuzzle.localPosition = new Vector3(leftOff.x, leftOff.y, 0f);
            if (rightMuzzle != null) rightMuzzle.localPosition = new Vector3(rightOff.x, rightOff.y, 0f);
        }

        private void ApplySpriteAndSorting(int sortingLayerId, int playerSortingGroupOrder)
        {
            if (bodyRenderer == null) return;

            int row = ToDirectionRow(currentFacing);
            int col = isRotaryVisual ? (1 + (gatlingFrameIndex & 3)) : 0;
            int idx = row * 5 + col;
            if (escortFrames != null && idx >= 0 && idx < escortFrames.Length && escortFrames[idx] != null)
            {
                if (bodyRenderer.sprite != escortFrames[idx])
                {
                    bodyRenderer.sprite = escortFrames[idx];
                }
            }
            bodyRenderer.flipX = currentFlipX;
            bodyRenderer.sortingLayerID = sortingLayerId;

            bool behindPlayer = currentFacing == ValkyrieFacing.Up || currentFacing == ValkyrieFacing.UpRight;
            bodyRenderer.sortingOrder = behindPlayer
                ? Mathf.Max(1, playerSortingGroupOrder - 1)
                : playerSortingGroupOrder + 2;

            if (shadowRenderer != null)
            {
                shadowRenderer.sortingLayerID = sortingLayerId;
                shadowRenderer.sortingOrder = Mathf.Max(1, playerSortingGroupOrder - 1);
            }
        }

        private static int ToDirectionRow(ValkyrieFacing facing)
        {
            switch (facing)
            {
                case ValkyrieFacing.Down: return 0;
                case ValkyrieFacing.DownRight: return 1;
                case ValkyrieFacing.Right: return 2;
                case ValkyrieFacing.UpRight: return 3;
                case ValkyrieFacing.Up: return 4;
                default: return 2;
            }
        }
    }
}
