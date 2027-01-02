using Nytherion.GamePlay.Characters.Player;
using UnityEngine;

namespace Nytherion.GamePlay.Combat
{
    /// <summary>
    /// 잔향 차징 중 흩어진 입자가 표창 중심으로 휘어 들어오는 연출을
    /// 실제 차징 진행률(GenericChargePercent)에 맞춰 재생하고, 가득 차면 반복 상태로 전환합니다.
    /// </summary>
    [DefaultExecutionOrder(1200)]
    public class AfterglowChargeEffect : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer visualRenderer;
        [Tooltip("모으기 36장 (AfterglowCharge 1~3행)")]
        [SerializeField] private Sprite[] gatherFrames;
        [Tooltip("가득 참 반복 12장 (AfterglowCharge 4행)")]
        [SerializeField] private Sprite[] loopFrames;
        [SerializeField, Min(1f)] private float fullLoopFps = 36f;

        private PlayerCombat ownerCombat;
        private WeaponBase ownerWeapon;
        private SpriteRenderer weaponRenderer;
        private float fullElapsed;
        private bool wasFull;

        public SpriteRenderer VisualRenderer => visualRenderer;
        public Sprite[] GatherFrames => gatherFrames;
        public Sprite[] LoopFrames => loopFrames;
        public float FullLoopFps => fullLoopFps;

        private void Awake()
        {
            if (visualRenderer == null)
                visualRenderer = GetComponentInChildren<SpriteRenderer>(true);
        }

        private void OnEnable()
        {
            fullElapsed = 0f;
            wasFull = false;
            ownerCombat = null;
            ownerWeapon = null;
            weaponRenderer = null;
            if (visualRenderer == null)
                visualRenderer = GetComponentInChildren<SpriteRenderer>(true);
            if (visualRenderer != null)
            {
                visualRenderer.enabled = true;
                if (gatherFrames != null && gatherFrames.Length > 0)
                    visualRenderer.sprite = gatherFrames[0];
            }
        }

        private void LateUpdate()
        {
            if (visualRenderer == null) return;

            if (ownerWeapon == null)
            {
                ownerWeapon = GetComponentInParent<WeaponBase>();
                if (ownerWeapon != null)
                {
                    ownerCombat = ownerWeapon.GetComponentInParent<PlayerCombat>();
                    weaponRenderer = ownerWeapon.GetComponent<SpriteRenderer>();
                    if (weaponRenderer == null)
                        weaponRenderer = ownerWeapon.GetComponentInChildren<SpriteRenderer>();
                }
            }

            if (weaponRenderer != null)
            {
                visualRenderer.sortingLayerID = weaponRenderer.sortingLayerID;
                visualRenderer.sortingOrder = weaponRenderer.sortingOrder + 1;
            }

            if (ownerCombat != null && (ownerCombat.currentWeapon != ownerWeapon || !ownerCombat.IsGenericCharging))
            {
                visualRenderer.enabled = false;
                wasFull = false;
                fullElapsed = 0f;
                return;
            }

            float percent = ownerCombat != null ? ownerCombat.GenericChargePercent : 0f;
            ApplyCharge(percent, Time.deltaTime);
        }

        /// <summary>차징 진행률(0~1)과 경과 시간으로 현재 장면을 갱신합니다.</summary>
        public void ApplyCharge(float chargePercent, float deltaTime)
        {
            if (visualRenderer == null) return;
            visualRenderer.enabled = true;

            if (chargePercent < 1f)
            {
                wasFull = false;
                fullElapsed = 0f;
                if (gatherFrames != null && gatherFrames.Length > 0)
                {
                    int idx = Mathf.Clamp(Mathf.FloorToInt(Mathf.Clamp01(chargePercent) * gatherFrames.Length), 0, gatherFrames.Length - 1);
                    visualRenderer.sprite = gatherFrames[idx];
                }
                return;
            }

            if (!wasFull)
            {
                wasFull = true;
                fullElapsed = 0f;
            }
            else
            {
                fullElapsed += Mathf.Max(0f, deltaTime);
            }

            if (loopFrames != null && loopFrames.Length > 0)
            {
                int idx = Mathf.FloorToInt(fullElapsed * fullLoopFps) % loopFrames.Length;
                visualRenderer.sprite = loopFrames[idx];
            }
        }

        private void OnDisable()
        {
            ownerCombat = null;
            ownerWeapon = null;
            weaponRenderer = null;
            fullElapsed = 0f;
            wasFull = false;
            if (visualRenderer != null)
            {
                visualRenderer.sprite = null;
                visualRenderer.enabled = false;
            }
        }
    }
}
