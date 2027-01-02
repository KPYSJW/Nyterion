using System.Collections.Generic;
using Nytherion.Core.Managers;
using UnityEngine;
using UnityEngine.SceneManagement;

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

    /// <summary>투사체가 남긴 도트/스프라이트 꼬리 조각을 월드에서 풀링·재생하고 지웁니다.</summary>
    public sealed class PixelTrailPieces : MonoBehaviour
    {
        private const int DefaultCapacity = 96;
        private const int SharedSpriteCapacity = 192;
        private const float Pixel = 1f / 32f;

        private static readonly HashSet<PixelTrailPieces> ActiveHosts = new HashSet<PixelTrailPieces>();
        private static PixelTrailPieces sharedSpriteHost;
        private static Sprite square;

        private struct Piece
        {
            public SpriteRenderer Renderer;
            public Vector3 Position;
            public Vector3 Velocity;
            public Color32[] Colors;
            public Sprite[] Frames;
            public float Age;
            public float Lifetime;
            public float Gravity;
            public float Scale;
            public float RotationDegrees;
            public int Size;
            public bool IsSpritePiece;
        }

        private Piece[] pieces = new Piece[DefaultCapacity];
        private int nextIndex;

        public int ActiveCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < pieces.Length; i++)
                {
                    if (pieces[i].Renderer != null && pieces[i].Renderer.enabled) count++;
                }
                return count;
            }
        }

        public int Capacity => pieces.Length;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            ActiveHosts.Clear();
            sharedSpriteHost = null;
        }

        public static PixelTrailPieces Create(int capacity = DefaultCapacity, string hostName = "PixelTrail")
        {
            var host = new GameObject(hostName).AddComponent<PixelTrailPieces>();
            host.EnsureCapacity(capacity);
            return host;
        }

        public static PixelTrailPieces GetSharedSpriteHost(Scene targetScene = default)
        {
            if (sharedSpriteHost == null || (targetScene.IsValid() && sharedSpriteHost.gameObject.scene != targetScene))
            {
                sharedSpriteHost = Create(SharedSpriteCapacity, "SpriteTrailPiecesPool");
                if (targetScene.IsValid() && sharedSpriteHost.gameObject.scene != targetScene)
                {
                    SceneManager.MoveGameObjectToScene(sharedSpriteHost.gameObject, targetScene);
                }
            }
            return sharedSpriteHost;
        }

        public static void ClearAllActive()
        {
            foreach (PixelTrailPieces host in ActiveHosts)
            {
                if (host != null) host.Clear();
            }
        }

        private void EnsureCapacity(int capacity)
        {
            int target = Mathf.Max(1, capacity);
            if (pieces.Length != target)
            {
                pieces = new Piece[target];
                nextIndex = 0;
            }
        }

        private void OnEnable()
        {
            ActiveHosts.Add(this);
            SceneManager.activeSceneChanged += HandleActiveSceneChanged;
            SceneTransitionManager.OnRoomTransitioned += HandleRoomTransitioned;
        }

        private void OnDisable()
        {
            ActiveHosts.Remove(this);
            SceneManager.activeSceneChanged -= HandleActiveSceneChanged;
            SceneTransitionManager.OnRoomTransitioned -= HandleRoomTransitioned;
        }

        private void OnDestroy()
        {
            ActiveHosts.Remove(this);
            if (sharedSpriteHost == this) sharedSpriteHost = null;
        }

        private void HandleActiveSceneChanged(Scene previous, Scene next) => Clear();
        private void HandleRoomTransitioned() => Clear();

        public void Clear()
        {
            for (int i = 0; i < pieces.Length; i++)
            {
                if (pieces[i].Renderer != null)
                {
                    pieces[i].Renderer.enabled = false;
                }
            }
        }

        public void Add(Vector3 position, Vector3 velocity, int size, float lifetime, Color32[] colors, SpriteRenderer source)
        {
            // 가득 차면 가장 오래된 조각부터 다시 씁니다.
            ref Piece piece = ref pieces[nextIndex];
            nextIndex = (nextIndex + 1) % pieces.Length;
            EnsurePieceRenderer(ref piece);

            piece.IsSpritePiece = false;
            piece.Frames = null;
            piece.Position = position;
            piece.Velocity = velocity;
            piece.Size = size;
            piece.Gravity = 0f;
            piece.Scale = 1f;
            piece.RotationDegrees = 0f;
            piece.Lifetime = Mathf.Max(0.01f, lifetime);
            piece.Colors = colors;
            piece.Age = 0f;
            piece.Renderer.sprite = GetSquare();
            piece.Renderer.sharedMaterial = source.sharedMaterial;
            piece.Renderer.sortingLayerID = source.sortingLayerID;
            piece.Renderer.sortingOrder = source.sortingOrder - 1;
            piece.Renderer.transform.rotation = Quaternion.identity;
            piece.Renderer.enabled = true;
            Draw(ref piece);
        }

        public void AddSprite(
            Vector3 position,
            Vector3 velocity,
            float gravity,
            float scale,
            float rotationDegrees,
            float lifetime,
            Sprite[] frames,
            SpriteRenderer source)
        {
            if (frames == null || frames.Length == 0 || source == null) return;

            ref Piece piece = ref pieces[nextIndex];
            nextIndex = (nextIndex + 1) % pieces.Length;
            EnsurePieceRenderer(ref piece);

            piece.IsSpritePiece = true;
            piece.Frames = frames;
            piece.Colors = null;
            piece.Position = position;
            piece.Velocity = velocity;
            piece.Gravity = gravity;
            piece.Scale = scale;
            piece.RotationDegrees = rotationDegrees;
            piece.Size = 1;
            piece.Lifetime = Mathf.Max(0.01f, lifetime);
            piece.Age = 0f;
            piece.Renderer.sharedMaterial = source.sharedMaterial;
            piece.Renderer.sortingLayerID = source.sortingLayerID;
            piece.Renderer.sortingOrder = source.sortingOrder - 1;
            piece.Renderer.color = Color.white;
            piece.Renderer.enabled = true;
            Draw(ref piece);
        }

        private void EnsurePieceRenderer(ref Piece piece)
        {
            if (piece.Renderer != null) return;
            var child = new GameObject("Piece");
            child.transform.SetParent(transform, false);
            piece.Renderer = child.AddComponent<SpriteRenderer>();
        }

        private void Update() => Tick(Time.deltaTime);

        public void Tick(float deltaTime)
        {
            if (deltaTime <= 0f) return;
            for (int i = 0; i < pieces.Length; i++)
            {
                ref Piece piece = ref pieces[i];
                if (piece.Renderer == null || !piece.Renderer.enabled) continue;
                piece.Age += deltaTime;
                if (piece.Age >= piece.Lifetime)
                {
                    piece.Renderer.enabled = false;
                    continue;
                }

                if (piece.IsSpritePiece)
                {
                    piece.Position += piece.Velocity * deltaTime + new Vector3(0f, -0.5f * piece.Gravity * deltaTime * deltaTime, 0f);
                    piece.Velocity.y -= piece.Gravity * deltaTime;
                }
                else
                {
                    piece.Position += piece.Velocity * deltaTime;
                    piece.Velocity *= Mathf.Exp(-6f * deltaTime);
                }
                Draw(ref piece);
            }
        }

        private static void Draw(ref Piece piece)
        {
            float t = Mathf.Clamp01(piece.Age / piece.Lifetime);
            Transform target = piece.Renderer.transform;

            if (piece.IsSpritePiece)
            {
                int frameIndex = Mathf.Min(piece.Frames.Length - 1, Mathf.FloorToInt(t * piece.Frames.Length));
                piece.Renderer.sprite = piece.Frames[frameIndex];
                piece.Renderer.color = Color.white;
                target.position = piece.Position;
                target.rotation = Quaternion.Euler(0f, 0f, piece.RotationDegrees);
                target.localScale = Vector3.one * piece.Scale;
                return;
            }

            // 투명해지지 않고 한 도트씩 작아지며, 위치도 도트 칸에 맞춥니다.
            int size = Mathf.Max(1, Mathf.CeilToInt(piece.Size * (1f - t)));
            int color = Mathf.Min(piece.Colors.Length - 1, (int)(t * piece.Colors.Length));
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
