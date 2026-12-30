using System;
using System.Collections.Generic;
using Nytherion.Core.Enums;
using Nytherion.GamePlay.Characters.Player;
using UnityEngine;

namespace Nytherion.GamePlay.Combat
{
    /// <summary>마나 차저로 끝까지 모았을 때 나가는 전용 차징 공격(건틀릿 레이저)입니다.</summary>
    public sealed partial class ComboMeleeWeapon
    {
        private const float GlowReleaseTicks = 3f;
        private const float GlowFadeTicks = 7f;

        [Serializable]
        public sealed class ChargedAttack
        {
            [Tooltip("끝까지 모은 뒤 놓았을 때 콤보 대신 나가는 동작입니다. 비워 두면 이 무기에는 전용 차징 공격이 없습니다.")]
            public Step step;
            [Tooltip("전용 차징 공격이 나가는 최소 충전량입니다. 이보다 적게 모으면 원래 콤보가 나갑니다.")]
            [Range(0f, 1f)] public float minCharge = 0.99f;
            [Tooltip("일반~전설 순서로 모으는 동안 무기 둘레에 반복해 보여 줄 그림입니다.")]
            public BodyFrameSet[] gatherFrames;
            [Tooltip("일반~전설 순서의 빛나는 무기 그림입니다. 앞의 네 장은 점점 밝아지고, 다음 두 장은 최대일 때 번갈아, 마지막 장은 발사하는 순간에 씁니다.")]
            public BodyFrameSet[] glowFrames;
            [Tooltip("최대로 모았을 때 무기가 떨리는 폭(픽셀)")]
            [Min(0f)] public float shake = 1.6f;
            [Tooltip("모으는 동안 무기를 뒤로 당기는 최대 거리(픽셀)")]
            [Min(0f)] public float pull;
            [Tooltip("일반~전설 순서로 모으는 동안 캐릭터 뒤에 떠오르는 그림입니다. 충전량에 맞춰 넘어가고, 최대가 되면 마지막 네 장을 반복합니다.")]
            public BodyFrameSet[] auraFrames;
            public BeamCue beam;
        }

        [Serializable]
        public sealed class BeamCue
        {
            [Min(0)] public int tick;
            [Tooltip("레이저가 시작되는 거리(픽셀)")]
            [Min(0f)] public float muzzle = 36f;
            [Tooltip("첫 틱에 레이저 머리의 중심이 있는 거리(픽셀)")]
            [Min(0f)] public float headStart = 72f;
            [Tooltip("레이저 머리가 한 틱에 나가는 거리(픽셀)")]
            [Min(1f)] public float headSpeed = 60.8f;
            [Tooltip("머리 중심에서 앞 끝까지의 거리(픽셀)")]
            [Min(0f)] public float headLength = 40f;
            [Tooltip("사라지기 전까지 유지하는 틱 수")]
            [Min(1)] public int holdTicks = 11;
            [Tooltip("일반~전설 순서의 레이저 머리입니다. 첫 장은 출발, 나머지는 반복입니다.")]
            public BodyFrameSet[] headFrames;
            [Tooltip("일반~전설 순서의 레이저 시작 부분입니다. 앞의 네 장은 반복, 나머지는 사라지는 그림입니다.")]
            public BodyFrameSet[] startFrames;
            [Tooltip("일반~전설 순서의 레이저 몸통입니다. 가로로 이어지는 그림이며 장수는 시작 부분과 같습니다.")]
            public BodyFrameSet[] bodyFrames;
        }

        [Header("전용 차징 공격")]
        [Tooltip("마나 차저를 장착하고 끝까지 모았을 때 나가는 공격입니다.")]
        [SerializeField] private ChargedAttack chargedAttack;

        private readonly List<MeleeBeamVisual> beams = new List<MeleeBeamVisual>();
        private PlayerCombat ownerCombat;
        private SpriteRenderer chargeGlowRenderer;
        private SpriteRenderer chargeGatherRenderer;
        private SpriteRenderer chargeAuraRenderer;
        private Sprite[] chargeGlowFrames;
        private Sprite[] chargeGatherFrames;
        private Sprite[] chargeAuraFrames;
        private bool isChargedRequest;
        private bool isChargeShown;
        private float chargeShownTime;
        private float chargeFullTime;
        private float releaseGlowTime = -1f;
        private Vector2 chargeShake;
        private bool hasChargeElement;
        private EquipmentTrait chargeElement;

        private bool HasChargedAttack => chargedAttack != null && HasPoses(chargedAttack.step);

