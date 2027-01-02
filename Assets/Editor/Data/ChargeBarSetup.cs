using System;
using System.Collections.Generic;
using System.IO;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.UI.HUD;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    public static class ChargeBarSetup
    {

        private const string SpriteFolder = "Assets/Nytherion/Art/Characters/Player/Sprites";
        private const string BarPath = SpriteFolder + "/PlayerChargeBar.png";
        private const string FillPath = SpriteFolder + "/PlayerChargeFill.png";
        private const string FullFillPath = SpriteFolder + "/PlayerChargeFullFill.png";
        private const string FlashPath = SpriteFolder + "/PlayerChargeFlash.png";
        private const string PlayerPrefabPath = "Assets/Prefabs/Gameplay/Characters/Player/Player.prefab";
        private const string OutlawReloadBarPrefabPath = "Assets/Prefabs/UI/HUD/OutlawReloadBar.prefab";
        private const string ValkyrieHeatBarPrefabPath = "Assets/Prefabs/UI/HUD/ValkyrieHeatBar.prefab";

        private static readonly Vector2 ExpectedSliderSize = new Vector2(62.5f, 15.625f);
        private const float ExpectedCanvasY = -0.38f;

        [MenuItem("Tools/Nytherion/UI/20번 차징 바 적용")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");
            }

            var log = new List<string>();

            foreach (string path in new[] { BarPath, FillPath, FullFillPath, FlashPath })
            {
                ConfigureChargeBarTexture(path);
                log.Add("PASS 텍스처 임포트 설정: " + Path.GetFileName(path));
            }

            Sprite barSprite = AssetDatabase.LoadAssetAtPath<Sprite>(BarPath);
            Sprite fillSprite = AssetDatabase.LoadAssetAtPath<Sprite>(FillPath);
            Sprite fullFillSprite = AssetDatabase.LoadAssetAtPath<Sprite>(FullFillPath);
            Sprite flashSprite = AssetDatabase.LoadAssetAtPath<Sprite>(FlashPath);

            if (barSprite == null || fillSprite == null || fullFillSprite == null || flashSprite == null)
            {
                throw new InvalidOperationException("차징 바 스프라이트 4종을 모두 로드할 수 없습니다.");
            }

            GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            try
            {
                Transform canvasTf = root.transform.Find("WorldSpaceCanvas");
                if (canvasTf == null) throw new InvalidOperationException("Player.prefab에서 WorldSpaceCanvas를 찾을 수 없습니다.");
                var canvasRect = canvasTf as RectTransform;
                if (canvasRect != null)
                {
                    Vector2 pos = canvasRect.anchoredPosition;
                    pos.y = ExpectedCanvasY;
                    canvasRect.anchoredPosition = pos;
                }

                Transform sliderTf = canvasTf.Find("Slider");
                if (sliderTf == null) throw new InvalidOperationException("Player.prefab에서 Slider를 찾을 수 없습니다.");
                var sliderRect = sliderTf as RectTransform;
                if (sliderRect != null)
                {
                    sliderRect.sizeDelta = ExpectedSliderSize;
                }

                var slider = sliderTf.GetComponent<Slider>();
                if (slider != null)
                {
                    slider.fillRect = null;
                }

                Transform bgTf = sliderTf.Find("Background");
                if (bgTf != null && bgTf.TryGetComponent(out Image bgImg))
                {
                    bgImg.sprite = barSprite;
                    bgImg.type = Image.Type.Simple;
                }

                Transform fillTf = sliderTf.Find("Fill Area/Fill");
                if (fillTf == null) throw new InvalidOperationException("Player.prefab에서 Fill Area/Fill을 찾을 수 없습니다.");
                var fillRect = fillTf as RectTransform;
                if (fillRect != null)
                {
                    fillRect.anchorMin = Vector2.zero;
                    fillRect.anchorMax = Vector2.one;
                    fillRect.offsetMin = Vector2.zero;
                    fillRect.offsetMax = Vector2.zero;
                }

                var fillImg = fillTf.GetComponent<Image>();
                if (fillImg != null)
                {
                    fillImg.sprite = fillSprite;
                    fillImg.type = Image.Type.Filled;
                    fillImg.fillMethod = Image.FillMethod.Horizontal;
                    fillImg.fillOrigin = (int)Image.OriginHorizontal.Left;
                    fillImg.fillAmount = 1f;
                }

                var ui = root.GetComponent<PlayerChargeBarUI>();
                if (ui == null) throw new InvalidOperationException("Player.prefab에서 PlayerChargeBarUI를 찾을 수 없습니다.");
                var so = new SerializedObject(ui);
                so.FindProperty("chargeSlider").objectReferenceValue = slider;
                so.FindProperty("fullChargeFillSprite").objectReferenceValue = fullFillSprite;
                so.FindProperty("fullChargeFlashSprite").objectReferenceValue = flashSprite;
                so.FindProperty("fullChargeFlashDuration").floatValue = 0.1f;
                so.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
                log.Add("PASS Player.prefab 크기(62.5x15.625)·y(-0.38)·Fill Filled/Horizontal·Flash 참조 적용 완료");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[ChargeBarSetup] 20번 차징 바 적용 완료");
        }

        private static void ConfigureChargeBarTexture(string assetPath)
        {
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
            {
                throw new InvalidOperationException("텍스처 임포터를 찾을 수 없습니다: " + assetPath);
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }
    }
}
