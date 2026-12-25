using Nytherion.Core.Managers;
using Nytherion.Data.ScriptableObjects.Skill;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.GamePlay.Combat;
using System.Collections;
using UnityEngine;

namespace Nytherion.GamePlay.Skills
{
    /// <summary>
    /// 일정 시간 동안 플레이어가 적에게 입힌 피해의 일정 비율만큼 체력을 회복하는 흡혈 버프 스킬
    /// 이벤트 매니저를 통해 적 타격 이벤트를 구독하여 처리
    /// </summary>
    [DefaultExecutionOrder(1100)]
    public class LifestealBuffSkill : SkillBase
    {
        private LifestealBuffSkillData lifestealData;
        private EventManager eventManager;
        private PlayerHealth playerHealth;
        private bool isBuffActive = false;
        public override bool IsBuffActive => isActiveAndEnabled && isBuffActive;
        private readonly SpriteBodyBounds bodyBounds = new SpriteBodyBounds();
        private SpriteRenderer activationRenderer;
        private SpriteRenderer buffRenderer;
        private SpriteRenderer outlineRenderer;
        private Material buffMaterial;
        private SpriteRenderer playerBody;
        private float effectStartTime;

        private void Start()
        {
            eventManager = FindObjectOfType<EventManager>();
        }

        protected override void Activate()
        {
            if (skillData != null)
            {
                lifestealData = skillData as LifestealBuffSkillData;
                if (lifestealData == null)
                {
                    Debug.LogError("[LifestealBuffSkill] SkillData가 LifestealBuffSkillData 타입이 아닙니다.");
                    return;
                }

                // 시전자의 체력 컴포넘트 획득
                if (caster != null)
                {
                    playerHealth = caster.GetComponent<PlayerHealth>();
                }

                if (playerHealth != null && eventManager != null)
                {
                    StartCoroutine(BuffRoutine());
                }
                else
                {
                    Debug.LogError("[LifestealBuffSkill] PlayerHealth 또는 EventManager를 찾을 수 없습니다.");
                }
            }
        }

        private SpriteRenderer CreateEffect(string effectName)
        {
            GameObject visual = new GameObject(effectName);
            visual.transform.SetParent(transform, false);
            return visual.AddComponent<SpriteRenderer>();
        }

        private void PlayEffects()
        {
            if (caster == null) return;
            playerBody = caster.GetComponent<SpriteRenderer>();
            if (playerBody == null) playerBody = caster.GetComponentInChildren<SpriteRenderer>();
            if (lifestealData.activationFrames?.Length > 0)
            {
                if (activationRenderer == null) activationRenderer = CreateEffect("LifestealActivationVFX");
                activationRenderer.enabled = true;
                effectStartTime = Time.time;
                return;
            }
            PlayBuffEffects();
        }

        private void PlayBuffEffects()
        {
            if (lifestealData.buffShader != null && playerBody != null)
            {
                if (buffMaterial == null) buffMaterial = new Material(lifestealData.buffShader);
                if (outlineRenderer == null)
                {
                    outlineRenderer = CreateEffect("LifestealOutline");
                    outlineRenderer.sharedMaterial = buffMaterial;
                }
                outlineRenderer.transform.SetParent(playerBody.transform, false);
                if (lifestealData.buffFrames?.Length > 0)
                {
                    if (buffRenderer == null)
                    {
                        buffRenderer = CreateEffect("LifestealParticles");
                        buffRenderer.sharedMaterial = buffMaterial;
                        var properties = new MaterialPropertyBlock();
                        properties.SetFloat("_ParticlesOnly", 1f);
                        buffRenderer.SetPropertyBlock(properties);
                    }
                    buffRenderer.enabled = true;
                }
            }
            effectStartTime = Time.time;
        }

        private void LateUpdate()
        {
            if (!isBuffActive) return;
            if (caster == null || playerBody == null)
            {
                StopEffects();
                return;
            }

            float elapsed = Time.time - effectStartTime;
            Vector3 feet = caster.position;
            if (playerBody.sprite != null)
            {
                Bounds bounds = bodyBounds.GetBounds(playerBody);
                feet = new Vector3(bounds.center.x, bounds.min.y, caster.position.z);
            }
            if (activationRenderer != null && activationRenderer.enabled)
            {
                int frame = Mathf.FloorToInt(elapsed * Mathf.Max(1f, lifestealData.activationFramesPerSecond));
                if (frame < lifestealData.activationFrames.Length)
                {
                    SetFrame(activationRenderer, lifestealData.activationFrames[frame],
                        feet + (Vector3)lifestealData.activationFeetOffset, lifestealData.activationScale);
                    return;
                }

                // 시전 마지막 프레임이 끝나면 외곽선과 입자를 함께 시작합니다.
                activationRenderer.enabled = false;
                PlayBuffEffects();
                elapsed = 0f;
            }
            if (outlineRenderer != null)
            {
                outlineRenderer.enabled = playerBody.enabled;
                outlineRenderer.sprite = playerBody.sprite;
                outlineRenderer.flipX = playerBody.flipX;
                outlineRenderer.flipY = playerBody.flipY;
                outlineRenderer.color = playerBody.color;
                outlineRenderer.sortingLayerID = playerBody.sortingLayerID;
                outlineRenderer.sortingOrder = playerBody.sortingOrder;
            }
            if (buffRenderer != null && buffRenderer.enabled)
            {
                Sprite[] frames = lifestealData.buffFrames;
                int frame = Mathf.FloorToInt(elapsed * Mathf.Max(1f, lifestealData.buffFramesPerSecond)) % frames.Length;
                Sprite sprite = frames[frame];
                // 입자 시트는 플레이어 원화의 두 배 해상도입니다. 동작에 따라 입자를 늘이지 않습니다.
                float scale = Mathf.Abs(playerBody.transform.lossyScale.y) * 0.5f * lifestealData.buffScale;
                SetFrame(buffRenderer, sprite, feet, scale);
            }
        }

