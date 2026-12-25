using System.Collections.Generic;
using Nytherion.Data.ScriptableObjects.Skill;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.GamePlay.Combat;
using UnityEngine;
using UnityEngine.AI;

namespace Nytherion.GamePlay.Skills
{
    public sealed class ShieldBashSkill : SkillBase
    {
        private const float Skin = 0.02f;
        private readonly HashSet<EnemyBase> damaged = new HashSet<EnemyBase>();
        private readonly Dictionary<EnemyBase, EnemyMovementLock> pushed = new Dictionary<EnemyBase, EnemyMovementLock>();
        private readonly List<RaycastHit2D> contacts = new List<RaycastHit2D>();
        private readonly List<RaycastHit2D> bodyContacts = new List<RaycastHit2D>();
        private PlayerController controller;
        private Rigidbody2D body;
        private Collider2D[] bodyColliders;
        private SpriteRenderer shield, bash, smoke;
        private ShieldBashState movementState;
        private Vector2 direction;
        private Vector3 smokePosition;
        private float elapsed, damage, size;
        private bool running, blocked, controlsMovement;
        private ShieldBashSkillData Data => (ShieldBashSkillData)skillData;

        public override bool CanUse()
        {
            if (!base.CanUse() || running || caster == null || !caster.gameObject.activeInHierarchy ||
                !(skillData is ShieldBashSkillData data) || !data.HasValidFrames) return false;
            PlayerController player = caster.GetComponent<PlayerController>();
            PlayerHealth health = caster.GetComponent<PlayerHealth>();
            return player != null && player.isActiveAndEnabled && !player.IsDashing && !player.IsKnockedBack &&
                caster.GetComponent<Rigidbody2D>() != null && (health == null || health.CurrentHealth > 0f);
        }

        protected override void Activate()
        {
            controller = caster.GetComponent<PlayerController>();
            body = caster.GetComponent<Rigidbody2D>();
            bodyColliders = caster.GetComponents<Collider2D>();
            PlayerCombat combat = caster.GetComponent<PlayerCombat>();
            direction = firePoint != null ? (Vector2)firePoint.right :
                combat != null ? combat.LastAttackDirection : controller.IsFacingRight ? Vector2.right : Vector2.left;
            if (direction.sqrMagnitude < 0.001f) direction = Vector2.right;
            direction.Normalize();
            size = EffectSizeMultiplier;
            damage = ApplySkillDamage(Data.damage * Data.GetBaseDamageMultiplier(CurrentSkillLevel));
            elapsed = 0f;
            smokePosition = caster.position;
            blocked = false;
            damaged.Clear();
            running = controlsMovement = true;
            if (shield == null) shield = CreateVisual("Shield");
            if (bash == null) bash = CreateVisual("Bash");
            if (smoke == null) smoke = CreateVisual("GroundSmoke");
            movementState = new ShieldBashState(this);
            controller.ChangeState(movementState);
            controller.NotifyCombatActivity();
            UpdateVisual();
        }

        private SpriteRenderer CreateVisual(string label)
        {
            GameObject visual = new GameObject(label);
            visual.transform.SetParent(transform, false);
            return visual.AddComponent<SpriteRenderer>();
        }

        private void FixedUpdate()
        {
            if (!running) return;
            PlayerHealth health = caster != null ? caster.GetComponent<PlayerHealth>() : null;
            if (caster == null || !caster.gameObject.activeInHierarchy || controller == null ||
                !controller.isActiveAndEnabled || (health != null && health.CurrentHealth <= 0f)) { Cancel(); return; }
            Advance(Time.fixedDeltaTime);
        }

        private void Advance(float deltaTime)
        {
            float previous = elapsed;
            elapsed += Mathf.Max(0f, deltaTime);
            float dashEnd = Data.OpeningDuration + Data.DashDuration;
            float movingTime = Mathf.Max(0f, Mathf.Min(elapsed, dashEnd) - Mathf.Max(previous, Data.OpeningDuration));
            if (controlsMovement && !blocked && movingTime > 0f)
                MoveDash(movingTime * Mathf.Max(0f, Data.range) / Data.DashDuration);
            if (controlsMovement && elapsed >= dashEnd) ReleaseMovement();
            if (elapsed >= Data.Duration) { Cancel(); return; }
            UpdateVisual();
        }

        private void LateUpdate() { if (running) UpdateVisual(); }

