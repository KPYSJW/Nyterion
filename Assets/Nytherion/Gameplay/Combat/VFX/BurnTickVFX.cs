using System.Collections.Generic;
using UnityEngine;

namespace Nytherion.GamePlay.Combat
{
    /// <summary>화상·저주·어둠 지속 중 몸체 주변에 상태이상 입자를 반복해서 표시합니다.</summary>
    [DefaultExecutionOrder(1100)]
    public sealed class BurnTickVFX : MonoBehaviour
    {
        [SerializeField] private Sprite[] frames;
        [SerializeField, Tooltip("각 행에 정사각형 프레임 10장으로 구성한 입자 애니메이션 시트입니다.")]
        private Texture2D animationSheet;
        [SerializeField, Min(0f), InspectorName("초당 불꽃 수")]
        [Tooltip("몬스터 한 마리에 초당 생성할 불꽃 수입니다.")]
        private float emissionPerSecond = 6f;
        [SerializeField, Min(1), InspectorName("최대 불꽃 수")]
        [Tooltip("몬스터 한 마리에 동시에 표시할 수 있는 불꽃의 최대 개수입니다.")]
        private int maxParticles = 24;
        [SerializeField, Min(0f), InspectorName("최소 상승 속도")]
        private float minRiseSpeed = 0.45f;
        [SerializeField, Min(0f), InspectorName("최대 상승 속도")]
        private float maxRiseSpeed = 0.8f;
        [SerializeField, Min(0f), InspectorName("좌우 흔들림 속도")]
        private float horizontalDrift = 0.08f;
        [SerializeField, Min(0.01f), InspectorName("최소 수명 (초)")]
        private float minLifetime = 0.2f;
        [SerializeField, Min(0.01f), InspectorName("최대 수명 (초)")]
        private float maxLifetime = 0.4f;
        [SerializeField, InspectorName("수명에 따른 크기")]
        private AnimationCurve sizeOverLifetime = CreateDefaultSizeCurve();

        [Header("확장 설정 (기본값은 기존 저주·어둠 동작과 동일)")]
        [SerializeField, InspectorName("수명 크기 변화 끄기")]
        private bool disableSizeOverLifetime;
        [SerializeField, InspectorName("수명 투명해짐 끄기")]
        private bool disableFadeOverLifetime;
        [SerializeField, InspectorName("몸 너비 비례 개수 배율")]
        private bool scaleEmissionByBodyWidth;
        [SerializeField, Min(0.1f), InspectorName("너비 배율 최솟값")]
        private float minBodyWidthEmissionScale = 1f;
        [SerializeField, Min(0.1f), InspectorName("너비 배율 최댓값")]
        private float maxBodyWidthEmissionScale = 2.5f;

        [Header("보조 입자 (작은 불꽃 등, 시트 미지정 시 비활성)")]
        [SerializeField, Tooltip("보조 입자용 10열 애니메이션 시트. 비워 두면 보조 입자를 생성하지 않습니다.")]
        private Texture2D secondaryAnimationSheet;
        [SerializeField, Min(0f), InspectorName("보조 초당 생성 수")]
        private float secondaryEmissionPerSecond;
        [SerializeField, Min(1), InspectorName("보조 최대 입자 수")]
        private int secondaryMaxParticles = 48;
        [SerializeField, Min(0f), InspectorName("보조 최소 상승 속도")]
        private float secondaryMinRiseSpeed = 0.6f;
        [SerializeField, Min(0f), InspectorName("보조 최대 상승 속도")]
        private float secondaryMaxRiseSpeed = 0.9f;
        [SerializeField, Min(0f), InspectorName("보조 좌우 흔들림 속도")]
        private float secondaryHorizontalDrift = 0.08f;
        [SerializeField, Min(0.01f), InspectorName("보조 최소 수명 (초)")]
        private float secondaryMinLifetime = 0.45f;
        [SerializeField, Min(0.01f), InspectorName("보조 최대 수명 (초)")]
        private float secondaryMaxLifetime = 0.6f;
        [SerializeField, InspectorName("보조 가로 위치 가운데 치우침")]
        private bool secondaryCenterBiasedX = true;

        private SpriteRenderer body;
        private ParticleSystem particles;
        private ParticleSystemRenderer particleRenderer;
        private Material particleMaterial;

        private ParticleSystem secondaryParticles;
        private ParticleSystemRenderer secondaryParticleRenderer;
        private Material secondaryParticleMaterial;