        private void SetFrame(SpriteRenderer renderer, Sprite sprite, Vector3 position, float scale)
        {
            SortActivationEffectAboveWeapon(renderer, playerBody);
            Transform visual = renderer.transform;
            visual.position = position;
            // 좌우 반전과 이동 방향에 관계없이 발밑에서 수직으로 재생합니다.
            visual.rotation = Quaternion.identity;
            Vector3 parentScale = transform.lossyScale;
            scale = Mathf.Max(0.01f, scale);
            visual.localScale = new Vector3(scale / SafeScale(parentScale.x), scale / SafeScale(parentScale.y), 1f);
            renderer.sprite = sprite;
        }

        private void StopEffects()
        {
            if (activationRenderer != null) activationRenderer.enabled = false;
            if (buffRenderer != null) buffRenderer.enabled = false;
            if (outlineRenderer != null) outlineRenderer.enabled = false;
        }

        private static float SafeScale(float value) => Mathf.Abs(value) < 0.001f ? 0.001f : value;

        private void OnDisable()
        {
            StopAllCoroutines();
            isBuffActive = false;
            StopEffects();
            if (eventManager != null) eventManager.OnEnemyDamagedByPlayer -= HandleEnemyDamaged;
        }

        /// <summary>
        /// 버프의 지속 시간을 제어하고 타격 이벤트를 구독/해제하는 코루틴
        /// </summary>
        /// <returns></returns>
        private IEnumerator BuffRoutine()
        {
            // 이미 버프가 동작 중이라면 중복 적용 방지
            if (isBuffActive)
            {
                yield break;
            }

            isBuffActive = true;
            StartBuffTimer(lifestealData.buffDuration);
            PlayEffects();
            // 적 타격 이벤트 구독 (플레이어가 적에게 피해를 입힐 때마다 HandleEnemyDamaged 메서드 호출)
            eventManager.OnEnemyDamagedByPlayer += HandleEnemyDamaged;

            Debug.Log($"[LifestealBuffSkill] 흡혈 버프 활성화! (지속시간: {lifestealData.buffDuration}초)");

            // 지속 시간 대기
            yield return new WaitForSeconds(lifestealData.buffDuration);

            isBuffActive = false;
            StopEffects();
            // 버프 종료 시 이벤트 구독 해제
            eventManager.OnEnemyDamagedByPlayer -= HandleEnemyDamaged;

            Debug.Log("[LifestealBuffSkill] 흡혈 버프 종료!");
        }

        /// <summary>
        /// 적이 플레이어에게 피해를 입었을 때 호출되는 콜백 메서드
        /// </summary>
        /// <param name="damageAmount">적에게 가한 데미지</param>
        private void HandleEnemyDamaged(float damageAmount)
        {
            if (isBuffActive && playerHealth != null && lifestealData != null)
            {
                // 스킬 레벨에 따른 최종 흡혈 비율 계산
                PlayerManager player = SkillOwner;
                int level = player != null ? player.GetSkillLevel(lifestealData) : Mathf.Max(1, lifestealData.skillLevel);
                float finalHealRatio = lifestealData.healRatio + lifestealData.healRatioPerLevel * Mathf.Max(0, level - 1);
                float healAmount = damageAmount * finalHealRatio;

                // 플레이어 체력 회복
                playerHealth.Heal(healAmount);
                Debug.Log($"[LifestealBuffSkill] 흡혈 효과 발생: {healAmount} 회복 (비율: {finalHealRatio * 100}%, 스킬레벨: {level})");
            }
        }

        private void OnDestroy()
        {
            if (outlineRenderer != null) Destroy(outlineRenderer.gameObject);
            if (buffMaterial != null) Destroy(buffMaterial);
            // 오브젝트 파괴 시 메모리 누수 방지를 위해 이벤트 구독 해제
            if (eventManager != null)
            {
                eventManager.OnEnemyDamagedByPlayer -= HandleEnemyDamaged;
            }
        }
    }
}
