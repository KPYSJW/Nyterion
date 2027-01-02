using System.Collections.Generic;
using Nytherion.Core.Interfaces;
using UnityEngine;

namespace Nytherion.GamePlay.Combat
{
    /// <summary>
    /// 날아가는 동안에는 회전하는 표창과 빛 꼬리를, 적중한 뒤에는 원래 탄(은하)을 보여 줍니다.
    /// 같은 적에게 여러 발이 맞으면 최근 은하 3개까지 각자 위치에 원래 크기로 그립니다. 피해 판정에는 관여하지 않습니다.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class ShurikenProjectileVisual : MonoBehaviour, IProjModifier
    {
        private const int SpinFrameCount = 8;
        private const int WhiteRow = 3;
        private const int TailStartCount = 3;
        private const int TailLoopCount = 6;
        private const int TailEndCount = 3;
        private const int TailTotalCount = TailStartCount + TailLoopCount + TailEndCount;
        private const float SpinFrameTime = 0.02f;
        private const float TailFrameTime = 0.03f;
        private const float TailEndDuration = TailEndCount * TailFrameTime;
        private const float SideReturnTime = 0.16f;
        private const float ImpactTime = 0.04f;
        private const int MaxVisibleGalaxies = 3;

        private static readonly Vector2[] GalaxyOffsets =
        {
            Vector2.zero,
            new Vector2(0.10f, 0.05f),
            new Vector2(-0.10f, 0.05f),
            new Vector2(0.0f, -0.11f),
            new Vector2(0.08f, -0.08f),
            new Vector2(-0.08f, -0.08f)
        };

        private static readonly float[] GalaxyAngleOffsets = { 0f, 45f, -45f, 90f, -90f, 135f };

        private static readonly Dictionary<Component, List<ShurikenProjectileVisual>> ActiveByTarget =
            new Dictionary<Component, List<ShurikenProjectileVisual>>();
        private static readonly Dictionary<Component, int> HitCountByTarget =
            new Dictionary<Component, int>();

        private SpriteRenderer rootRenderer;
        private SpriteRenderer shuriken;
        private SpriteRenderer tailRenderer;
        private SpriteRenderer galaxyVisual;
        private Rigidbody2D body;
        private Sprite[] spinFrames;
        private int spinStartOffset;
        private Sprite[] trailFrames;
        private Sprite[] tailFrames;
        private Vector2 direction;
        private Vector2 lastCenter;
        private Vector2 tailHitPosition;
        private float tailHitAngle;
        private Vector2 visualOffset;
        private float visualAngleOffset;
        private Component hitTarget;
        private float sideOffset;
        private float shurikenScale = 1f;
        private float stateTime;
        private bool isFlying;
        private bool hasHit;

        public bool IsFlying => isFlying;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            ActiveByTarget.Clear();
            HitCountByTarget.Clear();
        }

        private void Awake() => EnsureInitialized();

        private void OnEnable() => ResetVisual();

        private void OnDisable() => ResetVisual();

        private void EnsureInitialized()
        {
            if (rootRenderer != null) return;
            rootRenderer = GetComponent<SpriteRenderer>();
            body = GetComponent<Rigidbody2D>();
            tailRenderer = CreateRenderer("ShurikenTail");
            shuriken = CreateRenderer("Shuriken");
            galaxyVisual = CreateRenderer("GalaxyVisual");
        }

        private SpriteRenderer CreateRenderer(string objectName)
        {
            var child = new GameObject(objectName) { layer = gameObject.layer };
            child.transform.SetParent(transform, false);
            SpriteRenderer created = child.AddComponent<SpriteRenderer>();
            created.sharedMaterial = rootRenderer.sharedMaterial;
            created.enabled = false;
            return created;
        }

        private void ResetVisual()
        {
            EnsureInitialized();
            Unregister();
            isFlying = false;
            hasHit = false;
            stateTime = 0f;
            spinFrames = null;
            spinStartOffset = 0;
            trailFrames = null;
            tailFrames = null;
            lastCenter = Vector2.zero;
            tailHitPosition = Vector2.zero;
            tailHitAngle = 0f;
            visualOffset = Vector2.zero;
            visualAngleOffset = 0f;
            rootRenderer.forceRenderingOff = false;
            HideFlight();
            tailRenderer.sprite = null;
            tailRenderer.flipY = false;
            tailRenderer.transform.localPosition = Vector3.zero;
            tailRenderer.transform.localRotation = Quaternion.identity;
            tailRenderer.transform.localScale = Vector3.one;
            galaxyVisual.enabled = false;
            galaxyVisual.transform.localPosition = Vector3.zero;
            galaxyVisual.transform.localRotation = Quaternion.identity;
            galaxyVisual.transform.localScale = Vector3.one;
        }

