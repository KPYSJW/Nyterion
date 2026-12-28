using UnityEngine;

namespace Nytherion.GamePlay.Combat
{
    /// <summary>
    /// 투사체가 지나간 길에 각진 도트 조각을 꼬리처럼 남깁니다.
    /// 조각은 투사체와 따로 움직이므로, 투사체가 풀로 돌아간 뒤에도 끝까지 사라집니다.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class PixelTrail : MonoBehaviour
    {
        [Tooltip("조각이 생긴 뒤 이 순서대로 색이 바뀝니다.")]
        [SerializeField] private Color32[] colors =
        {
            new Color32(101, 104, 104, 255), new Color32(101, 104, 104, 255),
            new Color32(65, 66, 66, 255), new Color32(31, 30, 31, 255)
        };
        [Tooltip("이 거리를 날아갈 때마다 조각을 하나 남깁니다.")]
        [SerializeField, Min(0.02f)] private float spacing = 0.08f;
        [Tooltip("비행 경로에서 좌우로 퍼지는 거리")]
        [SerializeField, Min(0f)] private float spread = 0.36f;
        [Tooltip("투사체 중심보다 뒤에서 조각이 생기는 거리")]
        [SerializeField, Min(0f)] private float backOffset = 0.25f;
        [Tooltip("조각이 남아 있는 최소, 최대 시간(초)")]
        [SerializeField] private Vector2 lifetime = new Vector2(0.18f, 0.38f);
        [Tooltip("가장 큰 조각의 크기(도트)")]
        [SerializeField, Range(1, 6)] private int maxPixels = 5;
        [Tooltip("조각이 진행 방향으로 끌려가는 속도")]
        [SerializeField, Min(0f)] private float drift = 1.6f;

        private const float MaxStep = 3f;

        // 던전 생성 등이 쓰는 UnityEngine.Random의 순서를 건드리지 않습니다.
        private readonly System.Random random = new System.Random();
        private SpriteRenderer source;
        private PixelTrailPieces pieces;
        private Vector3 lastPosition;
        private float travelled;
        private bool hasPosition;

        private void Awake() => source = GetComponent<SpriteRenderer>();

        // 풀에서 꺼낸 첫 프레임에는 이전 위치와 잇지 않습니다.
        private void OnEnable()
        {
            hasPosition = false;
            travelled = 0f;
        }

        private void LateUpdate()
        {
            Vector3 position = transform.position;
            if (!hasPosition)
            {
                lastPosition = position;
                hasPosition = true;
                return;
            }

            Vector3 step = position - lastPosition;
            float distance = step.magnitude;
            if (distance < 0.0001f) return;
            // 순간이동한 구간에는 꼬리를 잇지 않습니다.
            if (distance > MaxStep)
            {
                lastPosition = position;
                travelled = 0f;
                return;
            }
            Vector3 forward = step / distance;
            Vector3 side = new Vector3(-forward.y, forward.x, 0f);
            float next = spacing - travelled;
            for (; next <= distance; next += spacing)
                Emit(lastPosition + forward * (next - backOffset), forward, side);
            travelled = distance - (next - spacing);
            lastPosition = position;
        }

        private void Emit(Vector3 position, Vector3 forward, Vector3 side)
        {
            if (colors == null || colors.Length == 0) return;
            if (pieces == null) pieces = PixelTrailPieces.Create();
            // 가운데에 많이 모이고 바깥으로 갈수록 드물고 작아집니다.
            float offset = Range(-1f, 1f) * Range(0.2f, 1f);
            int size = Mathf.Max(1, Mathf.RoundToInt(maxPixels * (1f - 0.6f * Mathf.Abs(offset)) * Range(0.6f, 1f)));
            Vector3 velocity = forward * (drift * Range(0.3f, 1f)) + side * (offset * drift * 0.5f);
            pieces.Add(position + side * (offset * spread), velocity, size,
                Range(lifetime.x, lifetime.y) * (1f - 0.35f * Mathf.Abs(offset)), colors, source);
        }

        private float Range(float min, float max) => min + (max - min) * (float)random.NextDouble();

        private void OnDestroy()
        {
            if (pieces != null) Destroy(pieces.gameObject);
        }
    }

    /// <summary>PixelTrail이 남긴 조각들을 움직이고 지웁니다.</summary>
    internal sealed class PixelTrailPieces : MonoBehaviour
    {
        private const int Capacity = 96;
        private const float Pixel = 1f / 32f;
        private static Sprite square;

        private struct Piece
        {
            public SpriteRenderer Renderer;
            public Vector3 Position;
            public Vector3 Velocity;
            public Color32[] Colors;
            public float Age;
            public float Lifetime;
            public int Size;
        }

        private readonly Piece[] pieces = new Piece[Capacity];
        private int nextIndex;

        public static PixelTrailPieces Create() =>
            new GameObject("PixelTrail").AddComponent<PixelTrailPieces>();

        public void Add(Vector3 position, Vector3 velocity, int size, float lifetime, Color32[] colors, SpriteRenderer source)
        {
            // 가득 차면 가장 오래된 조각부터 다시 씁니다.
            ref Piece piece = ref pieces[nextIndex];
            nextIndex = (nextIndex + 1) % Capacity;
            if (piece.Renderer == null)
            {
                var child = new GameObject("Piece");
                child.transform.SetParent(transform, false);
                piece.Renderer = child.AddComponent<SpriteRenderer>();
                piece.Renderer.sprite = GetSquare();
            }

            piece.Position = position;
            piece.Velocity = velocity;
            piece.Size = size;
            piece.Lifetime = Mathf.Max(0.01f, lifetime);
            piece.Colors = colors;
            piece.Age = 0f;
            piece.Renderer.sharedMaterial = source.sharedMaterial;
            piece.Renderer.sortingLayerID = source.sortingLayerID;
            piece.Renderer.sortingOrder = source.sortingOrder - 1;
            piece.Renderer.enabled = true;
            Draw(ref piece);
        }

        private void Update()
        {
            for (int i = 0; i < pieces.Length; i++)
            {
                ref Piece piece = ref pieces[i];
                if (piece.Renderer == null || !piece.Renderer.enabled) continue;
                piece.Age += Time.deltaTime;
                if (piece.Age >= piece.Lifetime)
                {
                    piece.Renderer.enabled = false;
                    continue;
                }
                piece.Position += piece.Velocity * Time.deltaTime;
                piece.Velocity *= Mathf.Exp(-6f * Time.deltaTime);
                Draw(ref piece);
            }
        }

        private static void Draw(ref Piece piece)
        {
            float t = piece.Age / piece.Lifetime;
            // 투명해지지 않고 한 도트씩 작아지며, 위치도 도트 칸에 맞춥니다.
            int size = Mathf.Max(1, Mathf.CeilToInt(piece.Size * (1f - t)));
            int color = Mathf.Min(piece.Colors.Length - 1, (int)(t * piece.Colors.Length));
            Transform target = piece.Renderer.transform;
            target.position = new Vector3(
                Mathf.Round(piece.Position.x / Pixel) * Pixel,
                Mathf.Round(piece.Position.y / Pixel) * Pixel, piece.Position.z);
            target.localScale = new Vector3(size, size, 1f);
            piece.Renderer.color = piece.Colors[color];
        }

        private static Sprite GetSquare()
        {
            if (square == null)
            {
                Texture2D white = Texture2D.whiteTexture;
                square = Sprite.Create(white, new Rect(0f, 0f, white.width, white.height),
                    new Vector2(0.5f, 0.5f), white.width / Pixel);
            }
            return square;
        }
    }
}
