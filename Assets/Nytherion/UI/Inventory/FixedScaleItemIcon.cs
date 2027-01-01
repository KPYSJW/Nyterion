using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Nytherion.UI.Inventory
{
    /// <summary>
    /// 투명 여백을 제외한 실제 그림을 지정된 고정 픽셀 배율로 중앙 정렬한다.
    /// 최대 크기를 넘어 비정수 배율로 줄어들 때는 PixelArtSharpBilinear 셰이더를 적용한다.
    /// 홀수 폭 그림도 도트 경계가 정수 픽셀에 놓이도록 정렬한다.
    /// </summary>
    [ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(Image))]
    public sealed class FixedScaleItemIcon : MonoBehaviour
    {
        private const string SharpBilinearShaderName = "Nytherion/UI/PixelArtSharpBilinear";
        private static readonly Dictionary<Sprite, Rect> VisibleRectCache = new Dictionary<Sprite, Rect>();
        private static Material sharpBilinearMaterial;
        private static bool sharpBilinearLookupDone;

        private Image image;
        private RectTransform container;
        private float fixedScale = 2f;
        private float maxVisibleSizePx;

        public float LastAppliedScale { get; private set; }
        public Vector2 LastVisibleSizePx { get; private set; }
        public Rect LastVisibleRect { get; private set; }

        public static FixedScaleItemIcon Apply(Image image, RectTransform container, float fixedScale, float maxVisibleSizePx = 0f)
        {
            if (image == null || container == null || image.transform == container) return null;
            FixedScaleItemIcon component = image.GetComponent<FixedScaleItemIcon>();
            if (component == null) component = image.gameObject.AddComponent<FixedScaleItemIcon>();
            component.enabled = true;
            component.image = image;
            component.container = container;
            component.fixedScale = Mathf.Max(0.1f, fixedScale);
            component.maxVisibleSizePx = Mathf.Max(0f, maxVisibleSizePx);
            component.Refresh();
            return component;
        }

        public void Refresh()
        {
            if (image == null) image = GetComponent<Image>();
            if (container == null) container = transform.parent as RectTransform;
            if (image == null || !image.enabled || image.sprite == null || container == null) return;

            Sprite sprite = image.sprite;
            Vector2 sourceSize = sprite.rect.size;
            if (sourceSize.x <= 0f || sourceSize.y <= 0f) return;

            Rect visibleRect = GetVisibleRect(sprite);
            float scale = fixedScale;
            if (maxVisibleSizePx > 0f)
            {
                float longestVisible = Mathf.Max(visibleRect.width, visibleRect.height);
                if (longestVisible * scale > maxVisibleSizePx)
                {
                    scale = maxVisibleSizePx / longestVisible;
                }
            }

            Vector2 displaySize = sourceSize * scale;
            Vector2 visibleSizePx = visibleRect.size * scale;

            // 컨테이너 로컬 중심 기준으로 투명 여백을 제외한 그림 중심을 맞춘다.
            Vector2 containerCenter = container.rect.center;
            Vector2 spriteOrigin = containerCenter - visibleRect.center * scale;
            // 홀수 폭 그림도 왼쪽 아래 원점이 정수 픽셀에 오도록 스냅한다.
            Vector2 snappedOrigin = new Vector2(Mathf.Round(spriteOrigin.x), Mathf.Round(spriteOrigin.y));
            Vector2 snappedCenter = snappedOrigin + displaySize * 0.5f;

            RectTransform iconRect = image.rectTransform;
            RectTransform parent = iconRect.parent as RectTransform;
            Vector2 localPos = snappedCenter;
            if (parent != null && parent != container)
            {
                Vector3 worldPoint = container.TransformPoint(new Vector3(snappedCenter.x, snappedCenter.y, 0f));
                Vector3 local3 = parent.InverseTransformPoint(worldPoint);
                localPos = new Vector2(local3.x, local3.y);
            }

            image.type = Image.Type.Simple;
            image.preserveAspect = true;
            image.raycastTarget = false;
            image.color = Color.white;
            ApplyMaterialForScale(scale);

            Vector2 middle = new Vector2(0.5f, 0.5f);
            if (iconRect.anchorMin != middle) iconRect.anchorMin = middle;
            if (iconRect.anchorMax != middle) iconRect.anchorMax = middle;
            if (iconRect.pivot != middle) iconRect.pivot = middle;
            if (iconRect.localRotation != Quaternion.identity) iconRect.localRotation = Quaternion.identity;
            if (iconRect.localScale != Vector3.one) iconRect.localScale = Vector3.one;
            if (iconRect.sizeDelta != displaySize) iconRect.sizeDelta = displaySize;
            Vector3 nextPos = new Vector3(localPos.x, localPos.y, iconRect.localPosition.z);
            if (iconRect.localPosition != nextPos) iconRect.localPosition = nextPos;

            LastAppliedScale = scale;
            LastVisibleSizePx = visibleSizePx;
            LastVisibleRect = visibleRect;
        }

        private void ApplyMaterialForScale(float scale)
        {
            bool isIntegerScale = Mathf.Abs(scale - Mathf.Round(scale)) < 0.001f;
            if (!isIntegerScale)
            {
                Material mat = GetSharpBilinearMaterial();
                if (mat != null && image.material != mat) image.material = mat;
            }
            else if (sharpBilinearMaterial != null && image.material == sharpBilinearMaterial)
            {
                image.material = null;
            }
            else if (image.material != null && image.material.shader != null &&
                     image.material.shader.name == SharpBilinearShaderName)
            {
                image.material = null;
            }
        }

        private static Material GetSharpBilinearMaterial()
        {
            if (sharpBilinearMaterial != null) return sharpBilinearMaterial;
            if (sharpBilinearLookupDone) return null;
            Shader shader = Shader.Find(SharpBilinearShaderName);
            if (shader == null)
            {
                if (Application.isPlaying) sharpBilinearLookupDone = true;
                return null;
            }
            sharpBilinearMaterial = new Material(shader)
            {
                name = "PixelArtUISharpBilinear (FixedScale)",
                hideFlags = HideFlags.HideAndDontSave
            };
            return sharpBilinearMaterial;
        }

        public static Rect GetVisibleRect(Sprite sprite)
        {
            if (sprite == null) return Rect.zero;
            if (VisibleRectCache.TryGetValue(sprite, out Rect cached)) return cached;

            Rect visible = new Rect(Vector2.zero, sprite.rect.size);
            if (sprite.packed) return visible;

            Texture2D texture = sprite.texture;
            if (texture == null) return visible;

            RenderTexture previous = RenderTexture.active;
            RenderTexture target = RenderTexture.GetTemporary(
                texture.width, texture.height, 0,
                RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            Texture2D readback = null;
            try
            {
                Graphics.Blit(texture, target);
                RenderTexture.active = target;
                int width = Mathf.RoundToInt(sprite.rect.width);
                int height = Mathf.RoundToInt(sprite.rect.height);
                readback = new Texture2D(width, height, TextureFormat.RGBA32, false, true);
                readback.ReadPixels(sprite.rect, 0, 0, false);
                Color32[] pixels = readback.GetPixels32();
                int minX = width, minY = height, maxX = -1, maxY = -1;
                for (int y = 0; y < height; y++)
                {
                    int row = y * width;
                    for (int x = 0; x < width; x++)
                    {
                        if (pixels[row + x].a == 0) continue;
                        if (x < minX) minX = x;
                        if (y < minY) minY = y;
                        if (x > maxX) maxX = x;
                        if (y > maxY) maxY = y;
                    }
                }
                if (maxX >= minX && maxY >= minY)
                {
                    visible = new Rect(minX, minY, maxX - minX + 1, maxY - minY + 1);
                }
                VisibleRectCache[sprite] = visible;
                return visible;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                if (readback != null)
                {
                    if (Application.isPlaying) Destroy(readback);
                    else DestroyImmediate(readback);
                }
            }
        }
    }
}