        public override void AttackWithGenericCharge(Vector2 direction, Vector3 targetPosition, float chargePercent)
        {
            isChargedRequest = HasChargedAttack && chargePercent >= chargedAttack.minCharge;
            try
            {
                base.AttackWithGenericCharge(direction, targetPosition, chargePercent);
            }
            finally
            {
                isChargedRequest = false;
            }
        }

        /// <summary>모으는 동안 보인 속성과 실제로 나가는 공격의 속성을 맞춥니다.</summary>
        private EquipmentTrait TakeSwingElement()
        {
            if (!hasChargeElement) return SelectSwingElement();
            hasChargeElement = false;
            return chargeElement;
        }

        /// <summary>모으는 동안의 진행과 떨림을 갱신합니다. 무기를 그리기 전에 부릅니다.</summary>
        private void UpdateChargeState(float deltaTime)
        {
            chargeShake = Vector2.zero;
            bool charging = HasChargedAttack && IsVisible && currentStep == null && ownerCombat != null &&
                ownerCombat.currentWeapon == this && ownerCombat.IsGenericCharging;
            if (!charging)
            {
                // 다음 공격이 속성을 가져가지 않고 모으기가 취소된 경우에는 예약을 지웁니다.
                if (isChargeShown) hasChargeElement = false;
                isChargeShown = false;
                return;
            }

            if (!isChargeShown)
            {
                isChargeShown = true;
                chargeShownTime = 0f;
                chargeFullTime = 0f;
                releaseGlowTime = -1f;
                chargeElement = SelectSwingElement();
                hasChargeElement = true;
                chargeGlowFrames = ResolveElementFrames(chargedAttack.glowFrames, chargeElement);
                chargeGatherFrames = ResolveElementFrames(chargedAttack.gatherFrames, chargeElement);
                chargeAuraFrames = ResolveElementFrames(chargedAttack.auraFrames, chargeElement);
            }
            else
            {
                chargeShownTime += deltaTime;
            }

            float remaining = 1f - Mathf.Clamp01(ownerCombat.GenericChargePercent);
            chargeShake.x = -chargedAttack.pull * (1f - remaining * remaining);
            if (ownerCombat.GenericChargePercent < chargedAttack.minCharge) return;
            chargeFullTime += deltaTime;
            // 틱마다 네 방향으로 튀어 떨리는 느낌을 냅니다.
            int beat = Mathf.FloorToInt(chargeFullTime / TickTime) % 4;
            float x = beat == 0 ? 0.6f : beat == 1 ? -0.6f : beat == 2 ? 0.4f : -0.4f;
            float y = beat == 0 ? 0.6f : beat == 1 ? -0.4f : beat == 2 ? -0.6f : 0.4f;
            chargeShake += new Vector2(x, y) * chargedAttack.shake;
        }

        private Sprite[] ResolveElementFrames(BodyFrameSet[] sets, EquipmentTrait element)
        {
            Sprite[] frames = GetRarityFrames(sets);
            return frames != null && elementEffects != null ? elementEffects.GetFrames(element, frames) : frames;
        }

        private void StartBeam()
        {
            chargeGlowFrames = ResolveElementFrames(chargedAttack.glowFrames, swingElement);
            releaseGlowTime = 0f;
            if (!IsVisible) return;
            PlayBeam(HandPosition, swingAngle, swingMirror, sizeAtStart, pace, swingElement, false);
        }

        private void PlayBeam(Vector2 origin, float angle, float mirror, float size, float beamPace, EquipmentTrait element, bool afterimage)
        {
            BeamCue cue = chargedAttack.beam;
            Sprite[] head = ResolveElementFrames(cue.headFrames, element);
            Sprite[] start = ResolveElementFrames(cue.startFrames, element);
            Sprite[] body = ResolveElementFrames(cue.bodyFrames, element);
            if (head == null || start == null || body == null) return;

            MeleeBeamVisual beam = beams.Find(item => !item.IsPlaying);
            if (beam == null)
            {
                beam = new MeleeBeamVisual(CreateRenderer("BeamHead"), CreateRenderer("BeamStart"), CreateRenderer("BeamBody"));
                beams.Add(beam);
            }
            beam.Play(cue, head, start, body, origin, angle, mirror, size, beamPace, afterimage);
        }