        private void UpdateVisual()
        {
            float fps = Mathf.Max(1f, Data.framesPerSecond);
            float bashTime = elapsed - Data.OpeningDuration;
            int shieldFrame = bashTime < Data.DashDuration ? Mathf.Min(2, Mathf.FloorToInt(elapsed * fps)) :
                3 + Mathf.FloorToInt((bashTime - Data.DashDuration) * fps + 0.00001f);
            int bashFrame = Mathf.FloorToInt(bashTime * fps + 0.00001f);
            shield.enabled = shieldFrame < 7;
            bash.enabled = bashFrame >= 0 && bashFrame < Data.bashFrames.Length;
            int smokeFrame = bashFrame - 2;
            smoke.enabled = smokeFrame >= 0 && smokeFrame < Data.smokeFrames.Length;
            shield.sprite = Data.shieldFrames[Mathf.Clamp(shieldFrame, 0, 6)];
            bash.sprite = Data.bashFrames[Mathf.Clamp(bashFrame, 0, Data.bashFrames.Length - 1)];
            smoke.sprite = Data.smokeFrames[Mathf.Clamp(smokeFrame, 0, Data.smokeFrames.Length - 1)];
            SpriteRenderer playerSprite = caster.GetComponent<SpriteRenderer>();
            ConfigureVisual(shield, playerSprite);
            ConfigureVisual(bash, playerSprite);
            bash.sortingOrder = shield.sortingOrder + 1;
            // 바닥 연기는 실드와 분리된 월드 위치에서 이동 반대 방향으로 퍼집니다.
            Vector2 smokeDirection = -direction;
            smoke.transform.SetPositionAndRotation(smokePosition,
                Quaternion.Euler(0f, 0f, Mathf.Atan2(smokeDirection.y, smokeDirection.x) * Mathf.Rad2Deg));
            smoke.transform.localScale = Vector3.one * Data.visualScale * size;
            smoke.flipY = smokeDirection.x < 0f;
            // 피벗이 연기 발생점입니다. 회전 후 전체 하단을 맞추면 상하 방향의 궤적이 밀립니다.
            smoke.sortingLayerID = playerSprite != null ? playerSprite.sortingLayerID : 0;
            smoke.sortingOrder = playerSprite != null ? playerSprite.sortingOrder - 1 : 0;
        }

        private void ConfigureVisual(SpriteRenderer visual, SpriteRenderer playerSprite)
        {
            visual.transform.SetPositionAndRotation(caster.position + (Vector3)(direction * Data.shieldOffset * size),
                Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg));
            visual.transform.localScale = Vector3.one * Data.visualScale * size;
            // 왼쪽 조준의 회전으로 뒤집힌 상하를 보정해 좌우로만 반전합니다.
            visual.flipY = direction.x < 0f;
            SortActivationEffectAboveWeapon(visual, playerSprite);
        }

        // 원본 알파 픽셀 외곽을 변환하므로 투명 여백·회전·반전·부모 배율에 영향을 받지 않습니다.
        private float VisibleBottom(SpriteRenderer visual)
        {
            float bottom = float.PositiveInfinity;
            if (Data.TryGetOutline(visual.sprite, out Vector2[] points))
            {
                foreach (Vector2 point in points) bottom = Mathf.Min(bottom, WorldPixelY(visual, point));
            }
            else
            {
                Bounds bounds = HolyVisibleSpriteBounds.GetLocalBounds(visual.sprite);
                for (int i = 0; i < 4; i++)
                    bottom = Mathf.Min(bottom, WorldPixelY(visual, new Vector2(
                        i % 2 == 0 ? bounds.min.x : bounds.max.x, i < 2 ? bounds.min.y : bounds.max.y)));
            }
            return bottom;
        }

        private static float WorldPixelY(SpriteRenderer visual, Vector2 point)
        {
            if (visual.flipX) point.x = -point.x;
            if (visual.flipY) point.y = -point.y;
            return visual.transform.TransformPoint(point).y;
        }

        public static bool IsBoss(EnemyBase enemy) => enemy != null &&
            (enemy is BossDemonSlimeEnemy || enemy is BossGameMasterEnemy ||
             enemy.GetComponent<BossKnightCombatBehavior>() != null ||
             enemy.GetComponent<BossWitchBasicAttackBehavior>() != null);

        private ContactFilter2D Filter()
        {
            ContactFilter2D filter = new ContactFilter2D { useTriggers = false };
            filter.SetLayerMask(Data.targetLayers.value | Data.obstacleLayers.value);
            return filter;
        }

        private bool Blocks(Collider2D hit)
        {
            if (hit == null || hit.isTrigger || hit.transform.IsChildOf(caster)) return false;
            EnemyBase enemy = hit.GetComponentInParent<EnemyBase>();
            if (enemy != null) return !enemy.isDead && IsBoss(enemy);
            return (Data.obstacleLayers.value & (1 << hit.gameObject.layer)) != 0;
        }

