using System;
using System.Collections.Generic;
using Nytherion.Core.Enums;
using Nytherion.Core.Interfaces;
using Nytherion.GamePlay.Dungeon;
using UnityEngine;

namespace Nytherion.GamePlay.Combat
{
    /// <summary>적을 한 명씩 옮겨 다니며 휘감는 공격입니다.</summary>
    public sealed partial class ComboMeleeWeapon
    {
        private const float ChainEffectPixelsPerUnit = 35f;
        private const float ChainFirstLinkInset = 4f;
        private const float ChainLinkStartInset = 20f;
        private const float ChainLinkEndInset = 18f;
        private const float ChainMinLinkLength = 12f;
        private const float ChainLinkBaseLength = 24f;
        private const float ChainLinkLengthStep = 16f;

        [Serializable]
        public sealed class ChainHopFrames
        {
            [Tooltip("적을 감는 고리의 앞쪽 절반입니다. 맞은 순서대로 돌아가며 씁니다.")]
            public BodyFrameSet[] ringFront;
            [Tooltip("적을 감는 고리의 뒤쪽 절반입니다. 적 뒤에 그립니다.")]
            public BodyFrameSet[] ringBack;
            [Tooltip("적과 적 사이를 잇는 줄입니다. 짧은 것부터 16픽셀씩 길어집니다.")]
            public BodyFrameSet[] links;
        }

        [Serializable]
        public sealed class ChainHopSettings
        {
            [Tooltip("켜면 지정한 콤보 동작이 적을 한 명씩 옮겨 다니며 휘감는 공격으로 바뀝니다.")]
            public bool enabled;
            [Tooltip("첫 번째 적을 때리는 틱입니다. 이후 한 틱에 한 명씩 옮겨 갑니다.")]
            [Min(0)] public int startTick = 2;
            [Tooltip("한 번에 옮겨 다니며 때리는 최대 인원입니다.")]
            [Min(1)] public int maxTargets = 2;
            [Tooltip("더 때릴 적이 없으면 바로 넘어갈 틱입니다. 끈이 손으로 돌아오는 그림이 시작됩니다.")]
            [Min(1)] public int returnTick = 7;
            [Tooltip("한 명에게 주는 공격력 배율입니다.")]
            [Min(0f)] public float damageRatio = 1.3f;
            [Tooltip("손에서 첫 번째 적을 찾는 거리(픽셀)")]
            [Min(1f)] public float firstRange = 88f;
            [Tooltip("조준 방향에서 첫 번째 적을 찾는 한쪽 각도")]
            [Range(1f, 180f)] public float firstHalfAngle = 60f;
            [Tooltip("맞은 적에게서 다음 적을 찾는 거리(픽셀)")]
            [Min(1f)] public float hopRange = 64f;
            [Tooltip("손에서 옮겨 감기가 닿는 최대 거리(픽셀)입니다. 0이면 제한하지 않습니다.")]
            [Min(0f)] public float maxReach = 88f;
            public ChainHopFrames baseFrames;
            public ChainHopFrames epicFrames;
            public ChainHopFrames legendaryFrames;

            public ChainHopFrames GetFrames(Rarity rarity) =>
                rarity >= Rarity.Legendary ? legendaryFrames : rarity >= Rarity.Epic ? epicFrames : baseFrames;
        }

        /// <summary>고리 절반이나 줄 하나를 재생하는 재사용 슬롯입니다.</summary>
        private sealed class ChainVisual
        {
            public SpriteRenderer renderer;
            public Sprite[] frames;
            public Transform follow;
            public SpriteRenderer anchor;
            public Vector2 offset;
            public Vector2 position;
            public float angle;
            public float lengthScale;
            public float vertical;
            public int orderOffset;
            public float time;
            public float pace;
            public bool afterimage;
        }

        [Header("옮겨 감기")]
        [SerializeField] private ChainHopSettings chainHop;

        private readonly List<ChainVisual> chainVisuals = new List<ChainVisual>();
        private readonly List<SpriteRenderer> chainRendererBuffer = new List<SpriteRenderer>();
        private int chainHitCount;
        private Vector2 chainPoint;

