using Nytherion.Data.ScriptableObjects.Skill;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.GamePlay.Combat;
using UnityEngine;

namespace Nytherion.GamePlay.Skills
{
    public sealed class CrossSlashSkill : SkillBase
    {
        private CrossSlashSkillData Data => (CrossSlashSkillData)skillData;
        private EnemyBase aimed, target;
        private SpriteRenderer slash, firstImpact, secondImpact;
        private float started, secondStarted, damage;
        private Vector3 impactOffset;
        private bool playing, secondPending;

        public override bool CanUse()
        {
            if (secondPending || !base.CanUse() || !(skillData is CrossSlashSkillData) ||
                caster == null || !caster.gameObject.activeInHierarchy) return false;
            var combat = caster.GetComponentInParent<PlayerCombat>();
            aimed = combat != null ? combat.GetAimedEnemy() : null;
            return aimed != null && aimed.BodyRenderer != null && aimed.BodyRenderer.isVisible;
        }

        protected override void Activate()
        {
            target = aimed;
            int level = SkillOwner != null ? SkillOwner.GetSkillLevel(Data) : Data.skillLevel;
            damage = ApplySkillDamage(Data.GetDamage(level));
            started = Time.time;
            playing = secondPending = true;
            if (slash == null)
            {
                slash = new GameObject("교차 베기").AddComponent<SpriteRenderer>();
                firstImpact = new GameObject("교차 베기 첫 타").AddComponent<SpriteRenderer>();
                secondImpact = new GameObject("교차 베기 두 번째 타").AddComponent<SpriteRenderer>();
                firstImpact.flipX = true;
                secondImpact.flipX = false;
            }
            impactOffset = new Vector3(Data.impactOffset, Data.impactOffsetY, 0f) * EffectSizeMultiplier;
            Prepare(slash, Data.attackFrames, Data.attackWidth, 1);
            Prepare(firstImpact, Data.impactFrames, Data.impactWidth, 2);
            Prepare(secondImpact, Data.impactFrames, Data.impactWidth, 3);
            Follow();
            ShowFrame(slash, Data.attackFrames, 0);
            ShowFrame(firstImpact, Data.impactFrames, 0);
            Strike();
        }

        private void Prepare(SpriteRenderer effect, Sprite[] frames, float width, int order)
        {
            effect.enabled = false;
            if (frames == null || frames.Length == 0 || frames[0] == null) return;
            effect.sortingLayerID = target.BodyRenderer.sortingLayerID;
            effect.sortingOrder = target.BodyRenderer.sortingOrder + order;
            effect.transform.localScale = Vector3.one *
                (width * EffectSizeMultiplier * frames[0].pixelsPerUnit / frames[0].rect.width);
        }

        private void Follow()
        {
            Vector3 center = HolyVisibleSpriteBounds.GetWorldBounds(target.BodyRenderer).center;
            slash.transform.position = center;
            firstImpact.transform.position = center + new Vector3(-impactOffset.x, impactOffset.y, 0f);
            secondImpact.transform.position = center + impactOffset;
        }

        private void Strike()
        {
            target.TakeDamage(damage);
            if (target == null || target.isDead || !target.isActiveAndEnabled) target = null;
        }

        private static void ShowFrame(SpriteRenderer effect, Sprite[] frames, int frame)
        {
            effect.enabled = frames != null && frame < frames.Length;
            if (effect.enabled) effect.sprite = frames[frame];
        }

        private void LateUpdate()
        {
            if (!playing) return;
            int frame = Mathf.FloorToInt((Time.time - started) * Data.framesPerSecond);
            // 시전 후 조준이 바뀌어도 처음 선택한 적만 추적합니다.
            if (target != null && target.isActiveAndEnabled && !target.isDead && target.BodyRenderer != null)
                Follow();
            else target = null;

            ShowFrame(slash, Data.attackFrames, frame);
            ShowFrame(firstImpact, Data.impactFrames, frame);
            if (secondPending && frame >= Data.secondHitDelayFrames)
            {
                secondPending = false;
                secondStarted = Time.time;
                // 첫 타로 처치해도 마지막 위치에서 두 번째 연출까지 재생합니다.
                if (target != null) Strike();
            }
            if (!secondPending)
                ShowFrame(secondImpact, Data.impactFrames,
                    Mathf.FloorToInt((Time.time - secondStarted) * Data.framesPerSecond));

            playing = secondPending || slash.enabled || firstImpact.enabled || secondImpact.enabled;
            if (!playing) target = null;
        }

        private void OnDisable()
        {
            playing = secondPending = false;
            aimed = target = null;
            if (slash != null) slash.enabled = firstImpact.enabled = secondImpact.enabled = false;
        }

        private void OnDestroy()
        {
            if (slash != null) Destroy(slash.gameObject);
            if (firstImpact != null) Destroy(firstImpact.gameObject);
            if (secondImpact != null) Destroy(secondImpact.gameObject);
        }
    }
}
