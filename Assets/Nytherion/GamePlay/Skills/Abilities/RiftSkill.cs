using System.Collections.Generic;
using Nytherion.Data.ScriptableObjects.Skill;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Nytherion.GamePlay.Skills
{
    public sealed class RiftSkill : SkillBase
    {
        private readonly List<RiftSlash> slashes = new List<RiftSlash>();
        private Vector3 targetPosition;
        private Quaternion castRotation;

        public override bool CanUse() => base.CanUse() && caster != null &&
            caster.gameObject.activeInHierarchy && skillData is RiftSkillData data &&
            data.slashPrefab != null && data.HasValidFrames && data.HasValidFieldFrames;

        public override bool TryUse()
        {
            if (!CanUse() || Camera.main == null || Mouse.current == null) return false;
            Ray ray = Camera.main.ScreenPointToRay(Mouse.current.position.ReadValue());
            if (!new Plane(Vector3.forward, caster.position).Raycast(ray, out float distance)) return false;
            Vector3 offset = ray.GetPoint(distance) - caster.position;
            offset.z = 0f;
            offset = Vector3.ClampMagnitude(offset, Mathf.Max(0f, skillData.range));
            targetPosition = caster.position + offset;
            Vector2 direction = offset.sqrMagnitude > 0.0001f ? (Vector2)offset.normalized :
                firePoint != null ? (Vector2)firePoint.right : Vector2.right;
            // 스프라이트의 +Y가 목표 바깥쪽, -Y가 시전 순간의 플레이어 쪽을 향합니다.
            castRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f);
            return base.TryUse();
        }

        protected override void Activate()
        {
            RiftSkillData data = (RiftSkillData)skillData;
            RiftSlash slash = slashes.Find(effect => effect != null && !effect.gameObject.activeSelf);
            if (slash == null)
            {
                slash = Instantiate(data.slashPrefab);
                slashes.Add(slash);
            }
            float multiplier = data.GetBaseDamageMultiplier(CurrentSkillLevel) * SkillDamageMultiplier;
            slash.Begin(data, caster, targetPosition, castRotation, data.damage * multiplier,
                data.fieldDamage * multiplier, EffectSizeMultiplier);
        }

        private void OnDisable()
        {
            foreach (RiftSlash slash in slashes)
                if (slash != null) slash.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            foreach (RiftSlash slash in slashes)
                if (slash != null) Destroy(slash.gameObject);
            slashes.Clear();
        }
    }
}