        private void HideFlight()
        {
            shuriken.enabled = false;
            tailRenderer.enabled = false;
        }

        /// <summary>손을 떠난 표창의 외형을 시작합니다. side는 조준선에서 벗어난 손의 높이로, 곧 0으로 모입니다.</summary>
        public void Launch(Sprite[] spin, Sprite[] trail, Vector2 flightDirection, float side, float scale)
        {
            Launch(spin, 0, trail, null, flightDirection, side, scale);
        }

        /// <summary>손을 떠난 표창과 빛 꼬리의 외형을 시작합니다.</summary>
        public void Launch(Sprite[] spin, int spinOffset, Sprite[] trail, Sprite[] tail,
            Vector2 flightDirection, float side, float scale)
        {
            EnsureInitialized();
            if (spin == null || spinOffset < 0 || spinOffset + SpinFrameCount > spin.Length) return;
            spinFrames = spin;
            spinStartOffset = spinOffset;
            trailFrames = trail;
            tailFrames = tail;
            direction = flightDirection.sqrMagnitude > 0.0001f ? flightDirection.normalized : Vector2.right;
            sideOffset = side;
            shurikenScale = scale > 0f ? scale : 1f;
            stateTime = 0f;
            isFlying = true;
            hasHit = false;
            rootRenderer.forceRenderingOff = true;
            DrawFlight();
        }

        /// <summary>도탄·분열처럼 복제된 탄도 표창과 빛 꼬리 모습으로 날아가게 합니다.</summary>
        public static void Copy(Component source, GameObject projectile)
        {
            if (source == null || projectile == null) return;
            if (!source.TryGetComponent(out ShurikenProjectileVisual original) || original.spinFrames == null) return;
            if (!projectile.TryGetComponent(out ShurikenProjectileVisual visual)) return;
            visual.Launch(original.spinFrames, original.spinStartOffset, original.trailFrames, original.tailFrames,
                projectile.transform.right, 0f, original.shurikenScale);
        }

        /// <summary>적중하면 은하로 바꾸고 꼬리는 적중한 자리에서 마무리 장면을 재생한 뒤 사라집니다.</summary>
        public bool OnHit(Collider2D target)
        {
            if (hasHit || target == null || !target.CompareTag("Enemy")) return false;
            hasHit = true;
            isFlying = false;
            tailHitPosition = lastCenter;
            tailHitAngle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            stateTime = 0f;
            shuriken.enabled = false;
            Register(target.GetComponentInParent<IDamageable>() as Component);
            DrawGalaxy();
            return false;
        }

        private void Register(Component target)
        {
            if (target == null) return;
            hitTarget = target;
            if (!ActiveByTarget.TryGetValue(target, out List<ShurikenProjectileVisual> stack))
            {
                stack = new List<ShurikenProjectileVisual>();
                ActiveByTarget.Add(target, stack);
            }
            stack.Add(this);

            HitCountByTarget.TryGetValue(target, out int hitOrder);
            HitCountByTarget[target] = hitOrder + 1;
            visualOffset = GalaxyOffsets[hitOrder % GalaxyOffsets.Length];
            visualAngleOffset = GalaxyAngleOffsets[hitOrder % GalaxyAngleOffsets.Length];
        }

        private void Unregister()
        {
            // 적이 먼저 파괴되어도 목록을 지울 수 있도록 참조 자체로 비교합니다.
            if (ReferenceEquals(hitTarget, null)) return;
            if (ActiveByTarget.TryGetValue(hitTarget, out List<ShurikenProjectileVisual> stack))
            {
                stack.Remove(this);
                if (stack.Count == 0)
                {
                    ActiveByTarget.Remove(hitTarget);
                    HitCountByTarget.Remove(hitTarget);
                }
            }
            hitTarget = null;
        }