        private void MoveDash(float distance)
        {
            Physics2D.SyncTransforms();
            float allowed = distance;
            foreach (Collider2D collider in bodyColliders)
            {
                if (collider == null || collider.isTrigger || !collider.enabled) continue;
                bodyContacts.Clear();
                collider.Cast(direction, Filter(), bodyContacts, distance + Skin);
                foreach (RaycastHit2D hit in bodyContacts)
                    if (Blocks(hit.collider)) allowed = Mathf.Min(allowed, Mathf.Max(0f, hit.distance - Skin));
            }
            contacts.Clear();
            Vector2 origin = body.position + direction * Data.shieldOffset * size;
            caster.gameObject.scene.GetPhysicsScene2D().BoxCast(origin, Data.hitboxSize * size,
                Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg, direction, distance + Skin, Filter(), contacts);
            foreach (RaycastHit2D hit in contacts)
                if (Blocks(hit.collider)) allowed = Mathf.Min(allowed, Mathf.Max(0f, hit.distance - Skin));
            foreach (RaycastHit2D hit in contacts)
            {
                // 차단물 뒤의 적과 큰 감지 트리거에는 피해를 주지 않습니다.
                if (hit.distance > allowed + Skin * 1.1f) continue;
                EnemyBase enemy = hit.collider != null ? hit.collider.GetComponentInParent<EnemyBase>() : null;
                if (enemy == null || enemy.isDead || !damaged.Add(enemy)) continue;
                Sounds.PlayImpact();
                enemy.TakeDamage(damage);
                if (enemy.isDead || !enemy.gameObject.activeInHierarchy || IsBoss(enemy)) continue;
                EnemyMovementLock movementLock = enemy.GetComponent<EnemyMovementLock>();
                if (movementLock == null) movementLock = enemy.gameObject.AddComponent<EnemyMovementLock>();
                movementLock.Acquire(this);
                pushed.Add(enemy, movementLock);
            }
            // 밀린 적이 벽·보스·다른 속박에 막히면 플레이어도 그 앞에서 멈춥니다.
            foreach (var pair in pushed)
            {
                if (pair.Key == null || pair.Key.isDead || !pair.Key.gameObject.activeInHierarchy) continue;
                float pushDistance = GetPushDistance(pair.Key, allowed * Mathf.Max(1f, Data.pushMultiplier));
                if (!pair.Value.TryDisplace(this, direction * pushDistance)) pushDistance = 0f;
                allowed = Mathf.Min(allowed, pushDistance);
            }
            body.position += direction * allowed;
            body.velocity = Vector2.zero;
            if (allowed < distance - 0.001f) blocked = true;
        }

        private float GetPushDistance(EnemyBase enemy, float distance)
        {
            if (distance <= 0f || !enemy.TryGetGroundHitBounds(out Bounds bounds)) return 0f;
            bodyContacts.Clear();
            enemy.gameObject.scene.GetPhysicsScene2D().BoxCast(bounds.center, (Vector2)bounds.size * 0.95f, 0f,
                direction, distance + Skin, Filter(), bodyContacts);
            foreach (RaycastHit2D hit in bodyContacts)
                if (hit.collider.GetComponentInParent<EnemyBase>() != enemy && Blocks(hit.collider))
                    distance = Mathf.Min(distance, Mathf.Max(0f, hit.distance - Skin));
            NavMeshAgent agent = enemy.GetComponent<NavMeshAgent>();
            if (agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh)
            {
                Vector3 target = enemy.transform.position + (Vector3)(direction * distance);
                NavMeshQueryFilter navFilter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
                if (!NavMesh.SamplePosition(target, out NavMeshHit navHit, 0.2f, navFilter) ||
                    Vector2.Distance(target, navHit.position) > 0.05f || agent.Raycast(target, out NavMeshHit _)) return 0f;
            }
            return distance;
        }

        private void ReleaseMovement()
        {
            bool owned = controlsMovement;
            controlsMovement = false;
            foreach (var pair in pushed) if (pair.Value != null) pair.Value.Release(this);
            pushed.Clear();
            if (owned)
            {
                if (caster != null)
                {
                    smokePosition = body != null ? (Vector3)body.position : caster.position;
                    smokePosition.z = caster.position.z;
                    SpriteRenderer playerSprite = caster.GetComponent<SpriteRenderer>();
                    if (playerSprite != null && playerSprite.sprite != null)
                        smokePosition.y += VisibleBottom(playerSprite) - caster.position.y;
                }
                if (body != null) body.velocity = Vector2.zero;
                if (controller != null) controller.ChangeState(new IdleState());
            }
        }

        private void Cancel()
        {
            running = false;
            ReleaseMovement();
            if (shield != null) shield.enabled = false;
            if (bash != null) bash.enabled = false;
            if (smoke != null) smoke.enabled = false;
        }

        private void OnDisable() => Cancel();

        private sealed class ShieldBashState : PlayerState
        {
            private readonly ShieldBashSkill skill;
            public ShieldBashState(ShieldBashSkill skill) => this.skill = skill;
            public override void Enter(PlayerController player)
            {
                player.IsDashing = true;
                player.GetComponent<Rigidbody2D>().velocity = Vector2.zero;
            }
            public override void Execute(PlayerController player) { }
            public override void Exit(PlayerController player)
            {
                player.IsDashing = false;
                if (skill.controlsMovement)
                {
                    skill.controlsMovement = false;
                    skill.Cancel();
                }
            }
        }
    }
}