        private void DrawChargedAttack(float deltaTime, float attackDeltaTime)
        {
            DrawChargeAura();
            DrawChargeGather();
            DrawChargeGlow(attackDeltaTime);
            for (int i = 0; i < beams.Count; i++)
            {
                MeleeBeamVisual beam = beams[i];
                if (!beam.IsPlaying) continue;
                if (!IsVisible)
                {
                    beam.Stop();
                    continue;
                }
                // 본체의 레이저는 쏘는 동안 플레이어를 따라가고, 잔상의 레이저는 쏜 자리에 남습니다.
                if (!beam.IsAfterimage) beam.Origin = HandPosition;
                float length = GetBeamLength(beam.Origin, beam.Angle, out bool blocked);
                int order = ownerRenderer != null
                    ? Mathf.Max(weaponRenderer.sortingOrder, ownerRenderer.sortingOrder)
                    : weaponRenderer.sortingOrder;
                beam.Draw(this, length, blocked, weaponRenderer.sortingLayerID, order + (beam.IsAfterimage ? 1 : 2));
                beam.Advance(deltaTime);
            }
        }

        private void DrawChargeAura()
        {
            const int loopFrames = 4;
            if (!isChargeShown || chargeAuraFrames == null || chargeAuraFrames.Length <= loopFrames)
            {
                if (chargeAuraRenderer != null) chargeAuraRenderer.enabled = false;
                return;
            }
            if (chargeAuraRenderer == null) chargeAuraRenderer = CreateRenderer("ChargeAura");
            int rising = chargeAuraFrames.Length - loopFrames;
            float progress = ownerCombat.GenericChargePercent;
            int frame = progress >= chargedAttack.minCharge
                ? rising + Mathf.FloorToInt(chargeFullTime / TickTime) % loopFrames
                : Mathf.Clamp(Mathf.FloorToInt(progress * rising), 0, rising - 1);
            chargeAuraRenderer.enabled = true;
            chargeAuraRenderer.sprite = chargeAuraFrames[frame];
            chargeAuraRenderer.sortingLayerID = weaponRenderer.sortingLayerID;
            chargeAuraRenderer.sortingOrder = (ownerRenderer != null
                ? Mathf.Min(weaponRenderer.sortingOrder, ownerRenderer.sortingOrder)
                : weaponRenderer.sortingOrder) - 2;
            float size = GetRaritySize() * Mathf.Clamp(EffectSizeMultiplier, 0.25f, maxSizeMultiplier);
            Transform aimPoint = transform.parent;
            float aim = aimPoint != null ? aimPoint.eulerAngles.z : swingAngle;
            float mirror = aimPoint != null ? (aimPoint.localScale.y < 0f ? -1f : 1f) : swingMirror;
            Place(chargeAuraRenderer.transform, HandPosition, aim, size, mirror);
        }

        private void DrawChargeGather()
        {
            if (!isChargeShown || chargeGatherFrames == null)
            {
                if (chargeGatherRenderer != null) chargeGatherRenderer.enabled = false;
                return;
            }
            if (chargeGatherRenderer == null) chargeGatherRenderer = CreateRenderer("ChargeGather");
            chargeGatherRenderer.sprite = chargeGatherFrames[Mathf.FloorToInt(chargeShownTime / TickTime) % chargeGatherFrames.Length];
            ShowOverWeapon(chargeGatherRenderer, weaponRenderer, 2);
            // 뒤에 떠오르는 그림이 있으면 빨려 드는 빛도 캐릭터를 가리지 않게 그 바로 위에 그립니다.
            if (chargeAuraRenderer != null && chargeAuraRenderer.enabled)
                chargeGatherRenderer.sortingOrder = chargeAuraRenderer.sortingOrder + 1;
        }

        private void DrawChargeGlow(float attackDeltaTime)
        {
            int frame = -1;
            SpriteRenderer anchor = weaponRenderer;
            if (chargeGlowFrames != null && chargeGlowFrames.Length >= 7 && IsVisible)
            {
                if (isChargeShown)
                {
                    float progress = ownerCombat.GenericChargePercent;
                    frame = progress >= chargedAttack.minCharge
                        ? 4 + Mathf.FloorToInt(chargeFullTime / TickTime) / 2 % 2
                        : Mathf.Min(3, Mathf.FloorToInt(progress * 4f));
                }
                else if (releaseGlowTime >= 0f)
                {
                    float ticks = releaseGlowTime / TickTime;
                    int hold = chargedAttack.beam.holdTicks;
                    if (currentStep != chargedAttack.step || ticks >= hold + GlowFadeTicks) releaseGlowTime = -1f;
                    else
                    {
                        frame = ticks < GlowReleaseTicks ? 6
                            : ticks < hold ? 4 + Mathf.FloorToInt(ticks) / 2 % 2
                            : Mathf.Max(0, 3 - Mathf.FloorToInt(ticks - hold) / 2);
                        if (bodyRenderer != null && bodyRenderer.enabled) anchor = bodyRenderer;
                        releaseGlowTime += attackDeltaTime;
                    }
                }
            }
            if (frame < 0)
            {
                if (chargeGlowRenderer != null) chargeGlowRenderer.enabled = false;
                return;
            }
            if (chargeGlowRenderer == null) chargeGlowRenderer = CreateRenderer("ChargeGlow");
            chargeGlowRenderer.sprite = chargeGlowFrames[frame];
            ShowOverWeapon(chargeGlowRenderer, anchor, 1);
        }

