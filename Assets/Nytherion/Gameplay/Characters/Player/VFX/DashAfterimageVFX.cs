using System.Collections.Generic;
using Nytherion.GamePlay.Combat;
using UnityEngine;

namespace Nytherion.GamePlay.Characters.Player
{
    /// <summary>
    /// 첨부 스프라이트 시트로 대쉬를 재생하며, Inspector에서 기존 흰색 잔상으로 전환할 수 있습니다.
    /// </summary>
    public class DashAfterimageVFX : MonoBehaviour
    {
        private const float SpawnInterval = 0.045f;
        private const float Lifetime = 0.22f;
        private const float InitialAlpha = 0.7f;
        private const int SortingOrderOffset = -1;

        [SerializeField] private SpriteRenderer sourceRenderer;
        [SerializeField] private Material afterimageMaterial;
        [Header("대쉬 시트 미리 적용")]
        [Tooltip("해제하면 기존 흰색 잔상으로 재생합니다.")]
        [SerializeField] private bool useSpriteSheet = true;
        [SerializeField] private Sprite[] dashFrames;
        [SerializeField] private Sprite[] dashUpFrames;
        [SerializeField] private Sprite[] dashDownFrames;
        [SerializeField] private Material spriteSheetMaterial;
        [Tooltip("이펙트 재생 속도입니다. 0.5는 기존의 절반 속도이며 대쉬 이동에는 영향을 주지 않습니다.")]
        [SerializeField, Range(0.1f, 2f)] private float sheetPlaybackSpeed = 0.5f;

        [Header("상자 캐릭터용 대쉬 시트")]
        [Tooltip("PlayerEightDirectionSprite의 상자 캐릭터가 켜져 있을 때 위의 시트 대신 사용합니다.")]
        [SerializeField] private Sprite[] boxDashFrames;
        [SerializeField] private Sprite[] boxDashUpFrames;
        [SerializeField] private Sprite[] boxDashDownFrames;
        [Tooltip("6방향일 때 위 대쉬에 사용합니다.")]
        [SerializeField] private Sprite[] boxDashUpDiagonalFrames;
        [Tooltip("6방향일 때 아래 대쉬에 사용합니다.")]
        [SerializeField] private Sprite[] boxDashDownDiagonalFrames;

        private SpriteRenderer sheetRenderer;
        private Sprite[] activeSheetFrames;
        private Vector3 sheetPosition;
        private Quaternion sheetRotation;
        private Vector3 sheetScale;
        private float sheetElapsed;
        private float sheetFrameDuration;
        private bool sheetPlaying;

        private readonly List<AfterimageInstance> activeAfterimages = new List<AfterimageInstance>();
        private readonly Stack<AfterimageInstance> inactiveAfterimages = new Stack<AfterimageInstance>();

        private Transform afterimageRoot;
        private bool ownsRuntimeMaterial;
        private bool isPlaying;
        private float nextSpawnTime;

        public void Play(Vector2 direction, float distance, float duration)
        {
            isPlaying = false;
            if (TryGetActiveRideDrone(out RideDroneWeapon rideDrone))
            {
                sheetPlaying = false;
                if (sheetRenderer != null) sheetRenderer.gameObject.SetActive(false);
                rideDrone.PlayMountedDashEffect(direction, distance, duration);
                return;
            }

            if (!TryCacheSourceRenderer()) return;
            if (useSpriteSheet && dashFrames != null && dashFrames.Length > 0 && spriteSheetMaterial != null)
            {
                PlaySpriteSheet(direction, distance, duration);
                return;
            }

            if (!TryCacheMaterial())
            {
                return;
            }

            EnsureAfterimageRoot();
            isPlaying = true;
            nextSpawnTime = 0f;
        }

        public void Stop()
        {
            isPlaying = false;
            if (TryGetActiveRideDrone(out RideDroneWeapon rideDrone))
            {
                rideDrone.StopMountedDashSpawning();
            }
        }

        private bool TryGetActiveRideDrone(out RideDroneWeapon rideDrone)
        {
            rideDrone = null;
            if (TryGetComponent(out PlayerCombat combat) &&
                combat.currentWeapon is RideDroneWeapon drone &&
                drone != null && drone.isActiveAndEnabled)
            {
                rideDrone = drone;
                return true;
            }
            return false;
        }

        private void Update()
        {
            UpdateSpriteSheet();
            UpdateActiveAfterimages();

            if (!isPlaying || sourceRenderer == null || sourceRenderer.sprite == null)
            {
                return;
            }

            if (Time.time < nextSpawnTime)
            {
                return;
            }

            SpawnAfterimage();
            nextSpawnTime = Time.time + SpawnInterval;
        }

        private void LateUpdate()
        {
            if (sheetPlaying) ApplySheetPose();
            for (int i = 0; i < activeAfterimages.Count; i++)
            {
                AfterimageInstance afterimage = activeAfterimages[i];
                afterimage.root.transform.SetPositionAndRotation(afterimage.worldPosition, afterimage.worldRotation);
            }
        }