        private bool IsChainHopStep(Step step) => chainHop != null && chainHop.enabled && step != null && step == replacementStep;

        /// <summary>옮겨 감을 첫 번째 적이 없으면 옮겨 감기 대신 원래 동작을 냅니다.</summary>
        private bool CanBeginReplacement(Vector2 direction)
        {
            if (chainHop == null || !chainHop.enabled) return true;
            if (direction.sqrMagnitude < 0.0001f) direction = Vector2.right;
            hitTargets.Clear();
            float aim = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            Vector2 handOrigin = HandPosition;
            return TryFindChainTarget(handOrigin, handOrigin, 0, aim, GetAttackSize(), hitTargets, out _, out _, out _);
        }

        /// <summary>한 틱에 적 한 명을 때립니다. 더 때릴 적이 없으면 끈이 돌아오는 틱으로 건너뜁니다.</summary>
        private void ProcessChainHop(int tick)
        {
            if (tick < chainHop.startTick || tick >= chainHop.returnTick) return;

            Vector2 handOrigin = HandPosition;
            Vector2 origin = chainHitCount == 0 ? handOrigin : chainPoint;
            if (chainHitCount >= chainHop.maxTargets ||
                !TryFindChainTarget(handOrigin, origin, chainHitCount, swingAngle, sizeAtStart, hitTargets,
                    out Collider2D collision, out IDamageable target, out Vector2 hitPoint))
            {
                int skipped = chainHop.returnTick - tick;
                processedTick += skipped;
                stepTime += skipped * TickTime;
                return;
            }

            // 마지막 타격으로 적이 꺼지기 전에 이펙트를 붙입니다.
            hitTargets.Add(target);
            PlayChainVisuals(origin, collision, chainHitCount, swingElement, pace, false);
            chainPoint = collision.bounds.center;
            chainHitCount++;
            DealAttackDamage(target, damageAtStart * (chainHop.damageRatio + replacementBonus), hitPoint, fullChargeAttackIdAtStart);
            ApplyStatusEffects(target);
        }

        private void ProcessAfterimageChainHop(AfterimageInstance instance, int tick)
        {
            if (tick < chainHop.startTick || tick >= chainHop.returnTick || instance.chainHitCount >= chainHop.maxTargets) return;

            Vector2 handOrigin = instance.origin;
            Vector2 origin = instance.chainHitCount == 0 ? handOrigin : instance.chainPoint;
            if (!TryFindChainTarget(handOrigin, origin, instance.chainHitCount, instance.swingAngle, instance.sizeAtStart, instance.hitTargets,
                out Collider2D collision, out IDamageable target, out Vector2 hitPoint))
            {
                // 본 공격과 같이, 한 번 끊긴 연쇄는 다시 이어지지 않습니다.
                instance.chainHitCount = chainHop.maxTargets;
                return;
            }

            instance.hitTargets.Add(target);
            PlayChainVisuals(origin, collision, instance.chainHitCount, EquipmentTrait.None, instance.pace, true);
            instance.chainPoint = collision.bounds.center;
            instance.chainHitCount++;
            DealAttackDamage(target, instance.damageAtStart * (chainHop.damageRatio + instance.levelDamageBonus) *
                instance.afterimageDamageRatio, hitPoint, 0);
        }