        private static void ShowOverWeapon(SpriteRenderer target, SpriteRenderer anchor, int orderOffset)
        {
            target.enabled = true;
            target.sortingLayerID = anchor.sortingLayerID;
            target.sortingOrder = anchor.sortingOrder + orderOffset;
            // 같은 부모 아래에 있으므로 무기의 위치, 각도, 크기를 그대로 따라갑니다.
            target.transform.localPosition = anchor.transform.localPosition;
            target.transform.localRotation = anchor.transform.localRotation;
            target.transform.localScale = anchor.transform.localScale;
        }

        /// <summary>레이저 판정이 시작되고 지난 틱 수에 맞춰 머리가 닿은 거리(유닛)를 구합니다.</summary>
        private float GetBeamHitRange(int elapsedTicks, Vector2 origin, float angle, float size)
        {
            if (!HasChargedAttack) return 0f;
            BeamCue cue = chargedAttack.beam;
            float reached = (cue.headStart + cue.headLength + cue.headSpeed * elapsedTicks) / PixelsPerUnit * size;
            return Mathf.Min(reached, GetBeamLength(origin, angle, out _));
        }

        /// <summary>쏘는 방향으로 벽이나 카메라 끝까지의 거리(유닛)입니다.</summary>
        private static float GetBeamLength(Vector2 origin, float angle, out bool blocked)
        {
            Vector2 direction = Quaternion.Euler(0f, 0f, angle) * Vector2.right;
            float length = GetCameraEdgeDistance(origin, direction);
            blocked = MeleeHitFilter.TryGetWallDistance(origin, direction, length, out float wallDistance);
            return blocked ? wallDistance : length;
        }

        private static float GetCameraEdgeDistance(Vector2 origin, Vector2 direction)
        {
            const float fallback = 10f;
            Camera targetCamera = Camera.main;
            if (targetCamera == null || !targetCamera.orthographic) return fallback;

            Vector2 center = targetCamera.transform.position;
            float halfHeight = targetCamera.orthographicSize;
            float halfWidth = halfHeight * targetCamera.aspect;
            float distance = float.PositiveInfinity;
            if (Mathf.Abs(direction.x) > 0.0001f)
                distance = (center.x + Mathf.Sign(direction.x) * halfWidth - origin.x) / direction.x;
            if (Mathf.Abs(direction.y) > 0.0001f)
                distance = Mathf.Min(distance, (center.y + Mathf.Sign(direction.y) * halfHeight - origin.y) / direction.y);
            return distance > 0f && !float.IsInfinity(distance) ? distance : fallback;
        }

        private void StopAfterimageBeams()
        {
            foreach (MeleeBeamVisual beam in beams)
                if (beam.IsAfterimage) beam.Stop();
        }

        private void ResetChargedAttack()
        {
            isChargedRequest = false;
            isChargeShown = false;
            hasChargeElement = false;
            releaseGlowTime = -1f;
            chargeShake = Vector2.zero;
            if (chargeGlowRenderer != null) chargeGlowRenderer.enabled = false;
            if (chargeGatherRenderer != null) chargeGatherRenderer.enabled = false;
            if (chargeAuraRenderer != null) chargeAuraRenderer.enabled = false;
            foreach (MeleeBeamVisual beam in beams) beam.Stop();
        }

        private void DestroyChargedAttackRenderers()
        {
            if (chargeGlowRenderer != null) DestroyRendererObject(chargeGlowRenderer.gameObject);
            if (chargeGatherRenderer != null) DestroyRendererObject(chargeGatherRenderer.gameObject);
            if (chargeAuraRenderer != null) DestroyRendererObject(chargeAuraRenderer.gameObject);
            foreach (MeleeBeamVisual beam in beams)
                foreach (SpriteRenderer part in beam.Parts)
                    if (part != null) DestroyRendererObject(part.gameObject);
            beams.Clear();
        }

        /// <summary>머리, 시작 부분, 이어 붙이는 몸통으로 이루어진 레이저 한 줄기입니다.</summary>
        private sealed class MeleeBeamVisual
        {
            private const int LoopFrames = 4;

