using System;
using Nytherion.Core.Enums;
using Nytherion.GamePlay.Characters.Player;
using UnityEngine;

namespace Nytherion.GamePlay.Combat.Weapons
{
    [Serializable]
    public struct FrostStreamBackpackTierVisual
    {
        public Rarity rarity;
        public Sprite backTankSprite;
        public Sprite sideTankSprite;
        public Sprite hoseSprite;
    }

    /// <summary>냉기 방사기를 장착한 플레이어의 등에 냉각통, 멜빵, 연결 관을 표시합니다.</summary>
    [DefaultExecutionOrder(1100)]
    public sealed class FrostStreamBackpack : MonoBehaviour
    {
        private const float VisualScale = 0.6f;
        private const int HoseSegments = 18;
        private const float HoseWidth = 0.075f;
        private const float HoseTileLength = 0.1125f;
        private const float AimSignDeadZone = 0.02f;

        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private static readonly Vector2 RightTankOffset = new Vector2(-0.38f, -0.04f);
        private static readonly Vector2 RightDownTankOffset = new Vector2(-0.28f, 0.02f);
        private static readonly Vector2 DownTankOffset = new Vector2(0f, 0.15f);
        private static readonly Vector2 RightUpTankOffset = new Vector2(-0.05f, -0.03f);
        private static readonly Vector2 UpTankOffset = new Vector2(0f, -0.03f);
        private static readonly Vector3 GunRearLocalPoint = new Vector3(-17f / 32f, 1f / 32f, 0f);

        [Header("등급별 등짐 그림")]
        [SerializeField] private FrostStreamBackpackTierVisual[] tierVisuals;
        [SerializeField] private bool showStraps = false;
        [SerializeField] private Sprite frontStrapSprite;
        [SerializeField] private Sprite sideStrapSprite;

        private FrostStreamWeapon weapon;
        private PlayerCombat playerCombat;
        private PlayerEightDirectionSprite eightDirectionSprite;
        private SpriteRenderer bodyRenderer;

        private GameObject visualRoot;
        private SpriteRenderer tankRenderer;
        private SpriteRenderer strapRenderer;
        private MeshRenderer hoseRenderer;
        private Mesh hoseMesh;
        private Material hoseMaterial;
        private MaterialPropertyBlock hoseProperties;

        private readonly Vector2[] curvePoints = new Vector2[HoseSegments + 1];
        private readonly Vector3[] hoseVertices = new Vector3[(HoseSegments + 1) * 2];
        private readonly Vector2[] hoseUvs = new Vector2[(HoseSegments + 1) * 2];

        private Rarity appliedRarity = (Rarity)(-1);
        private Sprite currentBackTankSprite;
        private Sprite currentSideTankSprite;
        private Sprite currentHoseSprite;
        private float lastAimSign = 1f;

        public bool HasVisualRoot => visualRoot != null;
        public bool IsVisualActive => visualRoot != null && visualRoot.activeSelf;
        public SpriteRenderer TankRenderer => tankRenderer;
        public SpriteRenderer StrapRenderer => strapRenderer;
        public MeshRenderer HoseRenderer => hoseRenderer;

        private void Awake()
        {
            weapon = GetComponent<FrostStreamWeapon>();
        }

        private void OnEnable()
        {
            ResolvePlayerReferences();
            if (visualRoot != null) visualRoot.SetActive(false);
        }

        private void OnTransformParentChanged()
        {
            DestroyVisuals();
            playerCombat = null;
            eightDirectionSprite = null;
            bodyRenderer = null;
            ResolvePlayerReferences();
        }

        public void NotifyWeaponDataChanged()
        {
            appliedRarity = (Rarity)(-1);
            ApplyRarityVisualsIfNeeded();
        }

        private void LateUpdate()
        {
            SyncVisuals();
        }

