using System.Collections.Generic;
using Nytherion.Data.ScriptableObjects.Skill;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.GamePlay.Combat;
using UnityEngine;

namespace Nytherion.GamePlay.Skills
{
    [DefaultExecutionOrder(1100)]
    public sealed class DivineSwordSkill : SkillBase
    {
        private readonly List<DivineSwordImpact> effects = new List<DivineSwordImpact>();
        private readonly List<Collider2D> hits = new List<Collider2D>();
        private readonly List<EnemyBase> targets = new List<EnemyBase>();
        private readonly HashSet<EnemyBase> uniqueTargets = new HashSet<EnemyBase>();
        private readonly SpriteBodyBounds bodyBounds = new SpriteBodyBounds();
        private DivineSwordSkillData activeData;
        private Camera targetCamera;
        private SpriteRenderer body, activation, halo;
        private float elapsed, nextStrike, castDamage, castSize;
        private int spawnFrame;

        public override bool IsBuffActive => isActiveAndEnabled && activeData != null;

        public override bool CanUse() => base.CanUse() && isActiveAndEnabled &&
            activeData == null && caster != null && caster.gameObject.activeInHierarchy &&
            skillData is DivineSwordSkillData data && data.HasValidFrames && data.HasValidCastFrames && Camera.main != null;

        private int CollectTargets()
        {
            targets.Clear();
            uniqueTargets.Clear();
            if (caster == null || activeData == null) return 0;
            if (targetCamera == null || !targetCamera.isActiveAndEnabled) targetCamera = Camera.main;
            if (targetCamera == null) return 0;
            ContactFilter2D filter = new ContactFilter2D { useTriggers = true };
            filter.SetLayerMask(activeData.targetLayers);
            hits.Clear();
            Physics2D.SyncTransforms();
            float depth = Mathf.Abs(caster.position.z - targetCamera.transform.position.z);
            Vector2 minimum = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            Vector2 maximum = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            for (int y = 0; y <= 1; y++)
            for (int x = 0; x <= 1; x++)
            {
                Vector2 corner = targetCamera.ViewportToWorldPoint(new Vector3(x, y, depth));
                minimum = Vector2.Min(minimum, corner);
                maximum = Vector2.Max(maximum, corner);
            }
            gameObject.scene.GetPhysicsScene2D().OverlapBox((minimum + maximum) * 0.5f, maximum - minimum, 0f, filter, hits);
            foreach (Collider2D hit in hits)
            {
                EnemyBase enemy = hit != null ? hit.GetComponentInParent<EnemyBase>() : null;
                if (enemy == null || enemy.isDead || !enemy.isActiveAndEnabled ||
                    !enemy.TryGetGroundHitBounds(out Bounds bounds)) continue;
                Vector3 viewport = targetCamera.WorldToViewportPoint(bounds.center);
                // 몸체 중심이 화면 밖이거나 카메라가 그리지 않는 레이어이면 제외합니다.
                if (viewport.z < targetCamera.nearClipPlane || viewport.z > targetCamera.farClipPlane ||
                    viewport.x < 0f || viewport.x > 1f || viewport.y < 0f || viewport.y > 1f ||
                    (targetCamera.cullingMask & (1 << enemy.gameObject.layer)) == 0) continue;
                if (uniqueTargets.Add(enemy)) targets.Add(enemy);
            }
            targets.Sort(CompareTargets);
            return targets.Count;
        }

        private int CompareTargets(EnemyBase left, EnemyBase right)
        {
            float leftDistance = ((Vector2)(left.transform.position - caster.position)).sqrMagnitude;
            float rightDistance = ((Vector2)(right.transform.position - caster.position)).sqrMagnitude;
            int comparison = leftDistance.CompareTo(rightDistance);
            return comparison != 0 ? comparison : left.GetInstanceID().CompareTo(right.GetInstanceID());
        }

        private int GetTargetCount()
        {
            var player = SkillOwner;
            float extra = player != null && player.currentPlayerData != null ? player.currentPlayerData.extraProjectiles : 0f;
            return activeData.GetTargetCount(extra);
        }

        protected override void Activate() => BeginCast(Camera.main);

        private void BeginCast(Camera camera)
        {
            targetCamera = camera;
            DivineSwordSkillData data = (DivineSwordSkillData)skillData;
            activeData = data;
            elapsed = 0f;
            nextStrike = Mathf.Max(0.01f, data.strikeInterval);
            spawnFrame = Time.frameCount;
            int level = SkillOwner != null ? SkillOwner.GetSkillLevel(data) : Mathf.Max(1, data.skillLevel);
            castDamage = ApplySkillDamage(data.GetDamage(level));
            castSize = EffectSizeMultiplier;
            body = caster.GetComponent<SpriteRenderer>();
            if (body == null) body = caster.GetComponentInChildren<SpriteRenderer>();
            if (activation == null) activation = CreateVisual("DivineSwordActivation");
            if (halo == null) halo = CreateVisual("DivineSwordHalo");
            StartBuffTimer(data.duration);
            UpdateVisuals();
        }