        private readonly SpriteBodyBounds bodyBounds = new SpriteBodyBounds();
        private readonly List<List<Vector2>> outlines = new List<List<Vector2>>();
        private int activeOutlineCount;
        private Sprite cachedSprite;
        private Bounds localBounds;
        private float emissionTimer;
        private float secondaryEmissionTimer;
        private float currentWidthEmissionScale = 1f;

        private float appliedMinRiseSpeed = -1f;
        private float appliedMaxRiseSpeed = -1f;
        private float appliedHorizontalDrift = -1f;
        private float appliedMinLifetime = -1f;
        private float appliedMaxLifetime = -1f;
        private int appliedMaxParticles;

        private float appliedSecMinRiseSpeed = -1f;
        private float appliedSecMaxRiseSpeed = -1f;
        private float appliedSecHorizontalDrift = -1f;
        private float appliedSecMinLifetime = -1f;
        private float appliedSecMaxLifetime = -1f;
        private int appliedSecMaxParticles;

        private bool HasSecondaryLayer => secondaryAnimationSheet != null && secondaryEmissionPerSecond > 0f;

        public ParticleSystem PrimaryParticles => particles;
        public ParticleSystem SecondaryParticles => secondaryParticles;
        public ParticleSystemRenderer PrimaryRenderer => particleRenderer;
        public ParticleSystemRenderer SecondaryRenderer => secondaryParticleRenderer;
        public float CurrentWidthEmissionScale => currentWidthEmissionScale;