        /// <summary>현재 플레이어 방향, 등급, 무기 위치에 맞춰 등짐과 관을 즉시 갱신합니다.</summary>
        public void SyncVisuals()
        {
            if (weapon == null) weapon = GetComponent<FrostStreamWeapon>();
            if (!isActiveAndEnabled || !gameObject.activeInHierarchy)
            {
                HideVisuals();
                return;
            }

            if (playerCombat == null || eightDirectionSprite == null || bodyRenderer == null)
            {
                ResolvePlayerReferences();
            }

            // 플레이어가 장착하지 않은 무기(바닥/적/인벤토리 미리보기/분신 등)에는 등짐을 만들지 않습니다.
            if (!IsEquippedOnPlayer())
            {
                DestroyVisuals();
                return;
            }

            if (!ShouldShowBackpack())
            {
                HideVisuals();
                return;
            }

            if (!EnsureVisuals())
            {
                HideVisuals();
                return;
            }

            ApplyRarityVisualsIfNeeded();

            if (!visualRoot.activeSelf) visualRoot.SetActive(true);

            // 부모(Player)의 스케일이 1이 아니어도 월드 크기가 정확히 유지되도록 로컬 스케일을 보정합니다.
            Vector3 parentScale = visualRoot.transform.parent != null ? visualRoot.transform.parent.lossyScale : Vector3.one;
            float invScaleX = Mathf.Abs(parentScale.x) > 0.0001f ? 1f / parentScale.x : 1f;
            float invScaleY = Mathf.Abs(parentScale.y) > 0.0001f ? 1f / parentScale.y : 1f;
            visualRoot.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            visualRoot.transform.localScale = new Vector3(invScaleX, invScaleY, 1f);

            Vector3 bodyBoundsCenter = bodyRenderer.bounds.center;
            Vector2 bodyCenter = new Vector2(bodyBoundsCenter.x, bodyBoundsCenter.y);
            float z = bodyRenderer.transform.position.z;
            int bodyOrder = bodyRenderer.sortingOrder;
            int bodyLayer = bodyRenderer.sortingLayerID;
            float alpha = bodyRenderer.color.a;
            Color tint = new Color(1f, 1f, 1f, alpha);

            int dirIndex = eightDirectionSprite.DirectionIndex;
            bool isLeft = dirIndex >= 5;
            bool isUp = dirIndex >= 3 && dirIndex <= 5;
            bool isSide = dirIndex == 2 || dirIndex == 6;

            Vector2 tankOffset = GetTankOffset(dirIndex);
            Vector2 tankCenter = bodyCenter + tankOffset;

            // 냉각통
            tankRenderer.sprite = isSide ? currentSideTankSprite : currentBackTankSprite;
            tankRenderer.flipX = isLeft;
            tankRenderer.color = tint;
            tankRenderer.sortingLayerID = bodyLayer;
            tankRenderer.sortingOrder = isUp ? bodyOrder + 1 : bodyOrder - 1;
            tankRenderer.enabled = tankRenderer.sprite != null;
            tankRenderer.transform.position = new Vector3(tankCenter.x, tankCenter.y, z);
            tankRenderer.transform.rotation = Quaternion.identity;
            tankRenderer.transform.localScale = new Vector3(VisualScale, VisualScale, 1f);

            // 멜빵
            Sprite strapSprite = !showStraps || isUp ? null : (isSide ? sideStrapSprite : frontStrapSprite);
            strapRenderer.sprite = strapSprite;
            strapRenderer.flipX = isLeft;
            strapRenderer.color = tint;
            strapRenderer.sortingLayerID = bodyLayer;
            strapRenderer.sortingOrder = bodyOrder + 1;
            strapRenderer.enabled = strapSprite != null;
            strapRenderer.transform.position = new Vector3(bodyCenter.x, bodyCenter.y, z);
            strapRenderer.transform.rotation = Quaternion.identity;
            strapRenderer.transform.localScale = new Vector3(VisualScale, VisualScale, 1f);

            // 연결 관 (아래 방향에서는 숨김)
            bool showHose = dirIndex != 0 && currentHoseSprite != null && currentHoseSprite.texture != null;
            hoseRenderer.enabled = showHose;
            if (showHose)
            {
                Vector2 p0;
                Vector2 ctl;
                Vector2 p1;
                if (isUp)
                {
                    Vector2 aim = weapon != null && weapon.firePoint != null
                        ? (Vector2)weapon.firePoint.TransformVector(Vector3.right)
                        : (Vector2)transform.right;
                    if (Mathf.Abs(aim.x) > AimSignDeadZone)
                    {
                        lastAimSign = aim.x >= 0f ? 1f : -1f;
                    }
                    float m = lastAimSign;
                    p0 = bodyCenter + new Vector2(0.1875f * m, -0.1625f);
                    ctl = bodyCenter + new Vector2(0.55f * m, -0.1875f);
                    p1 = bodyCenter + new Vector2(0.0875f * m, -0.025f);
                }
                else
                {
                    float m = isLeft ? -1f : 1f;
                    p0 = tankCenter + new Vector2(-0.056f * m, -0.165f);
                    Vector3 gunRear = transform.TransformPoint(GunRearLocalPoint);
                    p1 = new Vector2(gunRear.x, gunRear.y);
                    ctl = new Vector2((p0.x + p1.x) * 0.5f - 0.0375f * m, Mathf.Min(p0.y, p1.y) - 0.2125f);
                }

                UpdateHoseMesh(p0, ctl, p1, z);
                hoseProperties.SetTexture(MainTexId, currentHoseSprite.texture);
                hoseProperties.SetColor(ColorId, tint);
                hoseRenderer.SetPropertyBlock(hoseProperties);
                hoseRenderer.sortingLayerID = bodyLayer;
                hoseRenderer.sortingOrder = isUp ? bodyOrder - 2 : bodyOrder + 2;
            }
        }