        private void PlaySpriteSheet(Vector2 direction, float distance, float duration)
        {
            EnsureAfterimageRoot();
            if (sheetRenderer == null)
            {
                GameObject root = new GameObject("Dash Sprite Sheet");
                root.transform.SetParent(afterimageRoot, false);
                sheetRenderer = root.AddComponent<SpriteRenderer>();
                sheetRenderer.sharedMaterial = spriteSheetMaterial;
            }

            // 4열×2행의 8프레임을 재생 속도에 맞춰 한 번 재생합니다.
            // 수직 이동 비중이 크면 상/하 전용 시트를, 수평 이동 비중이 크면 좌/우 시트를 사용합니다.
            Vector2 dashDirection = direction.sqrMagnitude > 0.0001f
                ? direction.normalized
                : (sourceRenderer.flipX ? Vector2.left : Vector2.right);
            float angleDeg = Mathf.Atan2(dashDirection.y, dashDirection.x) * Mathf.Rad2Deg;
            float thicknessScale = Mathf.Max(0.01f, sourceRenderer.bounds.size.y) * 32f / 34f;
            float travelScale = Mathf.Max(0.01f, distance) * 32f / 82f;

            bool useBoxSheets = TryGetComponent(out PlayerEightDirectionSprite eightDirectionSprite) &&
                eightDirectionSprite.IsActive && boxDashFrames != null && boxDashFrames.Length > 0;
            Sprite[] sideFrames = useBoxSheets ? boxDashFrames : dashFrames;
            Sprite[] upFrames = useBoxSheets ? boxDashUpFrames : dashUpFrames;
            Sprite[] downFrames = useBoxSheets ? boxDashDownFrames : dashDownFrames;
            if (useBoxSheets && eightDirectionSprite.UsesSixDirections)
            {
                if (boxDashUpDiagonalFrames != null && boxDashUpDiagonalFrames.Length > 0)
                    upFrames = boxDashUpDiagonalFrames;
                if (boxDashDownDiagonalFrames != null && boxDashDownDiagonalFrames.Length > 0)
                    downFrames = boxDashDownDiagonalFrames;
            }

            bool isVertical = Mathf.Abs(dashDirection.y) > Mathf.Abs(dashDirection.x);
            bool useUpSheet = isVertical && dashDirection.y > 0f && upFrames != null && upFrames.Length > 0;
            bool useDownSheet = isVertical && dashDirection.y < 0f && downFrames != null && downFrames.Length > 0;

            sheetPosition = sourceRenderer.bounds.center;

            if (useUpSheet)
            {
                activeSheetFrames = upFrames;
                sheetRotation = Quaternion.Euler(0f, 0f, angleDeg - 90f);
                sheetScale = new Vector3(thicknessScale, travelScale, 1f);
                sheetRenderer.flipX = sourceRenderer.flipX;
                sheetRenderer.flipY = false;
            }
            else if (useDownSheet)
            {
                activeSheetFrames = downFrames;
                sheetRotation = Quaternion.Euler(0f, 0f, angleDeg + 90f);
                sheetScale = new Vector3(thicknessScale, travelScale, 1f);
                sheetRenderer.flipX = sourceRenderer.flipX;
                sheetRenderer.flipY = false;
            }
            else
            {
                // 왼쪽 진행 시 180도 회전으로 캐릭터 윤곽이 상하 반전되므로 flipY로 보정합니다.
                activeSheetFrames = sideFrames;
                sheetRotation = Quaternion.Euler(0f, 0f, angleDeg);
                sheetScale = new Vector3(travelScale, thicknessScale, 1f);
                sheetRenderer.flipX = false;
                sheetRenderer.flipY = Mathf.Abs(dashDirection.x) > 0.001f
                    ? dashDirection.x < 0f
                    : sourceRenderer.flipX;
            }

            sheetFrameDuration = Mathf.Max(0.01f,
                duration / activeSheetFrames.Length / Mathf.Max(0.1f, sheetPlaybackSpeed));
            sheetElapsed = 0f;
            sheetPlaying = true;
            sheetRenderer.sortingLayerID = sourceRenderer.sortingLayerID;
            sheetRenderer.sortingOrder = sourceRenderer.sortingOrder + 1;
            sheetRenderer.sprite = activeSheetFrames[0];
            sheetRenderer.gameObject.SetActive(true);
            ApplySheetPose();
        }

        private void UpdateSpriteSheet()
        {
            if (!sheetPlaying || activeSheetFrames == null || activeSheetFrames.Length == 0) return;
            sheetElapsed += Time.deltaTime;
            int frame = Mathf.FloorToInt(sheetElapsed / sheetFrameDuration);
            if (frame >= activeSheetFrames.Length)
            {
                sheetPlaying = false;
                sheetRenderer.gameObject.SetActive(false);
                return;
            }
            sheetRenderer.sprite = activeSheetFrames[frame];
        }

        private void ApplySheetPose()
        {
            Transform effect = sheetRenderer.transform;
            effect.SetPositionAndRotation(sheetPosition, sheetRotation);
            Vector3 parentScale = effect.parent.lossyScale;
            effect.localScale = new Vector3(
                sheetScale.x / Mathf.Max(0.0001f, Mathf.Abs(parentScale.x)),
                sheetScale.y / Mathf.Max(0.0001f, Mathf.Abs(parentScale.y)), 1f);
        }