            private readonly SpriteRenderer head;
            private readonly SpriteRenderer start;
            private readonly SpriteRenderer body;
            private BeamCue cue;
            private Sprite[] headFrames;
            private Sprite[] startFrames;
            private Sprite[] bodyFrames;
            private float mirror;
            private float size;
            private float pace;
            private float time;

            public MeleeBeamVisual(SpriteRenderer head, SpriteRenderer start, SpriteRenderer body)
            {
                this.head = head;
                this.start = start;
                this.body = body;
                Parts = new[] { head, start, body };
                // 길이에 맞춰 잘리거나 이어지도록 타일 방식으로 그립니다.
                start.drawMode = SpriteDrawMode.Tiled;
                body.drawMode = SpriteDrawMode.Tiled;
                Stop();
            }

            public SpriteRenderer[] Parts { get; }
            public bool IsPlaying { get; private set; }
            public bool IsAfterimage { get; private set; }
            public Vector2 Origin { get; set; }
            public float Angle { get; private set; }

            public void Play(BeamCue beamCue, Sprite[] headSprites, Sprite[] startSprites, Sprite[] bodySprites,
                Vector2 origin, float angle, float beamMirror, float beamSize, float beamPace, bool afterimage)
            {
                cue = beamCue;
                headFrames = headSprites;
                startFrames = startSprites;
                bodyFrames = bodySprites;
                Origin = origin;
                Angle = angle;
                mirror = beamMirror;
                size = beamSize;
                pace = beamPace;
                IsAfterimage = afterimage;
                time = 0f;
                IsPlaying = true;
            }

            public void Stop()
            {
                IsPlaying = false;
                foreach (SpriteRenderer part in Parts)
                    if (part != null) part.enabled = false;
            }

            public void Advance(float deltaTime) => time += deltaTime * pace;

            public void Draw(ComboMeleeWeapon weapon, float length, bool blocked, int sortingLayer, int order)
            {
                int tick = Mathf.FloorToInt(time / TickTime);
                int frame = tick < cue.holdTicks ? tick % LoopFrames : LoopFrames + tick - cue.holdTicks;
                if (frame >= bodyFrames.Length || frame >= startFrames.Length)
                {
                    Stop();
                    return;
                }

                float scale = size / PixelsPerUnit;
                float headCenter = (cue.headStart + cue.headSpeed * tick) * scale;
                float headLength = cue.headLength * scale;
                float muzzle = cue.muzzle * scale;
                Color color = IsAfterimage ? (Color)GetAfterimageColor(tick / 2, (cue.holdTicks + bodyFrames.Length) / 2) : Color.white;

                // 벽에 막히면 벽 앞에서 멈추고, 아니면 카메라 밖까지 나갑니다.
                bool showHead = blocked ? headCenter < length : headCenter - headLength < length;
                head.enabled = showHead;
                if (showHead)
                {
                    head.sprite = headFrames[tick == 0 || headFrames.Length < 2 ? 0 : 1 + (tick - 1) % (headFrames.Length - 1)];
                    Show(head, weapon, headCenter, color, sortingLayer, order + 1);
                }

                float end = Mathf.Min(headCenter, blocked ? length : length + headLength);
                // 첫 틱에는 머리만 보여 시작 부분이 머리 앞으로 삐져나오지 않게 합니다.
                float startWidth = tick == 0 ? 0f : Mathf.Min(startFrames[frame].bounds.size.x * size, end - muzzle);
                ShowStrip(start, startFrames[frame], weapon, muzzle, startWidth, color, sortingLayer, order);
                float bodyStart = muzzle + startFrames[frame].bounds.size.x * size;
                ShowStrip(body, bodyFrames[frame], weapon, bodyStart, tick == 0 ? 0f : end - bodyStart, color, sortingLayer, order);
            }

            private void ShowStrip(SpriteRenderer part, Sprite sprite, ComboMeleeWeapon weapon, float distance, float width,
                Color color, int sortingLayer, int order)
            {
                part.enabled = width > 0.01f;
                if (!part.enabled) return;
                part.sprite = sprite;
                part.size = new Vector2(width / size, sprite.bounds.size.y);
                Show(part, weapon, distance, color, sortingLayer, order);
            }

            private void Show(SpriteRenderer part, ComboMeleeWeapon weapon, float distance, Color color, int sortingLayer, int order)
            {
                part.color = color;
                part.sortingLayerID = sortingLayer;
                part.sortingOrder = order;
                Vector2 forward = Quaternion.Euler(0f, 0f, Angle) * Vector2.right;
                weapon.Place(part.transform, Origin + forward * distance, Angle, size, mirror);
            }
        }
    }
}