        private void LateUpdate()
        {
            if (!isFlying && !hasHit) return;
            stateTime += Time.deltaTime;
            if (isFlying) DrawFlight();
            else DrawGalaxy();
        }

        private void DrawFlight()
        {
            if (body != null && body.velocity.sqrMagnitude > 0.0001f) direction = body.velocity.normalized;
            Vector2 up = new Vector2(-direction.y, direction.x);
            Vector2 center = (Vector2)transform.position +
                up * (sideOffset * Mathf.Clamp01(1f - stateTime / SideReturnTime));
            lastCenter = center;
            int step = 4 + Mathf.FloorToInt(stateTime / SpinFrameTime);
            Draw(shuriken, spinFrames[spinStartOffset + (step % SpinFrameCount)], center, Quaternion.identity, shurikenScale, 1);

            if (tailFrames != null && tailFrames.Length >= TailTotalCount)
            {
                int raw = Mathf.FloorToInt(stateTime / TailFrameTime);
                int tailFrame = raw < TailStartCount
                    ? raw
                    : TailStartCount + ((raw - TailStartCount) % TailLoopCount);
                float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
                tailRenderer.flipY = false;
                Draw(tailRenderer, tailFrames[tailFrame], center, Quaternion.Euler(0f, 0f, angle), shurikenScale, 0);
            }
            else
            {
                tailRenderer.enabled = false;
            }
        }

        private void DrawGalaxy()
        {
            List<ShurikenProjectileVisual> stack = null;
            if (!ReferenceEquals(hitTarget, null)) ActiveByTarget.TryGetValue(hitTarget, out stack);
            int orderOffset = 0;
            if (stack != null)
            {
                int index = stack.IndexOf(this);
                int visibleStart = Mathf.Max(0, stack.Count - MaxVisibleGalaxies);
                if (index < visibleStart)
                {
                    rootRenderer.forceRenderingOff = true;
                    shuriken.enabled = false;
                    tailRenderer.enabled = false;
                    galaxyVisual.enabled = false;
                    return;
                }
                orderOffset = index - visibleStart;
            }

            // 적중 시 꼬리는 적중한 자리에 멈춰 마무리 3장(9->10->11)을 0.03초씩 보여 주고 사라집니다.
            if (stateTime < TailEndDuration && tailFrames != null && tailFrames.Length >= TailTotalCount)
            {
                int endFrame = TailStartCount + TailLoopCount + Mathf.Min(TailEndCount - 1, Mathf.FloorToInt(stateTime / TailFrameTime));
                tailRenderer.flipY = false;
                Draw(tailRenderer, tailFrames[endFrame], tailHitPosition, Quaternion.Euler(0f, 0f, tailHitAngle), shurikenScale, orderOffset);
            }
            else
            {
                tailRenderer.enabled = false;
            }

            Vector2 drawPosition = (Vector2)transform.position + visualOffset;

            // 새로 맞을 때마다 흰 표창이 번쩍인 뒤 은하로 펼쳐집니다.
            if (stateTime < ImpactTime && trailFrames != null &&
                trailFrames.Length >= SpinFrameCount * (WhiteRow + 1))
            {
                rootRenderer.forceRenderingOff = true;
                galaxyVisual.enabled = false;
                Draw(shuriken, trailFrames[WhiteRow * SpinFrameCount + 2], drawPosition, Quaternion.identity, shurikenScale * 1.25f, orderOffset + 1);
                return;
            }

            shuriken.enabled = false;
            rootRenderer.forceRenderingOff = true;
            Draw(galaxyVisual, rootRenderer.sprite, drawPosition, transform.rotation * Quaternion.Euler(0f, 0f, visualAngleOffset), 1f, orderOffset);
        }

        private void Draw(SpriteRenderer target, Sprite sprite, Vector2 position, Quaternion rotation, float scale, int orderOffset)
        {
            target.sprite = sprite;
            target.color = rootRenderer.color;
            target.sortingLayerID = rootRenderer.sortingLayerID;
            target.sortingOrder = rootRenderer.sortingOrder + orderOffset;
            Transform item = target.transform;
            item.position = new Vector3(position.x, position.y, transform.position.z);
            item.rotation = rotation;
            item.localScale = new Vector3(scale, scale, 1f);
            target.enabled = true;
        }
    }
}