        private void OnDisable()
        {
            isPlaying = false;
            sheetPlaying = false;
            if (sheetRenderer != null) sheetRenderer.gameObject.SetActive(false);
            foreach (AfterimageInstance afterimage in activeAfterimages)
            {
                afterimage.root.SetActive(false);
                inactiveAfterimages.Push(afterimage);
            }
            activeAfterimages.Clear();
        }

        private bool TryCacheSourceRenderer()
        {
            if (sourceRenderer != null)
            {
                return true;
            }

            sourceRenderer = GetComponent<SpriteRenderer>();
            if (sourceRenderer == null)
            {
                sourceRenderer = GetComponentInChildren<SpriteRenderer>();
            }

            if (sourceRenderer == null)
            {
                Debug.LogWarning("[DashAfterimageVFX] 플레이어 SpriteRenderer를 찾을 수 없습니다.", this);
                return false;
            }

            return true;
        }

        private bool TryCacheMaterial()
        {
            if (afterimageMaterial != null)
            {
                return true;
            }

            Shader shader = Shader.Find("Nytherion/2D/Dash Afterimage");
            if (shader == null)
            {
                Debug.LogWarning("[DashAfterimageVFX] Dash Afterimage 셰이더를 찾을 수 없습니다.", this);
                return false;
            }

            afterimageMaterial = new Material(shader);
            ownsRuntimeMaterial = true;
            return true;
        }

        private void EnsureAfterimageRoot()
        {
            if (afterimageRoot != null)
            {
                return;
            }

            GameObject root = new GameObject("Dash Afterimages");
            afterimageRoot = root.transform;
            afterimageRoot.SetParent(transform, false);
        }

        private void SpawnAfterimage()
        {
            AfterimageInstance afterimage = inactiveAfterimages.Count > 0
                ? inactiveAfterimages.Pop()
                : CreateAfterimage();

            int sortingOrder = sourceRenderer.sortingOrder + SortingOrderOffset;
            Transform afterimageTransform = afterimage.root.transform;
            afterimage.worldPosition = sourceRenderer.transform.position;
            afterimage.worldRotation = sourceRenderer.transform.rotation;
            afterimageTransform.SetPositionAndRotation(afterimage.worldPosition, afterimage.worldRotation);
            afterimageTransform.localScale = sourceRenderer.transform.localScale;

            afterimage.renderer.sprite = sourceRenderer.sprite;
            afterimage.renderer.flipX = sourceRenderer.flipX;
            afterimage.renderer.flipY = sourceRenderer.flipY;
            afterimage.renderer.sortingLayerID = sourceRenderer.sortingLayerID;
            afterimage.renderer.sortingOrder = sortingOrder;
            afterimage.renderer.color = new Color(1f, 1f, 1f, InitialAlpha);
            afterimage.elapsed = 0f;
            afterimage.root.SetActive(true);

            activeAfterimages.Add(afterimage);
        }

        private AfterimageInstance CreateAfterimage()
        {
            GameObject root = new GameObject("Dash Afterimage");
            root.transform.SetParent(afterimageRoot, false);

            SpriteRenderer renderer = root.AddComponent<SpriteRenderer>();
            renderer.sharedMaterial = afterimageMaterial;

            root.SetActive(false);
            return new AfterimageInstance(root, renderer);
        }

        private void UpdateActiveAfterimages()
        {
            for (int i = activeAfterimages.Count - 1; i >= 0; i--)
            {
                AfterimageInstance afterimage = activeAfterimages[i];
                afterimage.elapsed += Time.deltaTime;

                float progress = afterimage.elapsed / Lifetime;
                if (progress >= 1f)
                {
                    afterimage.root.SetActive(false);
                    activeAfterimages.RemoveAt(i);
                    inactiveAfterimages.Push(afterimage);
                    continue;
                }

                Color color = afterimage.renderer.color;
                color.a = Mathf.Lerp(InitialAlpha, 0f, progress);
                afterimage.renderer.color = color;
            }
        }

        private void OnDestroy()
        {
            foreach (AfterimageInstance afterimage in activeAfterimages)
            {
                Destroy(afterimage.root);
            }

            foreach (AfterimageInstance afterimage in inactiveAfterimages)
            {
                Destroy(afterimage.root);
            }

            if (afterimageRoot != null)
            {
                Destroy(afterimageRoot.gameObject);
            }

            if (ownsRuntimeMaterial && afterimageMaterial != null)
            {
                Destroy(afterimageMaterial);
            }
        }

        private class AfterimageInstance
        {
            public readonly GameObject root;
            public readonly SpriteRenderer renderer;
            public Vector3 worldPosition;
            public Quaternion worldRotation;
            public float elapsed;

            public AfterimageInstance(GameObject root, SpriteRenderer renderer)
            {
                this.root = root;
                this.renderer = renderer;
            }
        }
    }
}