        private void ResolvePlayerReferences()
        {
            if (weapon == null) weapon = GetComponent<FrostStreamWeapon>();
            playerCombat = GetComponentInParent<PlayerCombat>();
            if (playerCombat == null)
            {
                eightDirectionSprite = null;
                bodyRenderer = null;
                return;
            }

            eightDirectionSprite = playerCombat.GetComponent<PlayerEightDirectionSprite>();
            bodyRenderer = eightDirectionSprite != null
                ? eightDirectionSprite.GetComponent<SpriteRenderer>()
                : playerCombat.GetComponent<SpriteRenderer>();
        }

        private bool IsEquippedOnPlayer()
        {
            if (playerCombat == null || eightDirectionSprite == null || bodyRenderer == null) return false;
            if (weapon != null && weapon.IsCloneWeapon) return false;
            if (playerCombat.currentWeapon != null && playerCombat.currentWeapon != weapon) return false;
            return true;
        }

        private bool ShouldShowBackpack()
        {
            if (bodyRenderer == null || !bodyRenderer.enabled || !bodyRenderer.gameObject.activeInHierarchy) return false;
            if (bodyRenderer.sprite == null || bodyRenderer.color.a <= 0.001f) return false;
            if (eightDirectionSprite == null || !eightDirectionSprite.IsActive || eightDirectionSprite.IsMountPoseActive) return false;
            return true;
        }

        private bool EnsureVisuals()
        {
            if (visualRoot != null && tankRenderer != null && strapRenderer != null && hoseRenderer != null && hoseMesh != null)
            {
                return true;
            }

            Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (shader == null || !shader.isSupported) shader = Shader.Find("Sprites/Default");
            if (shader == null || !shader.isSupported) return false;

            // PlayerCombat.UpdateWeaponSortingOrder가 무기 자식의 순서를 덮어쓰지 않도록
            // 무기 자식이 아닌 플레이어 몸 오브젝트 아래에 배치해 SortingGroup 안의 상대 순서를 유지합니다.
            visualRoot = new GameObject("FrostStream 등짐");
            visualRoot.transform.SetParent(bodyRenderer.transform, false);

            Material spriteMaterial = bodyRenderer.sharedMaterial;

            GameObject tankObj = new GameObject("냉각통");
            tankObj.transform.SetParent(visualRoot.transform, false);
            tankRenderer = tankObj.AddComponent<SpriteRenderer>();
            if (spriteMaterial != null) tankRenderer.sharedMaterial = spriteMaterial;

            GameObject strapObj = new GameObject("멜빵");
            strapObj.transform.SetParent(visualRoot.transform, false);
            strapRenderer = strapObj.AddComponent<SpriteRenderer>();
            if (spriteMaterial != null) strapRenderer.sharedMaterial = spriteMaterial;

            GameObject hoseObj = new GameObject("연결 관");
            hoseObj.transform.SetParent(visualRoot.transform, false);
            hoseMesh = new Mesh { name = "냉기 방사기 연결 관 메시" };
            hoseMesh.MarkDynamic();
            hoseObj.AddComponent<MeshFilter>().sharedMesh = hoseMesh;
            hoseRenderer = hoseObj.AddComponent<MeshRenderer>();
            hoseMaterial = new Material(shader);
            hoseRenderer.sharedMaterial = hoseMaterial;
            hoseRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            hoseRenderer.receiveShadows = false;
            hoseProperties = new MaterialPropertyBlock();

            int[] triangles = new int[HoseSegments * 6];
            Color[] colors = new Color[hoseVertices.Length];
            Vector3[] normals = new Vector3[hoseVertices.Length];
            for (int i = 0; i < hoseVertices.Length; i++)
            {
                colors[i] = Color.white;
                normals[i] = Vector3.back;
            }

            for (int i = 0; i < HoseSegments; i++)
            {
                int v = i * 2;
                int t = i * 6;
                triangles[t] = v;
                triangles[t + 1] = v + 1;
                triangles[t + 2] = v + 2;
                triangles[t + 3] = v + 2;
                triangles[t + 4] = v + 1;
                triangles[t + 5] = v + 3;
            }

            hoseMesh.vertices = hoseVertices;
            hoseMesh.uv = hoseUvs;
            hoseMesh.colors = colors;
            hoseMesh.normals = normals;
            hoseMesh.triangles = triangles;

            appliedRarity = (Rarity)(-1);
            return true;
        }

