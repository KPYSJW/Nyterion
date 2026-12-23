using Nytherion.GamePlay.Combat;
using UnityEngine;

namespace Nytherion.Gameplay.Relics.Modules
{
    [RequireComponent(typeof(SpriteRenderer))]
    [DisallowMultipleComponent]
    public sealed class FollowerProjectileVisual : MonoBehaviour
    {
        [SerializeField] private Sprite[] castFrames;
        [SerializeField] private Sprite[] launchFrames;
        [SerializeField] private Sprite[] flightFrames;
        [SerializeField, Min(1)] private int framesPerSecond = 50;

        public Sprite[] CastFrames => castFrames;

        private SpriteRenderer target;
        private float startTime;
        private readonly ProjectileTrailPath path = new ProjectileTrailPath();
        private const int Sections = 32;
        private const int VertexCount = (Sections + 2) * 2;
        private MeshRenderer curvedRenderer;
        private Mesh mesh;
        private Vector3[] vertices;
        private Vector2[] uvs;
        private Vector4[] tangents;
        private MaterialPropertyBlock properties;

        private void Awake()
        {
            target = GetComponent<SpriteRenderer>();
        }

        private void OnEnable()
        {
            // 풀에서 재사용할 때 이전 발사의 꼬리를 남기지 않습니다.
            startTime = Time.time;
            path.Reset(transform.position);
            UpdateFrame(0);
        }

        private void Update()
        {
            UpdateFrame(Mathf.FloorToInt((Time.time - startTime) * framesPerSecond));
        }

        private void UpdateFrame(int index)
        {
            if (flightFrames == null || flightFrames.Length == 0)
                return;

            Sprite frame = launchFrames != null && index < launchFrames.Length
                ? launchFrames[index]
                : flightFrames[index % flightFrames.Length];
            if (target.sprite != frame)
                target.sprite = frame;
        }

        private void LateUpdate()
        {
            path.Record(transform.position);
            Sprite sprite = target.sprite;
            float scale = transform.lossyScale.x;
            if (!target.enabled || sprite == null || sprite.packed ||
                !path.IsCurved(sprite.pivot.x * scale / sprite.pixelsPerUnit))
            {
                RestoreSprite();
                return;
            }

            if (curvedRenderer == null) CreateMesh();
            BendSprite(sprite, scale);
            curvedRenderer.sortingLayerID = target.sortingLayerID;
            curvedRenderer.sortingOrder = target.sortingOrder;
            properties.SetTexture("_MainTex", sprite.texture);
            properties.SetColor("_Color", target.color);
            curvedRenderer.SetPropertyBlock(properties);
            curvedRenderer.enabled = true;
            target.forceRenderingOff = true;
        }

        // 회전할 때만 원본 프레임을 띠 모양 메시로 표시하고 풀에서 재사용합니다.
        private void CreateMesh()
        {
            GameObject child = new GameObject("CurvedProjectile") { layer = gameObject.layer };
            child.transform.SetParent(transform, false);
            mesh = new Mesh { name = "FollowerProjectile" };
            mesh.MarkDynamic();
            child.AddComponent<MeshFilter>().sharedMesh = mesh;
            curvedRenderer = child.AddComponent<MeshRenderer>();
            curvedRenderer.sharedMaterial = target.sharedMaterial;
            properties = new MaterialPropertyBlock();
            vertices = new Vector3[VertexCount];
            uvs = new Vector2[VertexCount];
            tangents = new Vector4[VertexCount];
            Color32[] colors = new Color32[VertexCount];
            for (int i = 0; i < colors.Length; i++) colors[i] = Color.white;
            int[] triangles = new int[(Sections + 1) * 6];
            for (int i = 0; i <= Sections; i++)
            {
                int v = i * 2;
                int t = i * 6;
                triangles[t] = v;
                triangles[t + 1] = v + 2;
                triangles[t + 2] = v + 1;
                triangles[t + 3] = v + 1;
                triangles[t + 4] = v + 2;
                triangles[t + 5] = v + 3;
            }
            mesh.vertices = vertices;
            mesh.colors32 = colors;
            mesh.triangles = triangles;
        }

        private void BendSprite(Sprite sprite, float scale)
        {
            Rect rect = sprite.rect;
            Vector2 pivot = sprite.pivot;
            float unit = 1f / sprite.pixelsPerUnit;
            float bottom = -pivot.y * unit;
            float top = (rect.height - pivot.y) * unit;
            Texture2D texture = sprite.texture;
            Matrix4x4 toLocal = transform.worldToLocalMatrix;
            float z = transform.position.z;
            // 짧은 시트와 긴 시트 모두 머리 중심은 고정하고 뒤쪽으로 갈수록 경로를 따릅니다.
            float headPixels = rect.width <= 32f ? 3f : 6f;
            for (int i = 0; i <= Sections + 1; i++)
            {
                float pixels = i == 0 ? pivot.x - rect.width : pivot.x * (i - 1) / Sections;
                Vector2 center = Vector2.left * (pixels * unit);
                Vector2 up = Vector2.up;
                if (pixels > headPixels)
                {
                    Vector2 position = path.Sample(pixels * unit * scale, out Vector2 direction);
                    float blend = Mathf.SmoothStep(0f, 1f, (pixels - headPixels) / headPixels);
                    center = Vector2.Lerp(center, toLocal.MultiplyPoint3x4(new Vector3(position.x, position.y, z)), blend);
                    Vector2 normal = toLocal.MultiplyVector(Vector2.Perpendicular(direction));
                    up = Vector2.Lerp(up, normal.normalized, blend).normalized;
                }
                int v = i * 2;
                vertices[v] = center + up * bottom;
                vertices[v + 1] = center + up * top;
                tangents[v] = tangents[v + 1] = new Vector4(up.y, -up.x, 0f, -1f);
                float u = (rect.x + pivot.x - pixels) / texture.width;
                uvs[v] = new Vector2(u, rect.yMin / texture.height);
                uvs[v + 1] = new Vector2(u, rect.yMax / texture.height);
            }
            mesh.vertices = vertices;
            mesh.uv = uvs;
            mesh.tangents = tangents;
            mesh.RecalculateBounds();
        }

        private void RestoreSprite()
        {
            if (curvedRenderer == null) return;
            curvedRenderer.enabled = false;
            target.forceRenderingOff = false;
        }

        private void OnDisable()
        {
            RestoreSprite();
        }

        private void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
        }
    }
}