        /// <summary>아직 맞지 않은 가장 가까운 적을 찾습니다. 첫 번째 적은 조준 방향 안에서만 찾습니다.</summary>
        private bool TryFindChainTarget(Vector2 handOrigin, Vector2 origin, int hitCount, float aimAngle, float size, HashSet<IDamageable> excluded,
            out Collider2D best, out IDamageable bestTarget, out Vector2 bestPoint)
        {
            best = null;
            bestTarget = null;
            bestPoint = origin;
            float range = (hitCount == 0 ? chainHop.firstRange : chainHop.hopRange) / PixelsPerUnit * size;
            float maxReachWorld = chainHop.maxReach > 0f ? chainHop.maxReach / PixelsPerUnit * size : float.PositiveInfinity;
            float maxReachSqr = float.IsInfinity(maxReachWorld) ? float.PositiveInfinity : maxReachWorld * maxReachWorld;
            int count;
            while ((count = Physics2D.OverlapCircleNonAlloc(origin, range, overlapBuffer)) >= overlapBuffer.Length)
                Array.Resize(ref overlapBuffer, overlapBuffer.Length * 2);

            float bestDistance = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                Collider2D collision = overlapBuffer[i];
                if (collision == null || !collision.enabled || !collision.gameObject.activeInHierarchy) continue;
                if (!MeleeHitFilter.TryGetTarget(collision, out IDamageable target, out DestructibleObstacle obstacle) ||
                    obstacle != null || excluded.Contains(target)) continue;

                Vector2 point = collision.ClosestPoint(origin);
                float distance = (point - origin).sqrMagnitude;
                if (distance >= bestDistance) continue;
                if (!float.IsInfinity(maxReachSqr))
                {
                    Vector2 closestFromHand = collision.ClosestPoint(handOrigin);
                    if ((closestFromHand - handOrigin).sqrMagnitude > maxReachSqr) continue;
                }
                if (hitCount == 0 && !IsInsideAngle(origin, collision, aimAngle, chainHop.firstHalfAngle)) continue;
                if (MeleeHitFilter.IsBehindWall(origin, point, collision)) continue;

                best = collision;
                bestTarget = target;
                bestPoint = point;
                bestDistance = distance;
            }
            Array.Clear(overlapBuffer, 0, count);
            return best != null;
        }

        private void PlayChainVisuals(Vector2 from, Collider2D target, int index, EquipmentTrait element, float effectPace, bool afterimage)
        {
            if (!IsVisible) return;
            ChainHopFrames set = chainHop.GetFrames(weaponData != null ? weaponData.rarity : Rarity.Common);
            if (set == null) return;

            Vector2 center = target.bounds.center;
            Transform follow = target.transform;
            SpriteRenderer anchor = FindChainAnchor(target);
            PlayChainRing(set.ringBack, index, follow, center, anchor, -1, element, effectPace, afterimage);
            PlayChainRing(set.ringFront, index, follow, center, anchor, 1, element, effectPace, afterimage);

            if (set.links == null || set.links.Length == 0) return;
            Vector2 path = center - from;
            float inset = index == 0 ? ChainFirstLinkInset : ChainLinkStartInset;
            float length = path.magnitude * ChainEffectPixelsPerUnit - inset - ChainLinkEndInset;
            if (length < ChainMinLinkLength) return;

            int linkIndex = Mathf.Clamp(Mathf.RoundToInt((length - ChainLinkBaseLength) / ChainLinkLengthStep), 0, set.links.Length - 1);
            ChainVisual link = TakeChainVisual(set.links[linkIndex], element, effectPace, afterimage);
            if (link == null) return;
            Vector2 direction = path.normalized;
            link.position = from + direction * (inset / ChainEffectPixelsPerUnit);
            link.angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            link.lengthScale = length / (ChainLinkBaseLength + ChainLinkLengthStep * linkIndex);
            // 줄이 좌우로 번갈아 휘도록 두 번마다 뒤집습니다.
            link.vertical = index % 4 < 2 ? 1f : -1f;
        }

        private void PlayChainRing(BodyFrameSet[] rings, int index, Transform follow, Vector2 center, SpriteRenderer anchor,
            int orderOffset, EquipmentTrait element, float effectPace, bool afterimage)
        {
            if (rings == null || rings.Length == 0) return;
            ChainVisual ring = TakeChainVisual(rings[index % rings.Length], element, effectPace, afterimage);
            if (ring == null) return;
            ring.follow = follow;
            ring.anchor = anchor;
            ring.offset = center - (Vector2)follow.position;
            ring.position = center;
            ring.orderOffset = orderOffset;
        }

