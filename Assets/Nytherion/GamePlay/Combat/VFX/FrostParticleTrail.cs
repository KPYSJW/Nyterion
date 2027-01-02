using UnityEngine;

namespace Nytherion.GamePlay.Combat
{
    /// <summary>
    /// 고드름·아이스샷 투사체가 공용으로 사용하는 월드 좌표 서리 입자 꼬리 관리기입니다.
    /// </summary>
    public sealed class FrostParticleTrail
    {
        private ParticleSystem trailParticleSystem;
        private Material trailMaterial;

        public ParticleSystem ParticleSystem => trailParticleSystem;
        public Material RuntimeMaterial => trailMaterial;
        public bool IsAlive => trailParticleSystem != null && (trailParticleSystem.isEmitting || trailParticleSystem.particleCount > 0);
        public int ParticleCount => trailParticleSystem != null ? trailParticleSystem.particleCount : 0;

        public void EnsureCreated(
            GameObject owner,
            SpriteRenderer referenceRenderer,
            Texture2D trailTexture,
            float trailParticlesPerUnit,
            float trailLifetime,
            float trailSize,
            float trailSpread,
            float trailDriftSpeed,
            Vector2 trailLocalOffset,
            Color trailColor)
        {
            if (owner == null || trailTexture == null || trailParticleSystem != null)
            {
                return;
            }

            GameObject trailObject = new GameObject("IcicleTrail");
            trailObject.layer = owner.layer;
            trailObject.transform.SetParent(owner.transform, false);
            trailObject.transform.localPosition = trailLocalOffset;

            trailParticleSystem = trailObject.AddComponent<ParticleSystem>();
            trailParticleSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = trailParticleSystem.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(
                trailLifetime * 0.75f,
                trailLifetime * 1.15f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(
                trailDriftSpeed * 0.6f,
                trailDriftSpeed);
            main.startSize = trailSize;
            main.startRotation = 0f;
            main.startColor = trailColor;
            main.maxParticles = 64;

            ParticleSystem.EmissionModule emission = trailParticleSystem.emission;
            emission.rateOverTime = 0f;
            emission.rateOverDistance = trailParticlesPerUnit;

            ParticleSystem.ShapeModule shape = trailParticleSystem.shape;
            shape.enabled = trailSpread > 0f;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = trailSpread;
            shape.radiusThickness = 1f;

            ParticleSystem.ColorOverLifetimeModule colorOverLifetime = trailParticleSystem.colorOverLifetime;
            colorOverLifetime.enabled = true;
            Gradient fadeGradient = new Gradient();
            fadeGradient.SetKeys(
                new[]
                {
                    new GradientColorKey(Color.white, 0f),
                    new GradientColorKey(Color.white, 1f)
                },
                new[]
                {
                    new GradientAlphaKey(1f, 0f),
                    new GradientAlphaKey(0.85f, 0.65f),
                    new GradientAlphaKey(0f, 1f)
                });
            colorOverLifetime.color = fadeGradient;

            ParticleSystem.TextureSheetAnimationModule textureAnimation = trailParticleSystem.textureSheetAnimation;
            textureAnimation.enabled = true;
            textureAnimation.mode = ParticleSystemAnimationMode.Grid;
            textureAnimation.numTilesX = 4;
            textureAnimation.numTilesY = 1;
            textureAnimation.animation = ParticleSystemAnimationType.WholeSheet;
            textureAnimation.frameOverTime = new ParticleSystem.MinMaxCurve(
                1f,
                AnimationCurve.Linear(0f, 0f, 1f, 0.999f));
            textureAnimation.cycleCount = 1;

            ParticleSystemRenderer trailRenderer = trailObject.GetComponent<ParticleSystemRenderer>();
            trailRenderer.renderMode = ParticleSystemRenderMode.Billboard;
            trailRenderer.alignment = ParticleSystemRenderSpace.View;

            if (referenceRenderer != null)
            {
                trailRenderer.sortingLayerID = referenceRenderer.sortingLayerID;
                trailRenderer.sortingOrder = referenceRenderer.sortingOrder - 1;
            }

            Shader trailShader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (trailShader == null)
            {
                trailShader = Shader.Find("Sprites/Default");
            }

            if (trailShader == null)
            {
                Debug.LogWarning("[FrostParticleTrail] IcicleTrail에 사용할 Unlit Sprite 셰이더를 찾지 못했습니다.", owner);
                return;
            }

            trailMaterial = new Material(trailShader);
            trailMaterial.name = "IcicleTrail (Runtime)";
            trailMaterial.hideFlags = HideFlags.HideAndDontSave;
            trailMaterial.mainTexture = trailTexture;
            trailRenderer.sharedMaterial = trailMaterial;
        }

        public void Play()
        {
            if (trailParticleSystem != null)
            {
                trailParticleSystem.Play(true);
            }
        }

        public void Stop(bool clearParticles)
        {
            if (trailParticleSystem == null)
            {
                return;
            }

            ParticleSystemStopBehavior stopBehavior = clearParticles
                ? ParticleSystemStopBehavior.StopEmittingAndClear
                : ParticleSystemStopBehavior.StopEmitting;
            trailParticleSystem.Stop(true, stopBehavior);
        }

        public void Dispose()
        {
            if (trailMaterial != null)
            {
                if (Application.isPlaying)
                {
                    Object.Destroy(trailMaterial);
                }
                else
                {
                    Object.DestroyImmediate(trailMaterial);
                }
                trailMaterial = null;
            }
        }
    }
}
