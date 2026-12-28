using System;
using System.Collections.Generic;
using Nytherion.Core.Enums;
using Nytherion.Core.Interfaces;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.GamePlay.Dungeon;
using UnityEngine;

namespace Nytherion.GamePlay.Combat
{
    /// <summary>
    /// 창, 봉, 쌍검이 함께 쓰는 근접 콤보 무기입니다.
    /// 동작은 틱(1/30초) 단위의 자세 목록이며, 이펙트와 피해 판정도 같은 틱에 맞춰 나옵니다.
    /// 등급이 높거나 효과 범위가 커지면 이펙트와 판정만 커지고 무기 이미지는 그대로 유지합니다.
    /// </summary>
    [DefaultExecutionOrder(900)] // 조준 회전이 끝난 뒤, 무기 정렬(1000)보다 먼저 자세를 정합니다.
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class ComboMeleeWeapon : WeaponBase
    {
        private const float PixelsPerUnit = 32f;
        private const float TickTime = 1f / 30f;

        [Serializable]
        public struct Pose
        {
            [Tooltip("조준 방향을 0도로 둔 무기 각도")]
            public float angle;
            [Tooltip("조준 방향으로 손을 뻗는 거리(픽셀)")]
            public float reach;
            [Tooltip("날을 뒤집어 듭니다.")]
            public bool flip;
            [Tooltip("이미지 왼쪽 끝에서 손잡이까지의 거리(픽셀)")]
            public float grip;
            public float secondAngle;
            public float secondReach;
            public bool secondFlip;
        }

        [Serializable]
        public sealed class EffectCue
        {
            [Min(0)] public int tick;
            [Tooltip("조준 방향 기준 위치(픽셀)")]
            public Vector2 offset;
            [Tooltip("일반, 고급, 희귀 등급의 프레임입니다. 한 틱에 한 장씩 보여 줍니다.")]
            public Sprite[] frames;
            public Sprite[] epicFrames;
            public Sprite[] legendaryFrames;

            public Sprite[] GetFrames(Rarity rarity)
            {
                if (rarity >= Rarity.Legendary && legendaryFrames != null && legendaryFrames.Length > 0) return legendaryFrames;
                if (rarity >= Rarity.Epic && epicFrames != null && epicFrames.Length > 0) return epicFrames;
                return frames;
            }
        }

        public enum HitShape { Arc, Line }

        [Serializable]
        public sealed class HitCue
        {
            [Min(0)] public int tick;
            [Tooltip("판정을 유지하는 틱 수입니다. 같은 적은 한 번만 맞습니다.")]
            [Min(1)] public int activeTicks = 2;
            [Min(0f)] public float damageRatio = 1f;
            public HitShape shape;
            [Tooltip("부채꼴의 반지름 또는 찌르기가 닿는 거리(픽셀)")]
            [Min(1f)] public float range = 40f;
            [Tooltip("부채꼴의 중심 각도")]
            public float arcCenter;
            [Tooltip("부채꼴의 전체 각도")]
            [Range(1f, 360f)] public float arcAngle = 180f;
            [Tooltip("찌르기 판정의 전체 폭(픽셀)")]
            [Min(1f)] public float lineWidth = 16f;
            [Tooltip("찌르기 판정이 시작되는 위치(픽셀). 음수면 등 뒤까지 닿습니다.")]
            public float lineStart = -8f;
        }

        [Serializable]
        public struct SoundCue
        {
            [Min(0)] public int tick;
            [Tooltip("휘두르기 소리 묶음의 번호")]
            [Min(0)] public int set;
        }

        [Serializable]
        public sealed class Step
        {
            public string name;
            public Pose[] poses;
            public EffectCue[] effects;
            public HitCue[] hits;
            public SoundCue[] sounds;
        }

        [Serializable]
        public sealed class SoundSet
        {
            public AudioClip[] clips;
            [Range(0f, 1f)] public float volume = 0.5f;
        }

        [Header("콤보")]
        [SerializeField] private Step[] comboSteps;
        [Tooltip("대시 중이나 대시 직후에 공격하면 나오는 동작")]
        [SerializeField] private Step dashStep;
        [Tooltip("동작이 끝난 뒤 이 시간(초) 안에 다시 공격하면 다음 콤보로 이어집니다.")]
        [SerializeField, Min(0f)] private float comboResetTime = 0.6f;
        [Tooltip("대시가 시작된 뒤 대시 공격을 낼 수 있는 시간(초)")]
        [SerializeField, Min(0f)] private float dashAttackWindow = 0.35f;

        [Header("자세")]
        [SerializeField] private Pose idlePose;
        [Tooltip("몸 중심에서 손까지의 위치(픽셀)")]
        [SerializeField] private Vector2 handOffset = new Vector2(0f, -2f);
        [Tooltip("공격이 끝나고 원래 자세로 돌아오는 시간(초)")]
        [SerializeField, Min(0f)] private float recoverTime = 0.1f;
        [Tooltip("쌍검처럼 같은 무기를 양손에 듭니다. 두 번째 무기는 몸 뒤쪽 손에 그립니다.")]
        [SerializeField] private bool hasSecondBlade;

        [Header("소리")]
        [SerializeField] private SoundSet[] swingSounds;

        [Header("공격 속도와 범위")]
        [Tooltip("이 쿨타임일 때 원래 속도로 휘두릅니다. 쿨타임이 짧아진 만큼 동작도 빨라집니다.")]
        [SerializeField, Min(0.05f)] private float referenceCooldown = 0.3f;
        [SerializeField, Min(1f)] private float maxPace = 3f;
        [Tooltip("일반, 고급, 희귀, 영웅, 전설 순서의 기본 범위 배율입니다. 이펙트와 판정에만 적용합니다.")]
        [SerializeField] private float[] raritySizeMultipliers = { 1f, 1.08f, 1.16f, 1.25f, 1.35f };
        [Tooltip("효과 범위 증가로 커질 수 있는 최대 배율입니다. 등급별 기본 범위에 곱합니다.")]
        [SerializeField, Min(1f)] private float maxSizeMultiplier = 2f;

        private static int wallMask = -1;

        private readonly HashSet<IDamageable> hitTargets = new HashSet<IDamageable>();
        private Collider2D[] overlapBuffer = new Collider2D[32];
        private SpriteRenderer weaponRenderer;
        private SpriteRenderer secondRenderer;
        private SpriteRenderer effectRenderer;
        private SpriteRenderer ownerRenderer;
        private PlayerController playerController;
        private Transform owner;

        private Step currentStep;
        private float stepTime;
        private float pace = 1f;
        private float damageAtStart;
        private float sizeAtStart = 1f;
        private float swingAngle;
        private float swingMirror = 1f;
        private int processedTick;
        private int hitWindowCue = -1;
        private int nextStepIndex;
        private float lastStepEndTime = float.NegativeInfinity;
        private float usedDashTime = float.NegativeInfinity;

        private Pose shownPose;
        private Pose stepStartPose;
        private float recoverElapsed;
        private bool poseReady;

        private Sprite[] effectFrames;
        private Vector2 effectOffset;
        private float effectTime;

        // 분신이 복제한 무기는 이미지가 꺼져 있으므로 피해만 주고 그림과 소리는 내지 않습니다.
        private bool IsVisible => weaponRenderer != null && weaponRenderer.enabled;

        protected override void Awake()
        {
            base.Awake();
            weaponRenderer = GetComponent<SpriteRenderer>();
            playerController = GetComponentInParent<PlayerController>();
            owner = playerController != null ? playerController.transform : transform.root;
            if (transform.parent != null) ownerRenderer = transform.parent.GetComponentInParent<SpriteRenderer>();
            if (wallMask < 0) wallMask = LayerMask.GetMask("Wall");
            shownPose = idlePose;
            stepStartPose = idlePose;
            recoverElapsed = recoverTime;
        }

        public override bool CanAttack()
        {
            if (weaponData == null || comboSteps == null || comboSteps.Length == 0) return false;
            // 대시 공격은 진행 중인 콤보를 끊고 바로 나옵니다.
            return currentStep == null || CanDashAttack();
        }

        public override void Attack(Vector2 direction, Vector3 targetPosition = default)
        {
            if (!CanAttack()) return;

            if (CanDashAttack())
            {
                usedDashTime = playerController.LastDashTime;
                nextStepIndex = 0;
                BeginStep(dashStep, direction);
                return;
            }

            if (Time.time - lastStepEndTime > comboResetTime) nextStepIndex = 0;
            nextStepIndex %= comboSteps.Length;
            Step step = comboSteps[nextStepIndex];
            nextStepIndex++;
            BeginStep(step, direction);
        }

        public override void AttackEnd() { }

        private bool CanDashAttack()
        {
            return playerController != null && HasPoses(dashStep) &&
                playerController.LastDashTime > usedDashTime &&
                (playerController.IsDashing || Time.time - playerController.LastDashTime <= dashAttackWindow);
        }

        private static bool HasPoses(Step step) => step != null && step.poses != null && step.poses.Length > 0;

        private void BeginStep(Step step, Vector2 direction)
        {
            if (!HasPoses(step)) return;
            if (direction.sqrMagnitude < 0.0001f) direction = Vector2.right;

            lastAttackTime = Time.time;
            currentStep = step;
            stepTime = 0f;
            processedTick = -1;
            hitWindowCue = -1;
            hitTargets.Clear();
            stepStartPose = shownPose;
            effectFrames = null;

            // 휘두르는 도중에 능력치나 조준이 바뀌어도 시작할 때의 값으로 끝까지 진행합니다.
            pace = Mathf.Clamp(referenceCooldown / Mathf.Max(0.02f, EffectiveCooldown), 0.5f, maxPace);
            damageAtStart = weaponData.damage * EffectiveDamageMultiplier;
            sizeAtStart = GetRaritySize() * Mathf.Clamp(EffectSizeMultiplier, 0.25f, maxSizeMultiplier);
            swingAngle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            swingMirror = direction.x < 0f ? -1f : 1f;
        }

        private float GetRaritySize()
        {
            if (raritySizeMultipliers == null || raritySizeMultipliers.Length == 0) return 1f;
            int index = Mathf.Clamp((int)weaponData.rarity, 0, raritySizeMultipliers.Length - 1);
            return Mathf.Max(0.1f, raritySizeMultipliers[index]);
        }

        private void LateUpdate()
        {
            if (currentStep != null) AdvanceStep(Time.deltaTime * pace);
            else recoverElapsed += Time.deltaTime;

            DrawWeapon();
            DrawEffect(Time.deltaTime * pace);
        }

        private void AdvanceStep(float deltaTime)
        {
            int tick = Mathf.FloorToInt(stepTime / TickTime);
            int lastTick = currentStep.poses.Length - 1;
            // 프레임이 끊겨도 건너뛴 틱의 판정과 이펙트를 빠짐없이 처리합니다.
            while (processedTick < Mathf.Min(tick, lastTick))
            {
                processedTick++;
                ProcessTick(processedTick);
                if (currentStep == null) return; // 타격 이벤트로 무기가 꺼진 경우
            }

            if (tick > lastTick)
            {
                shownPose = currentStep.poses[lastTick];
                stepStartPose = shownPose;
                currentStep = null;
                recoverElapsed = 0f;
                lastStepEndTime = Time.time;
                return;
            }

            stepTime += deltaTime;
        }

        private void ProcessTick(int tick)
        {
            Step step = currentStep;
            if (step.effects != null)
                foreach (EffectCue cue in step.effects)
                    if (cue.tick == tick) StartEffect(cue);

            if (step.sounds != null && IsVisible)
                foreach (SoundCue cue in step.sounds)
                    if (cue.tick == tick) PlaySwingSound(cue.set);

            if (step.hits == null) return;
            for (int i = 0; i < step.hits.Length; i++)
            {
                HitCue hit = step.hits[i];
                if (tick < hit.tick || tick >= hit.tick + Mathf.Max(1, hit.activeTicks)) continue;
                if (i < hitWindowCue) continue;
                if (i > hitWindowCue)
                {
                    // 다음 판정이 시작되면 같은 적을 다시 맞힐 수 있습니다.
                    hitWindowCue = i;
                    hitTargets.Clear();
                }
                DealHit(hit);
                if (currentStep != step) return;
            }
        }

        private void DealHit(HitCue hit)
        {
            Vector2 origin = HandPosition;
            float range = hit.range / PixelsPerUnit * sizeAtStart;
            int count;
            do
            {
                count = hit.shape == HitShape.Line
                    ? OverlapLine(hit, origin, range)
                    : Physics2D.OverlapCircleNonAlloc(origin, range, overlapBuffer);
                if (count < overlapBuffer.Length) break;
                Array.Resize(ref overlapBuffer, overlapBuffer.Length * 2);
            } while (true);

            for (int i = 0; i < count; i++)
            {
                Collider2D target = overlapBuffer[i];
                // 앞선 타격으로 파괴되거나 꺼진 대상은 건너뜁니다.
                if (target == null || !target.enabled || !target.gameObject.activeInHierarchy) continue;
                if (hit.shape == HitShape.Arc && !IsInsideArc(hit, origin, target)) continue;
                TryHit(target, origin, damageAtStart * hit.damageRatio);
            }
            Array.Clear(overlapBuffer, 0, count);
        }

        private int OverlapLine(HitCue hit, Vector2 origin, float range)
        {
            float start = hit.lineStart / PixelsPerUnit * sizeAtStart;
            float width = hit.lineWidth / PixelsPerUnit * sizeAtStart;
            Vector2 forward = Quaternion.Euler(0f, 0f, swingAngle) * Vector2.right;
            Vector2 center = origin + forward * ((start + range) * 0.5f);
            return Physics2D.OverlapBoxNonAlloc(center, new Vector2(Mathf.Max(0.01f, range - start), width),
                swingAngle, overlapBuffer);
        }

        private bool IsInsideArc(HitCue hit, Vector2 origin, Collider2D target)
        {
            if (hit.arcAngle >= 359f || target.OverlapPoint(origin)) return true;
            Bounds bounds = target.bounds;
            Vector2 toTarget = (Vector2)bounds.center - origin;
            float distance = toTarget.magnitude;
            float radius = Mathf.Min(bounds.extents.x, bounds.extents.y);
            if (distance <= radius) return true;
            // 몸이 부채꼴에 걸치기만 해도 맞도록 대상의 두께만큼 각도를 넓힙니다.
            float margin = Mathf.Asin(Mathf.Clamp01(radius / distance)) * Mathf.Rad2Deg;
            float center = swingAngle + hit.arcCenter * swingMirror;
            float angle = Mathf.Atan2(toTarget.y, toTarget.x) * Mathf.Rad2Deg;
            return Mathf.Abs(Mathf.DeltaAngle(center, angle)) <= hit.arcAngle * 0.5f + margin;
        }

        private void TryHit(Collider2D collision, Vector2 origin, float damage)
        {
            IDamageable target = collision.GetComponentInParent<IDamageable>();
            if (target == null || hitTargets.Contains(target)) return;

            DestructibleObstacle obstacle = target as DestructibleObstacle;
            if (obstacle != null)
            {
                if (obstacle.IsBroken) return;
            }
            else if (target is BossWitchIcePillarHazard pillar)
            {
                if (!pillar.CanTakeHit || !pillar.IsAttackHitbox(collision)) return;
            }
            else
            {
                if (!CollisionObject.IsEnemyCollider(collision)) return;
                if (target is EnemyBase enemy && enemy.isDead) return;
            }

            // 마지막 타격으로 충돌체가 꺼지기 전에 맞은 위치를 구합니다.
            Vector2 hitPoint = collision.ClosestPoint(origin);
            if (IsBehindWall(origin, hitPoint, collision)) return;
            hitTargets.Add(target);
            Vector2 effectPoint = Vector2.Lerp(hitPoint, collision.bounds.center, 0.5f);

            if (obstacle != null)
            {
                obstacle.RegisterHit();
            }
            else
            {
                DealAttackDamage(target, damage, hitPoint);
                ApplyStatusEffects(target);
            }

            if (weaponData != null)
                WeaponVFXHelper.PlayHitEffect(weaponData.hitEffectPrefab, effectPoint,
                    direction: hitPoint - origin, fixedScale: 1f);
        }

        private static bool IsBehindWall(Vector2 origin, Vector2 point, Collider2D target)
        {
            if (wallMask == 0) return false;
            RaycastHit2D wall = Physics2D.Linecast(origin, point, wallMask);
            // 벽에 붙어 선 상태에서 시작점이 벽과 겹친 경우는 막힌 것으로 보지 않습니다.
            return wall.collider != null && wall.collider != target && !wall.collider.isTrigger && wall.fraction > 0f;
        }

        private void PlaySwingSound(int set)
        {
            if (swingSounds == null || set < 0 || set >= swingSounds.Length) return;
            AudioClip[] clips = swingSounds[set].clips;
            if (clips == null || clips.Length == 0) return;
            PlayWeaponSound(clips[UnityEngine.Random.Range(0, clips.Length)], swingSounds[set].volume);
        }

        private void DrawWeapon()
        {
            if (!IsVisible)
            {
                if (secondRenderer != null) secondRenderer.enabled = false;
                return;
            }

            // 공격 중에는 시작할 때의 방향을 유지하고, 평소에는 조준을 따라갑니다.
            float aim = swingAngle;
            float mirror = swingMirror;
            if (currentStep != null)
            {
                int tick = Mathf.Clamp(processedTick, 0, currentStep.poses.Length - 1);
                Pose from = tick > 0 ? currentStep.poses[tick - 1] : stepStartPose;
                float progress = Mathf.Clamp01((stepTime / TickTime - tick) * 2f);
                shownPose = Blend(from, currentStep.poses[tick], progress, tick == 0);
            }
            else
            {
                float progress = recoverTime > 0f ? Mathf.Clamp01(recoverElapsed / recoverTime) : 1f;
                shownPose = Blend(stepStartPose, idlePose, progress, true);
                Transform aimPoint = transform.parent;
                if (aimPoint != null)
                {
                    mirror = aimPoint.localScale.y < 0f ? -1f : 1f;
                    aim = progress >= 1f || recoverTime <= 0f
                        ? aimPoint.eulerAngles.z
                        : Mathf.LerpAngle(swingAngle, aimPoint.eulerAngles.z, progress);
                }
            }

            PlaceBlade(transform, weaponRenderer.sprite, aim, mirror,
                shownPose.angle, shownPose.reach, shownPose.flip, shownPose.grip);
            if (hasSecondBlade) DrawSecondBlade(aim, mirror);
        }

        private static Pose Blend(Pose from, Pose to, float progress, bool shortestAngle)
        {
            Pose pose = to;
            // 연속 회전은 정해진 방향으로 돌리고, 동작 사이에서는 가까운 쪽으로 이어 줍니다.
            pose.angle = shortestAngle ? Mathf.LerpAngle(from.angle, to.angle, progress) : Mathf.Lerp(from.angle, to.angle, progress);
            pose.secondAngle = shortestAngle
                ? Mathf.LerpAngle(from.secondAngle, to.secondAngle, progress)
                : Mathf.Lerp(from.secondAngle, to.secondAngle, progress);
            pose.reach = Mathf.Lerp(from.reach, to.reach, progress);
            pose.secondReach = Mathf.Lerp(from.secondReach, to.secondReach, progress);
            pose.grip = Mathf.Lerp(from.grip, to.grip, progress);
            return pose;
        }

        private Vector2 HandPosition =>
            (Vector2)(owner != null ? owner.position : transform.position) + handOffset / PixelsPerUnit;

        /// <summary>손잡이를 축으로 회전한 위치에 무기를 놓습니다. 부모의 좌우 반전은 상쇄합니다.</summary>
        private void PlaceBlade(Transform blade, Sprite sprite, float aim, float mirror,
            float angle, float reach, bool flip, float grip)
        {
            float scale = weaponData != null && weaponData.visualScale > 0f ? weaponData.visualScale : 1f;
            float halfWidth = sprite != null ? sprite.rect.width * 0.5f : 32f;
            float worldAngle = aim + angle * mirror;
            Vector2 forward = Quaternion.Euler(0f, 0f, worldAngle) * Vector2.right;
            Vector2 aimForward = Quaternion.Euler(0f, 0f, aim) * Vector2.right;
            Vector2 position = HandPosition + aimForward * (reach / PixelsPerUnit) +
                forward * ((halfWidth - grip) * scale / PixelsPerUnit);
            Place(blade, position, worldAngle, scale, mirror * (flip ? -1f : 1f));
        }

        private void Place(Transform item, Vector2 position, float worldAngle, float scale, float vertical)
        {
            Transform parent = item.parent;
            float parentAngle = parent != null ? parent.eulerAngles.z : 0f;
            float parentMirror = parent != null && parent.localScale.y < 0f ? -1f : 1f;
            item.position = new Vector3(position.x, position.y, owner != null ? owner.position.z : item.position.z);
            item.localRotation = Quaternion.Euler(0f, 0f, (worldAngle - parentAngle) * parentMirror);
            item.localScale = new Vector3(scale, scale * vertical * parentMirror, 1f);
        }

        private void DrawSecondBlade(float aim, float mirror)
        {
            if (secondRenderer == null) secondRenderer = CreateRenderer("SecondBlade");
            secondRenderer.enabled = true;
            secondRenderer.sprite = weaponRenderer.sprite;
            secondRenderer.color = weaponRenderer.color;
            secondRenderer.sortingLayerID = weaponRenderer.sortingLayerID;
            // 앞을 볼 때는 두 번째 검을 몸 뒤쪽 손에, 위를 볼 때는 첫 번째 검과 함께 몸 뒤에 둡니다.
            int order = weaponRenderer.sortingOrder - 1;
            if (ownerRenderer != null) order = Mathf.Min(order, ownerRenderer.sortingOrder - 1);
            secondRenderer.sortingOrder = order;
            PlaceBlade(secondRenderer.transform, secondRenderer.sprite, aim, mirror,
                shownPose.secondAngle, shownPose.secondReach, shownPose.secondFlip, shownPose.grip);
        }

        private void StartEffect(EffectCue cue)
        {
            if (!IsVisible) return;
            effectFrames = cue.GetFrames(weaponData != null ? weaponData.rarity : Rarity.Common);
            effectOffset = cue.offset;
            effectTime = 0f;
        }

        private void DrawEffect(float deltaTime)
        {
            int frame = Mathf.FloorToInt(effectTime / TickTime);
            if (effectFrames == null || frame >= effectFrames.Length || !IsVisible)
            {
                effectFrames = null;
                if (effectRenderer != null) effectRenderer.enabled = false;
                return;
            }

            if (effectRenderer == null) effectRenderer = CreateRenderer("SwingEffect");
            effectRenderer.enabled = true;
            effectRenderer.sprite = effectFrames[frame];
            effectRenderer.sortingLayerID = weaponRenderer.sortingLayerID;
            effectRenderer.sortingOrder = (ownerRenderer != null
                ? Mathf.Max(weaponRenderer.sortingOrder, ownerRenderer.sortingOrder)
                : weaponRenderer.sortingOrder) + 2;

            Vector2 offset = new Vector2(effectOffset.x, effectOffset.y * swingMirror) * (sizeAtStart / PixelsPerUnit);
            Vector2 position = HandPosition + (Vector2)(Quaternion.Euler(0f, 0f, swingAngle) * offset);
            Place(effectRenderer.transform, position, swingAngle, sizeAtStart, swingMirror);
            effectTime += deltaTime;
        }

        private SpriteRenderer CreateRenderer(string objectName)
        {
            // 무기 자세와 크기에 영향을 받지 않도록 무기 옆에 별도 오브젝트로 그립니다.
            var item = new GameObject(objectName);
            item.layer = gameObject.layer;
            item.transform.SetParent(transform.parent, false);
            SpriteRenderer itemRenderer = item.AddComponent<SpriteRenderer>();
            itemRenderer.sharedMaterial = weaponRenderer.sharedMaterial;
            return itemRenderer;
        }

        private void OnDisable()
        {
            currentStep = null;
            effectFrames = null;
            hitTargets.Clear();
            shownPose = idlePose;
            stepStartPose = idlePose;
            recoverElapsed = recoverTime;
            if (secondRenderer != null) secondRenderer.enabled = false;
            if (effectRenderer != null) effectRenderer.enabled = false;
        }

        private void OnDestroy()
        {
            if (secondRenderer != null) Destroy(secondRenderer.gameObject);
            if (effectRenderer != null) Destroy(effectRenderer.gameObject);
        }
    }
}