        private SpriteRenderer CreateVisual(string label)
        {
            GameObject visual = new GameObject(label);
            visual.transform.SetParent(transform, false);
            return visual.AddComponent<SpriteRenderer>();
        }

        private void LateUpdate()
        {
            if (activeData == null) return;
            if (spawnFrame == Time.frameCount) UpdateVisuals();
            else Advance(Time.deltaTime);
        }

        private void Advance(float deltaTime)
        {
            if (activeData == null) return;
            if (caster == null || !caster.gameObject.activeInHierarchy) { StopActive(); return; }
            elapsed += Mathf.Max(0f, deltaTime);
            if (elapsed >= Mathf.Max(0.01f, activeData.duration)) { StopActive(); return; }
            if (elapsed >= nextStrike)
            {
                // 긴 프레임 뒤에 누락된 주기만큼 한꺼번에 타격하지 않습니다.
                float interval = Mathf.Max(0.01f, activeData.strikeInterval);
                nextStrike += (Mathf.Floor((elapsed - nextStrike) / interval) + 1f) * interval;
                Strike();
            }
            UpdateVisuals();
        }

        private void Strike()
        {
            int count = Mathf.Min(CollectTargets(), GetTargetCount());
            for (int i = 0; i < count; i++) StrikeTarget(targets[i]);
        }

        private void StrikeTarget(EnemyBase enemy)
        {
            DivineSwordImpact effect = effects.Find(item => item != null && !item.gameObject.activeSelf);
            if (effect == null)
            {
                GameObject root = new GameObject("DivineSwordImpact");
                root.SetActive(false);
                // 씬 전환·장착 해제와 함께 회수하고, 플레이어 이동이나 반전은 전달하지 않습니다.
                root.transform.SetParent(transform, false);
                effect = root.AddComponent<DivineSwordImpact>();
                effect.Sounds = Sounds;
                effects.Add(effect);
            }
            effect.Begin(activeData, enemy.transform.position, castDamage, castSize, body, enemy);
        }

        private void UpdateVisuals()
        {
            Bounds bounds = body != null && body.sprite != null ? bodyBounds.GetBounds(body) : new Bounds(caster.position, Vector3.zero);
            Vector3 center = new Vector3(bounds.center.x, bounds.center.y, caster.position.z);
            int frame = Mathf.FloorToInt(elapsed * Mathf.Max(1f, activeData.activationFps));
            activation.enabled = frame < activeData.activationFrames.Length;
            if (activation.enabled) activation.sprite = activeData.activationFrames[frame];
            PlaceVisual(activation, center, activeData.activationScale);
            float activationDuration = activeData.activationFrames.Length / Mathf.Max(1f, activeData.activationFps);
            float haloElapsed = Mathf.Max(0f, elapsed - activationDuration);
            halo.enabled = !activation.enabled;
            halo.sprite = activeData.haloFrames[Mathf.FloorToInt(haloElapsed * Mathf.Max(1f, activeData.haloFps) + 0.00001f) % activeData.haloFrames.Length];
            PlaceVisual(halo, new Vector3(center.x, bounds.max.y + activeData.haloHeight, center.z), activeData.haloScale);
        }

        private void PlaceVisual(SpriteRenderer visual, Vector3 position, float scale)
        {
            SortActivationEffectAboveWeapon(visual, body);
            if (body == null) visual.sortingOrder = 20;
            visual.transform.SetPositionAndRotation(position, Quaternion.identity);
            Vector3 parentScale = transform.lossyScale;
            visual.transform.localScale = new Vector3(Mathf.Max(0.01f, scale) / SafeScale(parentScale.x),
                Mathf.Max(0.01f, scale) / SafeScale(parentScale.y), 1f);
        }

        private static float SafeScale(float value) => Mathf.Abs(value) < 0.001f ? 0.001f : value;

        private void StopActive()
        {
            activeData = null;
            targetCamera = null;
            if (activation != null) activation.enabled = false;
            if (halo != null) halo.enabled = false;
            hits.Clear();
            targets.Clear();
            uniqueTargets.Clear();
        }

        private void OnDisable()
        {
            StopActive();
            foreach (DivineSwordImpact effect in effects)
                if (effect != null) effect.gameObject.SetActive(false);
        }
    }
}
