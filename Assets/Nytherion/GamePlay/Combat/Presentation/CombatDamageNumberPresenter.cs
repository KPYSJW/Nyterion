using System;
using System.Collections.Generic;
using DamageNumbersPro;
using Nytherion.Core.Managers;
using Nytherion.Data.ScriptableObjects.Combat;
using Nytherion.GamePlay.Characters.Player;
using UnityEngine;
using VContainer.Unity;

namespace Nytherion.GamePlay.Combat.Presentation
{
    public sealed class CombatDamageNumberPresenter : IInitializable, IDisposable
    {
        private const string SettingsPath = "Combat/CombatDamageNumbers";
        private readonly EventManager events;
        private readonly PlayerHealth playerHealth;
        private readonly HashSet<DamageNumber> ownedPopups = new HashSet<DamageNumber>();
        private CombatDamageNumberSettings settings;
        private bool subscribed;
        private int spawnCount;

        public CombatDamageNumberPresenter(EventManager events, PlayerHealth playerHealth)
        {
            this.events = events;
            this.playerHealth = playerHealth;
        }

        public void Initialize()
        {
            if (subscribed) return;
            if (events == null || playerHealth == null)
            {
                Debug.LogError("[Damage Numbers] EventManager or PlayerHealth is missing; damage events were not subscribed.");
                return;
            }
            settings = Resources.Load<CombatDamageNumberSettings>(SettingsPath);
            if (settings == null || settings.popupPrefab == null)
            {
                Debug.LogError("[Damage Numbers] Missing Resources/Combat/CombatDamageNumbers settings or popup prefab.");
                return;
            }
            events.OnEnemyDamagedByPlayerDetailed += HandleEnemyDamage;
            playerHealth.DamageTakenDetailed += HandlePlayerDamage;
            subscribed = true;
        }

        private void HandleEnemyDamage(PlayerDamageEventData hit)
        {
            if (hit.Target != null)
                Show(hit.Target.transform, hit.DamageAmount, hit.IsCritical, hit.IsDamageOverTime);
        }

        private void HandlePlayerDamage(float amount, bool isCritical, bool isDamageOverTime)
        {
            if (playerHealth != null) Show(playerHealth.transform, amount, isCritical, isDamageOverTime, true);
        }

        private void Show(Transform target, float amount, bool isCritical, bool isDamageOverTime, bool isPlayerDamage = false)
        {
            if (target == null || !(amount > 0f) || float.IsInfinity(amount) || settings == null) return;
            Vector3 position = target.position;
            var sprite = target.GetComponent<SpriteRenderer>();
            if (sprite == null) sprite = target.GetComponentInChildren<SpriteRenderer>();
            if (sprite != null && sprite.enabled && sprite.sprite != null)
            {
                Bounds bounds = sprite.bounds;
                position.x = bounds.center.x;
                position.y = bounds.max.y;
            }

            // Capture a world position: a dead enemy returning to its pool must not move the popup.
            DamageNumber popup = settings.popupPrefab.Spawn(position + settings.positionOffset, amount);
            popup.enableFollowing = false;
            popup.followedTarget = null;
            popup.SetColor(isPlayerDamage ? Color.red : settings.GetColor(isCritical, isDamageOverTime));
            popup.SetScale(settings.popupScale);
            // Do not round fractional poison/burn ticks down to a misleading zero.
            popup.digitSettings.decimals = amount < 1f
                ? Mathf.Clamp(Mathf.CeilToInt(-Mathf.Log10(amount)) + 1, 1, 4) : 0;
            popup.digitSettings.hideZeros = true;
            ownedPopups.Add(popup);
            if (++spawnCount % 64 == 0) ownedPopups.RemoveWhere(item => item == null);
        }

        public void Dispose()
        {
            if (subscribed)
            {
                events.OnEnemyDamagedByPlayerDetailed -= HandleEnemyDamage;
                if (playerHealth != null) playerHealth.DamageTakenDetailed -= HandlePlayerDamage;
                subscribed = false;
            }
            // Destroy only this presenter's instances, including ones retained by DNP's pool.
            foreach (var popup in ownedPopups)
                if (popup != null) UnityEngine.Object.Destroy(popup.gameObject);
            ownedPopups.Clear();
        }
    }
}
