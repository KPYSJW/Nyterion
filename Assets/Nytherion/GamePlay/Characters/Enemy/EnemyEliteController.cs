using Nytherion.Data.ScriptableObjects.Enemy;
using UnityEngine;

namespace Nytherion.GamePlay.Characters.Enemy
{
    [DisallowMultipleComponent, DefaultExecutionOrder(1000)]
    public sealed class EnemyEliteController : MonoBehaviour
    {
        private static Material sharedMaterial;
        private static readonly int ScaleId = Shader.PropertyToID("_EliteVisualScale");
        private static readonly int PivotId = Shader.PropertyToID("_ElitePivotWS");
        private static readonly int TintId = Shader.PropertyToID("_EliteTint");
        private static readonly int TintStrengthId = Shader.PropertyToID("_EliteTintStrength");
        private static readonly int OutlineId = Shader.PropertyToID("_OutlineEnabled");
        private static readonly int OutlineColorId = Shader.PropertyToID("_OutlineColor");
        private static readonly int OutlineWidthId = Shader.PropertyToID("_OutlineWidth");
        private static readonly int MainTextureId = Shader.PropertyToID("_MainTex");
        private static readonly int TexelSizeId = Shader.PropertyToID("_MainTex_TexelSize");
        private static readonly int AlphaTextureId = Shader.PropertyToID("_AlphaTex");
        private static readonly int ExternalAlphaId = Shader.PropertyToID("_EnableExternalAlpha");
        private SpriteRenderer visual;
        private Material originalMaterial;
        private MaterialPropertyBlock originalProperties;
        private MaterialPropertyBlock properties;
        private EliteEnemySettings activeSettings;
        private Sprite lastSprite;
        private Texture lastTexture;
        private bool applied;

        public void Apply(SpriteRenderer renderer, EliteEnemySettings settings)
        {
            ResetForReuse();
            if (renderer == null) return;
            if (originalProperties == null) originalProperties = new MaterialPropertyBlock();
            if (properties == null) properties = new MaterialPropertyBlock();
            Shader shader = Shader.Find("Custom/SpriteFlash");
            if (shader == null)
            {
                Debug.LogError("[Elite] Custom/SpriteFlash shader is missing.", this);
                return;
            }
            if (sharedMaterial == null)
                sharedMaterial = new Material(shader)
                {
                    name = "Shared Elite Enemy",
                    hideFlags = HideFlags.HideAndDontSave
                };
            visual = renderer;
            originalMaterial = visual.sharedMaterial;
            visual.GetPropertyBlock(originalProperties);
            visual.GetPropertyBlock(properties);
            visual.sharedMaterial = sharedMaterial;
            activeSettings = settings;
            applied = true;
            SynchronizeSprite();
        }

        private void LateUpdate()
        {
            if (visual == null || visual.sprite == null) return;
            // Dissolve and other temporary materials own their texture and bounds while active.
            Material expectedMaterial = applied ? sharedMaterial : originalMaterial;
            if (visual.sharedMaterial != expectedMaterial) return;
            if (visual.sprite != lastSprite || visual.sprite.texture != lastTexture)
                SynchronizeSprite();
            else if (applied)
            {
                // The actor can move while an animation frame remains unchanged.
                visual.GetPropertyBlock(properties);
                SetCurrentPivot();
                visual.SetPropertyBlock(properties);
            }
        }

        private void SetCurrentPivot()
        {
            Vector3 position = visual.transform.position;
            properties.SetVector(PivotId, new Vector4(position.x, position.y, position.z, 1f));
        }

        private void SynchronizeSprite()
        {
            Sprite sprite = visual.sprite;
            if (sprite == null) return;
            Texture2D texture = sprite.texture;
            if (texture == null) return;
            // UVs change with the animation. Bind this frame's texture instead of the spawn frame's.
            visual.GetPropertyBlock(properties);
            properties.SetTexture(MainTextureId, texture);
            properties.SetVector(TexelSizeId, new Vector4(1f / texture.width, 1f / texture.height,
                texture.width, texture.height));
            Texture2D alpha = sprite.associatedAlphaSplitTexture;
            properties.SetTexture(AlphaTextureId, alpha != null ? alpha : Texture2D.whiteTexture);
            properties.SetFloat(ExternalAlphaId, alpha != null ? 1f : 0f);

            if (applied)
            {
                float scale = Mathf.Clamp(activeSettings.visualScale, 1f, 1.5f);
                properties.SetFloat(ScaleId, scale);
                SetCurrentPivot();
                properties.SetColor(TintId, activeSettings.tint);
                properties.SetFloat(TintStrengthId, Mathf.Clamp01(activeSettings.tintStrength));
                properties.SetFloat(OutlineId, 1f);
                properties.SetColor(OutlineColorId, activeSettings.outlineColor);
                properties.SetFloat(OutlineWidthId, Mathf.Clamp(activeSettings.outlineWidth, 0f, 4f));

                // Match CPU culling to the vertex expansion performed by SpriteFlash.
                visual.ResetLocalBounds();
                Bounds bounds = visual.localBounds;
                bounds.center *= scale;
                bounds.size *= scale;
                visual.localBounds = bounds;
            }
            visual.SetPropertyBlock(properties);
            lastSprite = sprite;
            lastTexture = texture;
        }

        public void ResetForReuse()
        {
            if (applied && visual != null)
            {
                visual.sharedMaterial = originalMaterial;
                // Restore our appearance values without restoring a cached animation texture or hit flash.
                visual.GetPropertyBlock(properties);
                properties.SetFloat(ScaleId, OriginalFloat(ScaleId, 1f));
                Vector4 originalPivot = Vector4.zero;
                if (originalMaterial != null && originalMaterial.HasProperty(PivotId))
                    originalPivot = originalMaterial.GetVector(PivotId);
                if (originalProperties.HasVector(PivotId))
                    originalPivot = originalProperties.GetVector(PivotId);
                properties.SetVector(PivotId, originalPivot);
                properties.SetFloat(TintStrengthId, OriginalFloat(TintStrengthId, 0f));
                properties.SetFloat(OutlineId, OriginalFloat(OutlineId, 0f));
                properties.SetFloat(OutlineWidthId, OriginalFloat(OutlineWidthId, 0f));
                properties.SetColor(TintId, OriginalColor(TintId));
                properties.SetColor(OutlineColorId, OriginalColor(OutlineColorId));
                visual.SetPropertyBlock(properties);
                visual.ResetLocalBounds();
            }
            applied = false;
            activeSettings = null;
            lastSprite = null;
            lastTexture = null;
            // Keep synchronizing this renderer after pooling back into an ordinary monster.
            if (visual != null && visual.sharedMaterial == originalMaterial) SynchronizeSprite();
        }

        private float OriginalFloat(int propertyId, float fallback)
        {
            if (originalProperties.HasFloat(propertyId)) return originalProperties.GetFloat(propertyId);
            return originalMaterial != null && originalMaterial.HasProperty(propertyId)
                ? originalMaterial.GetFloat(propertyId) : fallback;
        }

        private Color OriginalColor(int propertyId)
        {
            if (originalProperties.HasColor(propertyId)) return originalProperties.GetColor(propertyId);
            return originalMaterial != null && originalMaterial.HasProperty(propertyId)
                ? originalMaterial.GetColor(propertyId) : Color.white;
        }
    }
}