        private void ApplyRarityVisualsIfNeeded()
        {
            Rarity targetRarity = weapon != null && weapon.weaponData != null
                ? weapon.weaponData.rarity
                : Rarity.Common;
            if (targetRarity == appliedRarity) return;
            appliedRarity = targetRarity;

            currentBackTankSprite = null;
            currentSideTankSprite = null;
            currentHoseSprite = null;

            if (tierVisuals == null || tierVisuals.Length == 0) return;

            int matchedIndex = -1;
            for (int i = 0; i < tierVisuals.Length; i++)
            {
                if (tierVisuals[i].rarity == targetRarity)
                {
                    matchedIndex = i;
                    break;
                }
            }

            if (matchedIndex < 0) matchedIndex = 0;
            FrostStreamBackpackTierVisual visual = tierVisuals[matchedIndex];
            currentBackTankSprite = visual.backTankSprite;
            currentSideTankSprite = visual.sideTankSprite;
            currentHoseSprite = visual.hoseSprite;
        }

        private void UpdateHoseMesh(Vector2 p0, Vector2 ctl, Vector2 p1, float z)
        {
            for (int i = 0; i <= HoseSegments; i++)
            {
                float t = (float)i / HoseSegments;
                float u = 1f - t;
                curvePoints[i] = u * u * p0 + 2f * u * t * ctl + t * t * p1;
            }

            // 전체 구간에서 텍스처 위쪽(v=1, 밝은 줄)이 가능한 한 화면 위로 향하도록 법선 부호를 통일합니다.
            float normalSign = (p1.x - p0.x) >= 0f ? 1f : -1f;
            float halfWidth = HoseWidth * 0.5f;
            float accumulatedLength = 0f;

            for (int i = 0; i <= HoseSegments; i++)
            {
                if (i > 0)
                {
                    accumulatedLength += Vector2.Distance(curvePoints[i - 1], curvePoints[i]);
                }

                Vector2 tangent = i == 0
                    ? curvePoints[1] - curvePoints[0]
                    : (i == HoseSegments
                        ? curvePoints[HoseSegments] - curvePoints[HoseSegments - 1]
                        : curvePoints[i + 1] - curvePoints[i - 1]);

                if (tangent.sqrMagnitude < 0.0000001f) tangent = Vector2.right;
                else tangent.Normalize();

                Vector2 upNormal = new Vector2(-tangent.y, tangent.x) * normalSign;
                Vector2 center = curvePoints[i];
                Vector2 bottom = center - upNormal * halfWidth;
                Vector2 top = center + upNormal * halfWidth;

                int v = i * 2;
                hoseVertices[v] = new Vector3(bottom.x, bottom.y, z);
                hoseVertices[v + 1] = new Vector3(top.x, top.y, z);

                float uCoord = accumulatedLength / HoseTileLength;
                hoseUvs[v] = new Vector2(uCoord, 0f);
                hoseUvs[v + 1] = new Vector2(uCoord, 1f);
            }

            hoseMesh.vertices = hoseVertices;
            hoseMesh.uv = hoseUvs;
            hoseMesh.RecalculateBounds();
        }

        private static Vector2 GetTankOffset(int directionIndex)
        {
            switch (directionIndex)
            {
                case 0: return DownTankOffset;
                case 1: return RightDownTankOffset;
                case 2: return RightTankOffset;
                case 3: return RightUpTankOffset;
                case 4: return UpTankOffset;
                case 5: return new Vector2(-RightUpTankOffset.x, RightUpTankOffset.y);
                case 6: return new Vector2(-RightTankOffset.x, RightTankOffset.y);
                case 7: return new Vector2(-RightDownTankOffset.x, RightDownTankOffset.y);
                default: return RightTankOffset;
            }
        }

        private void HideVisuals()
        {
            if (visualRoot != null && visualRoot.activeSelf)
            {
                visualRoot.SetActive(false);
            }
        }

        private void DestroyVisuals()
        {
            if (visualRoot != null)
            {
                if (Application.isPlaying) Destroy(visualRoot);
                else DestroyImmediate(visualRoot);
                visualRoot = null;
            }

            tankRenderer = null;
            strapRenderer = null;
            hoseRenderer = null;

            if (hoseMesh != null)
            {
                if (Application.isPlaying) Destroy(hoseMesh);
                else DestroyImmediate(hoseMesh);
                hoseMesh = null;
            }

            if (hoseMaterial != null)
            {
                if (Application.isPlaying) Destroy(hoseMaterial);
                else DestroyImmediate(hoseMaterial);
                hoseMaterial = null;
            }

            hoseProperties = null;
            appliedRarity = (Rarity)(-1);
        }

        private void OnDisable()
        {
            HideVisuals();
        }

        private void OnDestroy()
        {
            DestroyVisuals();
        }
    }
}
