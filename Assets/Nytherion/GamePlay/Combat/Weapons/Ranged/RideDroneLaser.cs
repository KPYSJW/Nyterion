using System.Collections.Generic;
using Nytherion.Core.Interfaces;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.GamePlay.Characters.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace Nytherion.GamePlay.Combat
{
    public enum RideDroneLaserState
    {
        Idle = 0,
        Charging = 1,
        Firing = 2,
        Ending = 3
    }

    /// <summary>
    /// 집속 수정(DroneFocusCrystal)의 예열·타일링 빔·총구·벽 적중 연출과 관통 틱 피해를 담당합니다.
    /// 빔 본체는 SpriteDrawMode.Tiled(scale=1)로 가로 타일링해 늘려 뭉개지지 않게 합니다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RideDroneLaser : MonoBehaviour
    {
        private const int BeamStartFrameCount = 2;  // 0-1
        private const int BeamLoopStartFrame = 2;   // 2-5
        private const int BeamLoopFrameCount = 4;
        private const int BeamEndStartFrame = 6;    // 6-8
        private const int BeamEndFrameCount = 3;
        private const int MuzzleLoopFrameCount = 4; // 0-3
        private const int MuzzleEndStartFrame = 4;  // 4-6
        private const int MuzzleEndFrameCount = 3;
        private const float BeamTileHeightUnits = 24f / 32f;

        private const int BeamInternalOrder = 0;
        private const int ImpactInternalOrder = 1;
        private const int MuzzleInternalOrder = 2;
        private const int ChargeInternalOrder = 2;

        private static readonly Collider2D[] OverlapBuffer = new Collider2D[64];
        private readonly List<RaycastHit2D> wallHitResults = new List<RaycastHit2D>(32);

        [Header("자식 렌더러 및 정렬 그룹")]
        [SerializeField] private SortingGroup sortingGroup;
        [SerializeField] private SpriteRenderer chargeRenderer;
        [SerializeField] private SpriteRenderer beamRenderer;
        [SerializeField] private SpriteRenderer muzzleRenderer;
        [SerializeField] private SpriteRenderer impactRenderer;

        [Header("스프라이트 시트")]
        [SerializeField] private Sprite[] chargeFrames; // 48x48 x 8
        [SerializeField] private Sprite[] beamFrames;   // 32x24 x 9 (FullRect)
        [SerializeField] private Sprite[] muzzleFrames; // 48x48 x 7 (0-3 반복, 4-6 소멸)
        [SerializeField] private Sprite[] impactFrames; // 48x48 x 4

        [Header("빔 시각 오프셋")]
        [Tooltip("빔 그림이 원점보다 앞쪽에서 시작하는 거리(유닛). 피해 판정과 벽 검사 원점·길이는 변하지 않습니다.")]
        [SerializeField, Min(0f)] private float beamVisualStartOffset = 0.25f;

        [Header("프레임 시간(초)")]
        [SerializeField, Min(0.01f)] private float chargeFrameDuration = 0.07f;
        [SerializeField, Min(0.01f)] private float beamStartFrameDuration = 0.04f;
        [SerializeField, Min(0.01f)] private float beamLoopFrameDuration = 0.06f;
        [SerializeField, Min(0.01f)] private float beamEndFrameDuration = 0.05f;
        [SerializeField, Min(0.01f)] private float muzzleFrameDuration = 0.06f;
        [SerializeField, Min(0.01f)] private float impactFrameDuration = 0.06f;

        private readonly HashSet<IDamageable> damagedTargets = new HashSet<IDamageable>();

        private RideDroneLaserState state = RideDroneLaserState.Idle;
        private float stateElapsed;
        private float beamDuration = 0.6f;
        private float tickInterval = 0.1f;
        private float tickDamage;
        private float maxLength = 7f;
        private float beamWidth = 0.4f;
        private int ticksDealt;
        private int maxTicks;
        private Vector2 currentOrigin;
        private Vector2 currentDirection = Vector2.right;
        private float currentLength;
        private bool hitWall;
        private int currentSortingOrder;

        public RideDroneLaserState State => state;
        public bool IsBusy => state != RideDroneLaserState.Idle;
        public float CurrentLength => currentLength;
        public bool HitWall => hitWall;
        public int TotalDamageTicks => ticksDealt;
        public int CurrentSortingOrder => currentSortingOrder;
        public float BeamVisualStartOffset => beamVisualStartOffset;
        public SortingGroup RootSortingGroup => sortingGroup;
        public SpriteRenderer BeamRenderer => beamRenderer;
        public SpriteRenderer ImpactRenderer => impactRenderer;
        public SpriteRenderer ChargeRenderer => chargeRenderer;
        public SpriteRenderer MuzzleRenderer => muzzleRenderer;

        private void Awake()
        {
            EnsureSortingGroup();
            HideAllRenderers();
        }

        public void BeginCharge(
            Vector2 origin,
            Vector2 direction,
            float durationSeconds,
            float intervalSeconds,
            float damagePerTick,
            float length,
            float width,
            int sortingLayerId,
            int sortingOrder)
        {
            beamDuration = Mathf.Max(0.05f, durationSeconds);
            tickInterval = Mathf.Max(0.02f, intervalSeconds);
            tickDamage = Mathf.Max(0f, damagePerTick);
            maxLength = Mathf.Max(0.2f, length);
            beamWidth = Mathf.Max(0.05f, width);
            maxTicks = Mathf.Max(1, Mathf.RoundToInt(beamDuration / tickInterval));
            ticksDealt = 0;
            hitWall = false;
            currentLength = 0f;

            state = RideDroneLaserState.Charging;
            stateElapsed = 0f;

            SyncPoseAndSorting(origin, direction, sortingLayerId, sortingOrder);
            HideAllRenderers();
            if (chargeRenderer != null)
            {
                chargeRenderer.enabled = true;
                ApplySprite(chargeRenderer, chargeFrames, 0);
            }
        }

        public void CancelImmediate()
        {
            state = RideDroneLaserState.Idle;
            stateElapsed = 0f;
            hitWall = false;
            currentLength = 0f;
            HideAllRenderers();
        }

        public void SyncPoseAndSorting(Vector2 origin, Vector2 direction, int sortingLayerId, int sortingOrder)
        {
            currentOrigin = origin;
            if (direction.sqrMagnitude > 0.0001f)
            {
                currentDirection = direction.normalized;
            }

            currentSortingOrder = sortingOrder;
            float angle = Mathf.Atan2(currentDirection.y, currentDirection.x) * Mathf.Rad2Deg;
            transform.position = new Vector3(currentOrigin.x, currentOrigin.y, 0f);
            transform.rotation = Quaternion.AngleAxis(angle, Vector3.forward);
            transform.localScale = Vector3.one;

            EnsureSortingGroup();
            if (sortingGroup != null)
            {
                sortingGroup.sortingLayerID = sortingLayerId;
                sortingGroup.sortingOrder = sortingOrder;
            }

            // SortingGroup 내부 순서를 고정해 발사 이펙트가 항상 빔 위에 그려지게 합니다.
            ApplySorting(beamRenderer, sortingLayerId, BeamInternalOrder);
            ApplySorting(impactRenderer, sortingLayerId, ImpactInternalOrder);
            ApplySorting(muzzleRenderer, sortingLayerId, MuzzleInternalOrder);
            ApplySorting(chargeRenderer, sortingLayerId, ChargeInternalOrder);
        }

        public void Step(float deltaTime, Vector2 origin, Vector2 direction, int sortingLayerId, int sortingOrder)
        {
            if (state == RideDroneLaserState.Idle) return;

            SyncPoseAndSorting(origin, direction, sortingLayerId, sortingOrder);
            if (deltaTime <= 0f) return;

            stateElapsed += deltaTime;

            switch (state)
            {
                case RideDroneLaserState.Charging:
                    UpdateCharging();
                    break;
                case RideDroneLaserState.Firing:
                    UpdateFiring();
                    break;
                case RideDroneLaserState.Ending:
                    UpdateEnding();
                    break;
            }
        }

        private void UpdateCharging()
        {
            int count = chargeFrames != null && chargeFrames.Length > 0 ? chargeFrames.Length : 8;
            float chargeTotal = count * chargeFrameDuration;
            int frameIndex = Mathf.FloorToInt(stateElapsed / chargeFrameDuration);

            if (stateElapsed >= chargeTotal)
            {
                BeginFiringPhase();
                return;
            }

            if (chargeRenderer != null)
            {
                chargeRenderer.enabled = true;
                ApplySprite(chargeRenderer, chargeFrames, Mathf.Clamp(frameIndex, 0, count - 1));
            }
        }

        private void BeginFiringPhase()
        {
            state = RideDroneLaserState.Firing;
            stateElapsed = 0f;
            ticksDealt = 0;

            if (chargeRenderer != null) chargeRenderer.enabled = false;
            if (beamRenderer != null)
            {
                beamRenderer.enabled = true;
                beamRenderer.drawMode = SpriteDrawMode.Tiled;
                beamRenderer.tileMode = SpriteTileMode.Continuous;
                beamRenderer.transform.localScale = Vector3.one;
            }
            if (muzzleRenderer != null) muzzleRenderer.enabled = true;

            UpdateBeamGeometryAndFrames(isEnding: false);
            DealPiercingDamageTick();
        }

        private void UpdateFiring()
        {
            UpdateBeamGeometryAndFrames(isEnding: false);

            while (ticksDealt < maxTicks && stateElapsed >= ticksDealt * tickInterval)
            {
                DealPiercingDamageTick();
            }

            if (stateElapsed >= beamDuration)
            {
                state = RideDroneLaserState.Ending;
                stateElapsed = 0f;
                if (impactRenderer != null) impactRenderer.enabled = false;
                UpdateBeamGeometryAndFrames(isEnding: true);
            }
        }

        private void UpdateEnding()
        {
            float endTotal = BeamEndFrameCount * beamEndFrameDuration;
            if (stateElapsed >= endTotal)
            {
                CancelImmediate();
                return;
            }

            UpdateBeamGeometryAndFrames(isEnding: true);
        }

        private void UpdateBeamGeometryAndFrames(bool isEnding)
        {
            ResolveWallDistance(out currentLength, out hitWall);

            if (beamRenderer != null)
            {
                float visualStart = Mathf.Max(0f, beamVisualStartOffset);
                float visualLength = currentLength - visualStart;
                if (visualLength <= 0.001f)
                {
                    beamRenderer.enabled = false;
                }
                else
                {
                    int beamFrame;
                    if (isEnding)
                    {
                        int endOffset = Mathf.Min(BeamEndFrameCount - 1, Mathf.FloorToInt(stateElapsed / beamEndFrameDuration));
                        beamFrame = BeamEndStartFrame + endOffset;
                    }
                    else
                    {
                        float startPhaseDuration = BeamStartFrameCount * beamStartFrameDuration;
                        if (stateElapsed < startPhaseDuration)
                        {
                            beamFrame = Mathf.Min(BeamStartFrameCount - 1, Mathf.FloorToInt(stateElapsed / beamStartFrameDuration));
                        }
                        else
                        {
                            float loopElapsed = stateElapsed - startPhaseDuration;
                            int loopOffset = Mathf.FloorToInt(loopElapsed / beamLoopFrameDuration) % BeamLoopFrameCount;
                            beamFrame = BeamLoopStartFrame + loopOffset;
                        }
                    }

                    beamRenderer.enabled = true;
                    ApplySprite(beamRenderer, beamFrames, beamFrame);
                    beamRenderer.drawMode = SpriteDrawMode.Tiled;
                    beamRenderer.tileMode = SpriteTileMode.Continuous;
                    beamRenderer.transform.localScale = Vector3.one;
                    beamRenderer.size = new Vector2(visualLength, BeamTileHeightUnits);
                    beamRenderer.transform.localPosition = new Vector3(visualStart + visualLength * 0.5f, 0f, 0f);
                    beamRenderer.transform.localRotation = Quaternion.identity;
                }
            }

            if (muzzleRenderer != null)
            {
                if (isEnding)
                {
                    if (muzzleFrames != null && muzzleFrames.Length > MuzzleEndStartFrame)
                    {
                        int availableEndCount = Mathf.Min(MuzzleEndFrameCount, muzzleFrames.Length - MuzzleEndStartFrame);
                        int endOffset = Mathf.Min(availableEndCount - 1, Mathf.FloorToInt(stateElapsed / beamEndFrameDuration));
                        muzzleRenderer.enabled = true;
                        ApplySprite(muzzleRenderer, muzzleFrames, MuzzleEndStartFrame + endOffset);
                    }
                    else
                    {
                        muzzleRenderer.enabled = false;
                    }
                }
                else
                {
                    int loopCount = muzzleFrames != null && muzzleFrames.Length > 0
                        ? Mathf.Min(MuzzleLoopFrameCount, muzzleFrames.Length)
                        : 1;
                    int muzzleFrame = Mathf.FloorToInt(stateElapsed / muzzleFrameDuration) % loopCount;
                    muzzleRenderer.enabled = true;
                    ApplySprite(muzzleRenderer, muzzleFrames, muzzleFrame);
                }

                muzzleRenderer.transform.localPosition = Vector3.zero;
                muzzleRenderer.transform.localRotation = Quaternion.identity;
                muzzleRenderer.transform.localScale = Vector3.one;
            }

            if (impactRenderer != null)
            {
                bool showImpact = !isEnding && hitWall;
                impactRenderer.enabled = showImpact;
                if (showImpact)
                {
                    int iCount = impactFrames != null && impactFrames.Length > 0 ? impactFrames.Length : 1;
                    int impactFrame = Mathf.FloorToInt(stateElapsed / impactFrameDuration) % iCount;
                    ApplySprite(impactRenderer, impactFrames, impactFrame);
                    impactRenderer.transform.localPosition = new Vector3(currentLength, 0f, 0f);
                    impactRenderer.transform.localRotation = Quaternion.identity;
                    impactRenderer.transform.localScale = Vector3.one;
                }
            }
        }

        private void ResolveWallDistance(out float length, out bool wallFound)
        {
            length = maxLength;
            wallFound = false;

            // List<RaycastHit2D> 오버로드를 사용해 경로에 적·트리거가 많아도 버퍼 잘림 없이 가장 가까운 벽을 찾습니다.
            ContactFilter2D filter = new ContactFilter2D { useTriggers = true };
            wallHitResults.Clear();
            int count = Physics2D.Raycast(currentOrigin, currentDirection, filter, wallHitResults, maxLength);
            float bestDist = maxLength;
            for (int i = 0; i < count; i++)
            {
                RaycastHit2D hit = wallHitResults[i];
                Collider2D col = hit.collider;
                if (col == null) continue;
                if (!IsWallOrObstacle(col)) continue;
                if (hit.distance < bestDist)
                {
                    bestDist = hit.distance;
                    wallFound = true;
                }
            }

            length = bestDist;
        }

        private static bool IsWallOrObstacle(Collider2D collider)
        {
            int obstacleMask = CollisionObject.ObstacleMask;
            for (Transform t = collider.transform; t != null; t = t.parent)
            {
                if (t.CompareTag("Wall")) return true;
                if (!collider.isTrigger && (obstacleMask & (1 << t.gameObject.layer)) != 0) return true;
            }
            return false;
        }

        private void DealPiercingDamageTick()
        {
            ticksDealt++;
            if (currentLength <= 0.01f) return;

            Vector2 boxCenter = currentOrigin + currentDirection * (currentLength * 0.5f);
            Vector2 boxSize = new Vector2(currentLength, beamWidth);
            float angle = Mathf.Atan2(currentDirection.y, currentDirection.x) * Mathf.Rad2Deg;

            damagedTargets.Clear();
            int hitCount = Physics2D.OverlapBoxNonAlloc(boxCenter, boxSize, angle, OverlapBuffer);
            for (int i = 0; i < hitCount; i++)
            {
                Collider2D hit = OverlapBuffer[i];
                if (hit == null) continue;
                if (hit.CompareTag("Player") || hit.GetComponentInParent<PlayerHealth>() != null) continue;
                if (!CollisionObject.IsEnemyCollider(hit)) continue;

                EnemyBase enemy = hit.GetComponentInParent<EnemyBase>();
                if (enemy != null)
                {
                    if (enemy.isDead || !enemy.isActiveAndEnabled) continue;
                    if (!damagedTargets.Add(enemy)) continue;
                    // isChain=true로 호출해 레이저 피해가 레이저나 연쇄 유물을 재발동하지 않게 합니다.
                    enemy.TakeDamage(tickDamage, true, null, hit.ClosestPoint(boxCenter));
                    continue;
                }

                IDamageable damageable = hit.GetComponentInParent<IDamageable>();
                if (damageable is MonoBehaviour behaviour && behaviour.isActiveAndEnabled && damagedTargets.Add(damageable))
                {
                    damageable.TakeDamage(tickDamage);
                }
            }
        }

        private static void ApplySprite(SpriteRenderer renderer, Sprite[] list, int index)
        {
            if (renderer == null || list == null || list.Length == 0) return;
            int safe = Mathf.Clamp(index, 0, list.Length - 1);
            if (list[safe] != null) renderer.sprite = list[safe];
        }

        private static void ApplySorting(SpriteRenderer renderer, int layerId, int order)
        {
            if (renderer == null) return;
            renderer.sortingLayerID = layerId;
            renderer.sortingOrder = order;
        }

        private void EnsureSortingGroup()
        {
            if (sortingGroup == null)
            {
                sortingGroup = GetComponent<SortingGroup>();
                if (sortingGroup == null)
                {
                    sortingGroup = gameObject.AddComponent<SortingGroup>();
                }
            }
        }

        private void HideAllRenderers()
        {
            if (chargeRenderer != null) chargeRenderer.enabled = false;
            if (beamRenderer != null) beamRenderer.enabled = false;
            if (muzzleRenderer != null) muzzleRenderer.enabled = false;
            if (impactRenderer != null) impactRenderer.enabled = false;
        }
    }
}