        private ChainVisual TakeChainVisual(BodyFrameSet set, EquipmentTrait element, float effectPace, bool afterimage)
        {
            if (set == null || set.frames == null || set.frames.Length == 0) return null;

            ChainVisual visual = null;
            for (int i = 0; i < chainVisuals.Count; i++)
            {
                if (chainVisuals[i].frames != null) continue;
                visual = chainVisuals[i];
                break;
            }
            if (visual == null)
            {
                visual = new ChainVisual { renderer = CreateRenderer("ChainHopEffect") };
                chainVisuals.Add(visual);
            }

            visual.frames = elementEffects != null ? elementEffects.GetFrames(element, set.frames) : set.frames;
            visual.follow = null;
            visual.anchor = null;
            visual.offset = Vector2.zero;
            visual.angle = 0f;
            visual.lengthScale = 1f;
            visual.vertical = 1f;
            visual.orderOffset = 0;
            visual.time = 0f;
            visual.pace = effectPace;
            visual.afterimage = afterimage;
            return visual;
        }

        /// <summary>고리의 앞뒤를 정할 기준으로, 적의 그림 가운데 가장 큰 것을 찾습니다.</summary>
        private SpriteRenderer FindChainAnchor(Collider2D target)
        {
            Component root = target.GetComponentInParent<IDamageable>() as Component;
            (root != null ? root : target).GetComponentsInChildren(false, chainRendererBuffer);
            SpriteRenderer best = null;
            float bestArea = 0f;
            for (int i = 0; i < chainRendererBuffer.Count; i++)
            {
                SpriteRenderer candidate = chainRendererBuffer[i];
                if (!candidate.enabled || candidate.sprite == null) continue;
                Vector3 bounds = candidate.bounds.size;
                float area = bounds.x * bounds.y;
                if (area <= bestArea) continue;
                best = candidate;
                bestArea = area;
            }
            chainRendererBuffer.Clear();
            return best;
        }

        private void DrawChainVisuals(float deltaTime)
        {
            for (int i = 0; i < chainVisuals.Count; i++)
            {
                ChainVisual visual = chainVisuals[i];
                if (visual.frames == null) continue;

                int frame = Mathf.FloorToInt(visual.time / (visual.afterimage ? TickTime * AfterimageFrameTicks : TickTime));
                if (frame >= visual.frames.Length || !IsVisible || visual.renderer == null)
                {
                    StopChainVisual(visual);
                    continue;
                }

                // 적이 사라지면 마지막 위치에서 끝까지 보여 줍니다.
                if (visual.follow != null && visual.follow.gameObject.activeInHierarchy)
                    visual.position = (Vector2)visual.follow.position + visual.offset;
                else
                    visual.follow = null;

                SpriteRenderer item = visual.renderer;
                item.enabled = true;
                item.sprite = visual.frames[frame];
                item.color = visual.afterimage ? (Color)GetAfterimageColor(frame, visual.frames.Length) : Color.white;
                if (visual.follow != null && visual.anchor != null)
                {
                    item.sortingLayerID = visual.anchor.sortingLayerID;
                    item.sortingOrder = visual.anchor.sortingOrder + visual.orderOffset;
                }
                else if (visual.anchor == null || visual.time <= 0f)
                {
                    item.sortingLayerID = weaponRenderer.sortingLayerID;
                    item.sortingOrder = (ownerRenderer != null
                        ? Mathf.Max(weaponRenderer.sortingOrder, ownerRenderer.sortingOrder)
                        : weaponRenderer.sortingOrder) + 2 + visual.orderOffset;
                }

                Place(item.transform, visual.position, visual.angle, 1f, visual.vertical);
                Vector3 scale = item.transform.localScale;
                scale.x *= visual.lengthScale;
                item.transform.localScale = scale;
                visual.time += deltaTime * visual.pace;
            }
        }

        private static void StopChainVisual(ChainVisual visual)
        {
            visual.frames = null;
            visual.follow = null;
            visual.anchor = null;
            if (visual.renderer != null) visual.renderer.enabled = false;
        }

        private void StopChainVisuals(bool afterimagesOnly)
        {
            for (int i = 0; i < chainVisuals.Count; i++)
                if (!afterimagesOnly || chainVisuals[i].afterimage) StopChainVisual(chainVisuals[i]);
        }

        private void DestroyChainVisuals()
        {
            for (int i = 0; i < chainVisuals.Count; i++)
                if (chainVisuals[i].renderer != null) DestroyRendererObject(chainVisuals[i].renderer.gameObject);
            chainVisuals.Clear();
        }
    }
}