        private static AnimationCurve CreateDefaultSizeCurve() =>
            new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.65f, 0.8f), new Keyframe(1f, 0.15f));

        public void Play(SpriteRenderer source)
        {
            if (source == null || source.sprite == null ||
                (animationSheet == null && (frames == null || frames.Length == 0))) return;
            if (particles != null && particles.isPlaying) return;
            body = source;
            EnsureParticles();
            gameObject.SetActive(true);
            enabled = true;
            UpdatePlacement();
            particles.Play();
            if (secondaryParticles != null) secondaryParticles.Play();
            emissionTimer = 0f;
            secondaryEmissionTimer = 0f;
        }

        private void EnsureParticles()
        {
            if (particles == null)
            {
                // 보조 입자(작은 불꽃)가 불똥보다 아래에 그려지도록 먼저 생성한다.
                if (HasSecondaryLayer && secondaryParticles == null)
                {
                    CreateParticleLayer(
                        "화상 작은 불꽃 입자",
                        secondaryAnimationSheet,
                        null,
                        sortingFudge: 0.1f,
                        out secondaryParticles,
                        out secondaryParticleRenderer,
                        out secondaryParticleMaterial);
                }

                CreateParticleLayer(
                    "화상 불꽃 입자",
                    animationSheet,
                    frames,
                    sortingFudge: 0f,
                    out particles,
                    out particleRenderer,
                    out particleMaterial);
            }
            else if (HasSecondaryLayer && secondaryParticles == null)
            {
                CreateParticleLayer(
                    "화상 작은 불꽃 입자",
                    secondaryAnimationSheet,
                    null,
                    sortingFudge: 0.1f,
                    out secondaryParticles,
                    out secondaryParticleRenderer,
                    out secondaryParticleMaterial);
                secondaryParticles.transform.SetSiblingIndex(0);
            }

            ApplyParticleSettings();
        }

        private void CreateParticleLayer(
            string childName,
            Texture2D sheet,
            Sprite[] fallbackFrames,
            float sortingFudge,
            out ParticleSystem ps,
            out ParticleSystemRenderer psRenderer,
            out Material psMaterial)
        {
            GameObject child = new GameObject(childName);
            child.transform.SetParent(transform, false);
            ps = child.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.85f, 1f);

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = false;

            ParticleSystem.VelocityOverLifetimeModule velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.Local;
            velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);

            ParticleSystem.SizeOverLifetimeModule sizeModule = ps.sizeOverLifetime;
            if (disableSizeOverLifetime)
            {
                sizeModule.enabled = false;
            }
            else
            {
                sizeModule.enabled = true;
                AnimationCurve sizeCurve = sizeOverLifetime != null && sizeOverLifetime.length > 0
                    ? sizeOverLifetime
                    : CreateDefaultSizeCurve();
                sizeModule.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);
            }

            ParticleSystem.ColorOverLifetimeModule colorOverLifetime = ps.colorOverLifetime;
            if (disableFadeOverLifetime)
            {
                colorOverLifetime.enabled = false;
            }
            else
            {
                colorOverLifetime.enabled = true;
                Gradient fade = new Gradient();
                fade.SetKeys(
                    new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
                colorOverLifetime.color = fade;
            }

            ParticleSystem.TextureSheetAnimationModule animation = ps.textureSheetAnimation;
            animation.enabled = true;
            if (sheet != null)
            {
                // 입자마다 한 행을 선택하고, 수명 동안 해당 행의 프레임만 재생합니다.
                animation.mode = ParticleSystemAnimationMode.Grid;
                animation.numTilesX = 10;
                animation.numTilesY = sheet.width > 0
                    ? Mathf.Max(1, Mathf.RoundToInt(sheet.height * 10f / sheet.width))
                    : 1;
                animation.animation = ParticleSystemAnimationType.SingleRow;
                animation.rowMode = ParticleSystemAnimationRowMode.Random;
            }
            else if (fallbackFrames != null)
            {
                animation.mode = ParticleSystemAnimationMode.Sprites;
                for (int i = 0; i < fallbackFrames.Length; i++)
                {
                    if (fallbackFrames[i] != null) animation.AddSprite(fallbackFrames[i]);
                }
            }
            animation.timeMode = ParticleSystemAnimationTimeMode.Lifetime;
            animation.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 1f));
            animation.startFrame = new ParticleSystem.MinMaxCurve(0f);
            animation.cycleCount = 1;

            psRenderer = child.GetComponent<ParticleSystemRenderer>();
            psRenderer.renderMode = ParticleSystemRenderMode.Billboard;
            psRenderer.alignment = ParticleSystemRenderSpace.View;
            psRenderer.sortingFudge = sortingFudge;
            psMaterial = new Material(body.sharedMaterial);
            psMaterial.mainTexture = sheet != null ? sheet : fallbackFrames[0].texture;
            psRenderer.sharedMaterial = psMaterial;
        }

        private void LateUpdate()
        {
            if (body == null || body.sprite == null || !body.enabled || !body.gameObject.activeInHierarchy)
            {
                Stop();
                return;
            }

            UpdatePlacement();
            ApplyParticleSettings();

            float dt = Time.deltaTime;
            EmitLayer(particles, emissionPerSecond * currentWidthEmissionScale, maxParticles, false, ref emissionTimer, dt);
            if (secondaryParticles != null && secondaryEmissionPerSecond > 0f)
            {
                EmitLayer(secondaryParticles, secondaryEmissionPerSecond * currentWidthEmissionScale, secondaryMaxParticles, secondaryCenterBiasedX, ref secondaryEmissionTimer, dt);
            }
        }

        private void EmitLayer(
            ParticleSystem target,
            float ratePerSecond,
            int maxCount,
            bool centerBiasedX,
            ref float timer,
            float dt)
        {
            if (target == null || ratePerSecond <= 0f) return;
            timer += dt;
            float interval = 1f / ratePerSecond;
            while (timer >= interval)
            {
                timer -= interval;
                if (target.particleCount >= maxCount || !TryGetBodyPoint(centerBiasedX, out Vector2 point)) continue;
                if (body.flipX) point.x = -point.x;
                if (body.flipY) point.y = -point.y;
                Vector3 worldPoint = body.transform.TransformPoint(point);
                ParticleSystem.EmitParams parameters = new ParticleSystem.EmitParams();
                parameters.position = target.transform.InverseTransformPoint(worldPoint);
                target.Emit(parameters, 1);
            }
        }

        private void ApplyParticleSettings()
        {
            if (particles != null)
            {
                float minimumSpeed = Mathf.Max(0f, minRiseSpeed);
                float maximumSpeed = Mathf.Max(minimumSpeed, maxRiseSpeed);
                float drift = Mathf.Max(0f, horizontalDrift);
                float minimumLifetime = Mathf.Max(0.01f, minLifetime);
                float maximumLifetime = Mathf.Max(minimumLifetime, maxLifetime);
                int maximumParticles = Mathf.Max(1, maxParticles);
                if (appliedMinRiseSpeed != minimumSpeed || appliedMaxRiseSpeed != maximumSpeed ||
                    appliedHorizontalDrift != drift ||
                    appliedMinLifetime != minimumLifetime || appliedMaxLifetime != maximumLifetime ||
                    appliedMaxParticles != maximumParticles)
                {
                    ParticleSystem.MainModule main = particles.main;
                    main.startLifetime = new ParticleSystem.MinMaxCurve(minimumLifetime, maximumLifetime);
                    main.maxParticles = maximumParticles;
                    ParticleSystem.VelocityOverLifetimeModule velocity = particles.velocityOverLifetime;
                    velocity.x = new ParticleSystem.MinMaxCurve(-drift, drift);
                    velocity.y = new ParticleSystem.MinMaxCurve(minimumSpeed, maximumSpeed);
                    appliedMinRiseSpeed = minimumSpeed;
                    appliedMaxRiseSpeed = maximumSpeed;
                    appliedHorizontalDrift = drift;
                    appliedMinLifetime = minimumLifetime;
                    appliedMaxLifetime = maximumLifetime;
                    appliedMaxParticles = maximumParticles;
                }
            }

            if (secondaryParticles != null)
            {
                float minimumSpeed = Mathf.Max(0f, secondaryMinRiseSpeed);
                float maximumSpeed = Mathf.Max(minimumSpeed, secondaryMaxRiseSpeed);
                float drift = Mathf.Max(0f, secondaryHorizontalDrift);
                float minimumLifetime = Mathf.Max(0.01f, secondaryMinLifetime);
                float maximumLifetime = Mathf.Max(minimumLifetime, secondaryMaxLifetime);
                int maximumParticles = Mathf.Max(1, secondaryMaxParticles);
                if (appliedSecMinRiseSpeed != minimumSpeed || appliedSecMaxRiseSpeed != maximumSpeed ||
                    appliedSecHorizontalDrift != drift ||
                    appliedSecMinLifetime != minimumLifetime || appliedSecMaxLifetime != maximumLifetime ||
                    appliedSecMaxParticles != maximumParticles)
                {
                    ParticleSystem.MainModule main = secondaryParticles.main;
                    main.startLifetime = new ParticleSystem.MinMaxCurve(minimumLifetime, maximumLifetime);
                    main.maxParticles = maximumParticles;
                    ParticleSystem.VelocityOverLifetimeModule velocity = secondaryParticles.velocityOverLifetime;
                    velocity.x = new ParticleSystem.MinMaxCurve(-drift, drift);
                    velocity.y = new ParticleSystem.MinMaxCurve(minimumSpeed, maximumSpeed);
                    appliedSecMinRiseSpeed = minimumSpeed;
                    appliedSecMaxRiseSpeed = maximumSpeed;
                    appliedSecHorizontalDrift = drift;
                    appliedSecMinLifetime = minimumLifetime;
                    appliedSecMaxLifetime = maximumLifetime;
                    appliedSecMaxParticles = maximumParticles;
                }
            }
        }

        private void OnValidate()
        {
            emissionPerSecond = Mathf.Max(0f, emissionPerSecond);
            maxParticles = Mathf.Max(1, maxParticles);
            minRiseSpeed = Mathf.Max(0f, minRiseSpeed);
            maxRiseSpeed = Mathf.Max(minRiseSpeed, maxRiseSpeed);
            horizontalDrift = Mathf.Max(0f, horizontalDrift);
            minLifetime = Mathf.Max(0.01f, minLifetime);
            maxLifetime = Mathf.Max(minLifetime, maxLifetime);

            minBodyWidthEmissionScale = Mathf.Max(0.1f, minBodyWidthEmissionScale);
            maxBodyWidthEmissionScale = Mathf.Max(minBodyWidthEmissionScale, maxBodyWidthEmissionScale);
            secondaryEmissionPerSecond = Mathf.Max(0f, secondaryEmissionPerSecond);
            secondaryMaxParticles = Mathf.Max(1, secondaryMaxParticles);
            secondaryMinRiseSpeed = Mathf.Max(0f, secondaryMinRiseSpeed);
            secondaryMaxRiseSpeed = Mathf.Max(secondaryMinRiseSpeed, secondaryMaxRiseSpeed);
            secondaryHorizontalDrift = Mathf.Max(0f, secondaryHorizontalDrift);
            secondaryMinLifetime = Mathf.Max(0.01f, secondaryMinLifetime);
            secondaryMaxLifetime = Mathf.Max(secondaryMinLifetime, secondaryMaxLifetime);
        }

        private void UpdatePlacement()
        {
            Bounds bounds = bodyBounds.GetBounds(body);
            float size = Mathf.Clamp(bounds.size.y, 0.6f, 1.8f);
            currentWidthEmissionScale = scaleEmissionByBodyWidth
                ? Mathf.Clamp(bounds.size.x, minBodyWidthEmissionScale, maxBodyWidthEmissionScale)
                : 1f;

            ApplyLayerPlacement(particles, particleRenderer, bounds.center, size);
            if (secondaryParticles != null)
            {
                ApplyLayerPlacement(secondaryParticles, secondaryParticleRenderer, bounds.center, size);
            }
        }

        private void ApplyLayerPlacement(ParticleSystem target, ParticleSystemRenderer targetRenderer, Vector3 center, float size)
        {
            Transform emitter = target.transform;
            emitter.position = center;
            emitter.rotation = Quaternion.identity;
            Vector3 parentScale = emitter.parent.lossyScale;
            emitter.localScale = new Vector3(InverseScale(parentScale.x), InverseScale(parentScale.y), InverseScale(parentScale.z));
            ParticleSystem.MainModule main = target.main;
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.85f, size);
            targetRenderer.sortingLayerID = body.sortingLayerID;
            targetRenderer.sortingOrder = body.sortingOrder + 1;
        }

        private bool TryGetBodyPoint(bool centerBiasedX, out Vector2 point)
        {
            Sprite sprite = body.sprite;
            if (cachedSprite != sprite) CacheOutlines(sprite);
            point = default;
            if (activeOutlineCount == 0) return false;

            // 발 아래에 입자가 걸리지 않도록 몸체의 아래쪽 일부는 제외합니다.
            float minY = body.flipY ? localBounds.min.y : Mathf.Lerp(localBounds.min.y, localBounds.max.y, 0.18f);
            float maxY = body.flipY ? Mathf.Lerp(localBounds.min.y, localBounds.max.y, 0.82f) : localBounds.max.y;
            for (int attempt = 0; attempt < 32; attempt++)
            {
                // 대부분 아래쪽에서 시작하되 머리 쪽도 가끔 선택합니다.
                float height = Random.value;
                if (Random.value < 0.75f) height = Mathf.Min(height, Random.value);
                if (body.flipY) height = 1f - height;

                float x = centerBiasedX
                    ? (Random.Range(localBounds.min.x, localBounds.max.x) + Random.Range(localBounds.min.x, localBounds.max.x)) * 0.5f
                    : Random.Range(localBounds.min.x, localBounds.max.x);
                Vector2 candidate = new Vector2(x, Mathf.Lerp(minY, maxY, height));

                for (int o = 0; o < activeOutlineCount; o++)
                {
                    if (!ContainsPoint(outlines[o], candidate)) continue;
                    point = candidate;
                    return true;
                }
            }
            return false;
        }

        private void CacheOutlines(Sprite sprite)
        {
            cachedSprite = sprite;
            activeOutlineCount = 0;
            bool hasPoint = false;
            localBounds = default;
            int shapeCount = sprite.GetPhysicsShapeCount();
            for (int i = 0; i < shapeCount; i++)
            {
                List<Vector2> outline;
                if (activeOutlineCount < outlines.Count)
                {
                    outline = outlines[activeOutlineCount];
                    outline.Clear();
                }
                else
                {
                    outline = new List<Vector2>();
                    outlines.Add(outline);
                }

                sprite.GetPhysicsShape(i, outline);
                if (outline.Count < 3) continue;
                activeOutlineCount++;
                for (int v = 0; v < outline.Count; v++)
                {
                    Vector2 vertex = outline[v];
                    if (hasPoint) localBounds.Encapsulate(vertex);
                    else { localBounds = new Bounds(vertex, Vector3.zero); hasPoint = true; }
                }
            }
        }

        private static bool ContainsPoint(List<Vector2> outline, Vector2 point)
        {
            bool inside = false;
            for (int i = 0, previous = outline.Count - 1; i < outline.Count; previous = i++)
            {
                Vector2 a = outline[i];
                Vector2 b = outline[previous];
                if ((a.y > point.y) != (b.y > point.y) &&
                    point.x < (b.x - a.x) * (point.y - a.y) / (b.y - a.y) + a.x)
                    inside = !inside;
            }
            return inside;
        }

        private static float InverseScale(float value) => Mathf.Abs(value) < 0.001f ? 1f : 1f / value;

        public void Stop()
        {
            if (particles != null) particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (secondaryParticles != null) secondaryParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            emissionTimer = 0f;
            secondaryEmissionTimer = 0f;
            body = null;
            enabled = false;
        }

        private void OnDisable() => Stop();

        private void OnDestroy()
        {
            DestroyMaterial(ref particleMaterial);
            DestroyMaterial(ref secondaryParticleMaterial);
        }

        private static void DestroyMaterial(ref Material mat)
        {
            if (mat == null) return;
#if UNITY_EDITOR
            if (!Application.isPlaying) { DestroyImmediate(mat); mat = null; return; }
#endif
            Destroy(mat);
            mat = null;
        }
    }
}
