using UnityEngine;

namespace Nytherion.GamePlay.Combat
{
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class RadianceTrail : MonoBehaviour
    {
        [SerializeField] private Texture2D starTexture;
        [SerializeField] private Material particleMaterial;
        [SerializeField, Min(0.01f)] private float spacing = 0.06f;
        [SerializeField, Min(0.01f)] private float lifetime = 0.46f;

        private ParticleSystem stars;
        private SpriteRenderer body;
        private Vector3 previous;
        private float remaining;
        private bool awaitingSpawn;
        private System.Random random;

        private void Awake()
        {
            body = GetComponent<SpriteRenderer>();
            random = new System.Random(GetInstanceID());
        }

        private void OnEnable()
        {
            awaitingSpawn = true;
            remaining = spacing;
            if (stars != null) stars.Play(false);
        }

        // 풀을 확장할 때는 OnEnable 이후에 발사 위치가 지정됩니다.
        private void FixedUpdate()
        {
            if (!awaitingSpawn) return;
            previous = transform.position;
            awaitingSpawn = false;
        }

        private void LateUpdate()
        {
            if (awaitingSpawn) return;
            Vector3 current = transform.position;
            Vector3 delta = current - previous;
            float distance = delta.magnitude;
            if (distance < 0.0001f) return;

            // 순간이동이나 풀 재배치 구간에는 별을 잇지 않습니다.
            if (distance > 1.5f || !body.enabled || body.sprite == null)
            {
                previous = current;
                remaining = spacing;
                return;
            }

            Vector3 direction = delta / distance;
            Vector3 side = new Vector3(-direction.y, direction.x, 0f);
            while (remaining <= distance)
            {
                if (stars == null) CreateStars();
                float drift = (float)random.NextDouble() * 2f - 1f;
                var particle = new ParticleSystem.EmitParams
                {
                    position = previous + direction * remaining + side * (drift * 0.09f),
                    velocity = side * (drift * 0.55f),
                    startSize = random.Next(3) == 0 ? 0.035f : 0.10f + (float)random.NextDouble() * 0.09f,
                    startLifetime = lifetime * (0.85f + 0.3f * (float)random.NextDouble())
                };
                stars.Emit(particle, 1);
                remaining += Mathf.Max(0.01f, spacing);
            }
            remaining -= distance;
            previous = current;
        }

        private void CreateStars()
        {
            // 풀에 반환된 뒤에도 이미 방출된 별은 해당 위치에서 수명을 마칩니다.
            var trail = new GameObject("휘광 별 궤적") { layer = gameObject.layer };
            trail.transform.SetParent(transform.parent, false);
            trail.transform.position = previous;
            stars = trail.AddComponent<ParticleSystem>();
            stars.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = stars.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Shape;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            main.maxParticles = 96;
            var emission = stars.emission;
            emission.enabled = false;
            var shape = stars.shape;
            shape.enabled = false;
            var size = stars.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.18f));
            var fade = stars.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.85f, 0.4f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;

            var renderer = trail.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = particleMaterial;
            renderer.sortingLayerID = body.sortingLayerID;
            renderer.sortingOrder = body.sortingOrder - 1;
            var properties = new MaterialPropertyBlock();
            properties.SetTexture("_MainTex", starTexture);
            renderer.SetPropertyBlock(properties);
            stars.Play();
        }

        private void OnDisable()
        {
            if (stars != null) stars.Stop(false, ParticleSystemStopBehavior.StopEmitting);
        }

        private void OnDestroy()
        {
            if (stars != null) Destroy(stars.gameObject);
        }
    }
}
