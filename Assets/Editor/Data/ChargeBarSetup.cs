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
    [InitializeOnLoad]
    public static class ChargeBarSetup
    {
        public const string OutputDir = "output/charge-bar";
        private const string ApplyRequestPath = OutputDir + "/apply.request";
        private const string VerifyRequestPath = OutputDir + "/verify.request";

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

        static ChargeBarSetup() => EditorApplication.update += Update;

        private static void Update()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            if (File.Exists(ApplyRequestPath))
            {
                File.Delete(ApplyRequestPath);
                try
                {
                    Apply();
                }
                catch (Exception ex)
                {
                    Directory.CreateDirectory(OutputDir);
                    File.WriteAllText(OutputDir + "/apply_result.txt", "FAIL\n" + ex);
                    Debug.LogException(ex);
                }
                return;
            }

            if (File.Exists(VerifyRequestPath))
            {
                File.Delete(VerifyRequestPath);
                try
                {
                    Verify();
                }
                catch (Exception ex)
                {
                    Directory.CreateDirectory(OutputDir);
                    File.WriteAllText(OutputDir + "/verify_result.txt", "FAIL\n" + ex);
                    Debug.LogException(ex);
                }
            }
        }

        [MenuItem("Tools/Nytherion/UI/20번 차징 바 적용")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");
            }

            Directory.CreateDirectory(OutputDir);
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
            File.WriteAllLines(OutputDir + "/apply_result.txt", log);
            Debug.Log("[ChargeBarSetup] 20번 차징 바 적용 완료");
        }

        [MenuItem("Tools/Nytherion/UI/20번 차징 바 검증")]
        public static void Verify()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");
            }

            Directory.CreateDirectory(OutputDir);
            var lines = new List<string>();
            bool allPassed = true;

            void Check(bool condition, string label, string detail = "")
            {
                if (!condition) allPassed = false;
                string suffix = string.IsNullOrEmpty(detail) ? string.Empty : " | " + detail;
                lines.Add((condition ? "PASS " : "FAIL ") + label + suffix);
            }

            // 1. 텍스처 4종 검증 (20x5, Point, Uncompressed)
            foreach (string path in new[] { BarPath, FillPath, FullFillPath, FlashPath })
            {
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                bool ok = importer != null && tex != null &&
                          tex.width == 20 && tex.height == 5 &&
                          importer.filterMode == FilterMode.Point &&
                          importer.textureCompression == TextureImporterCompression.Uncompressed;
                Check(ok, "텍스처 검증 " + Path.GetFileName(path),
                    tex != null ? $"{tex.width}x{tex.height}, filter={importer?.filterMode}, comp={importer?.textureCompression}" : "null");
            }

            Sprite fillSprite = AssetDatabase.LoadAssetAtPath<Sprite>(FillPath);
            Sprite fullFillSprite = AssetDatabase.LoadAssetAtPath<Sprite>(FullFillPath);
            Sprite flashSprite = AssetDatabase.LoadAssetAtPath<Sprite>(FlashPath);

            // 2. 미리보기 씬에서 Player.prefab 동작 + 겹침 + 캡처 검증
            Scene previewScene = EditorSceneManager.NewPreviewScene();
            using (new EditorSceneCleanupScope())
            {
                try
                {
                    GameObject playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
                    GameObject playerGo = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab, previewScene);
                    playerGo.transform.position = Vector3.zero;

                    var ui = playerGo.GetComponent<PlayerChargeBarUI>();
                    ui.EnsureInitialized();

                    var canvasRect = playerGo.transform.Find("WorldSpaceCanvas") as RectTransform;
                    var sliderRect = playerGo.transform.Find("WorldSpaceCanvas/Slider") as RectTransform;
                    var slider = sliderRect.GetComponent<Slider>();
                    var fillImg = ui.ChargeFillImage;
                    var fillRect = fillImg.rectTransform;

                    Check(Mathf.Abs(canvasRect.anchoredPosition.y - ExpectedCanvasY) <= 0.0001f,
                        "WorldSpaceCanvas 중심 y -0.38", $"y={canvasRect.anchoredPosition.y}");
                    Check(Vector2.Distance(sliderRect.sizeDelta, ExpectedSliderSize) <= 0.001f,
                        "Slider 크기 62.5x15.625", sliderRect.sizeDelta.ToString("F3"));
                    Check(slider.fillRect == null, "Slider.fillRect 분리(Fill 이중 축소 방지)");
                    Check(fillImg.type == Image.Type.Filled && fillImg.fillMethod == Image.FillMethod.Horizontal,
                        "Fill Image Filled/Horizontal 설정");

                    var weaponA = new GameObject("DummyWeaponA");
                    SceneManager.MoveGameObjectToScene(weaponA, previewScene);
                    var weaponB = new GameObject("DummyWeaponB");
                    SceneManager.MoveGameObjectToScene(weaponB, previewScene);

                    // 진행도 0 / 0.5 / 0.99 / 1.0 채움 픽셀 검증
                    (float p, float expectedFill, int expectedPixels)[] cases =
                    {
                        (0f, 1f / 20f, 0),
                        (0.5f, 10f / 20f, 9),
                        (0.99f, 19f / 20f, 18),
                        (1f, 19f / 20f, 18),
                    };

                    foreach (var c in cases)
                    {
                        ui.ApplyChargeState(false, 0f, null, false, 0f);
                        ui.ApplyChargeState(true, c.p, weaponA, false, 0.016f);
                        bool fillOk = Mathf.Abs(fillImg.fillAmount - c.expectedFill) <= 0.0001f &&
                                      fillRect.anchorMin == Vector2.zero && fillRect.anchorMax == Vector2.one;
                        Check(fillOk, $"진행도 {c.p:0.##} 채움 검증",
                            $"fillAmount={fillImg.fillAmount:F4} (기대 {c.expectedFill:F4}, {c.expectedPixels}px), anchorMax={fillRect.anchorMax}");
                    }

                    // 번쩍임 1회(0.1초) -> 금색 고정 -> 1 근처 흔들림 재번쩍임 없음
                    ui.ApplyChargeState(false, 0f, null, false, 0f);
                    ui.ApplyChargeState(true, 0.5f, weaponA, false, 0.016f);
                    bool beforeFullDefault = fillImg.sprite == fillSprite;
                    ui.ApplyChargeState(true, 1.0f, weaponA, false, 0.016f);
                    bool onFullFlash = fillImg.sprite == flashSprite && ui.IsShowingFullFlash;
                    ui.ApplyChargeState(true, 1.0f, weaponA, false, 0.06f);
                    bool midFlash = fillImg.sprite == flashSprite && ui.IsShowingFullFlash;
                    ui.ApplyChargeState(true, 1.0f, weaponA, false, 0.05f); // 누적 0.11s
                    bool afterFlashGold = fillImg.sprite == fullFillSprite && ui.IsShowingFullFill;
                    // 1 근처 흔들림 (0.995 -> 1.0)
                    ui.ApplyChargeState(true, 0.995f, weaponA, false, 0.016f);
                    ui.ApplyChargeState(true, 1.0f, weaponA, false, 0.016f);
                    bool noReflashOnJitter = fillImg.sprite == fullFillSprite && !ui.IsShowingFullFlash;
                    Check(beforeFullDefault && onFullFlash && midFlash && afterFlashGold && noReflashOnJitter,
                        "번쩍임 0.1초 1회 후 금색 고정 및 1 근처 흔들림 재번쩍임 방지",
                        $"before={beforeFullDefault}, onFull={onFullFlash}, mid={midFlash}, after={afterFlashGold}, noJitter={noReflashOnJitter}");

                    // 재차징 / 취소 / 무기 교체 초기화
                    ui.ApplyChargeState(false, 0f, null, false, 0f);
                    bool hiddenOnCancel = !slider.gameObject.activeSelf;
                    ui.ApplyChargeState(true, 1.0f, weaponA, false, 0.016f);
                    bool reflashAfterCancel = fillImg.sprite == flashSprite && ui.IsShowingFullFlash;
                    ui.ApplyChargeState(true, 1.0f, weaponA, false, 0.12f);
                    bool goldBeforeSwitch = fillImg.sprite == fullFillSprite;
                    ui.ApplyChargeState(true, 0.5f, weaponB, false, 0.016f);
                    bool resetOnWeaponSwitch = fillImg.sprite == fillSprite;
                    ui.ApplyChargeState(true, 1.0f, weaponB, false, 0.016f);
                    bool reflashAfterSwitch = fillImg.sprite == flashSprite && ui.IsShowingFullFlash;
                    Check(hiddenOnCancel && reflashAfterCancel && goldBeforeSwitch && resetOnWeaponSwitch && reflashAfterSwitch,
                        "취소·재차징·무기 교체 시 상태 초기화 및 재번쩍임");

                    // 무법자 장전 바 / 발키리 과열 바와 겹침 여부 확인
                    ui.ApplyChargeState(true, 0.5f, weaponA, false, 0.016f);
                    Canvas.ForceUpdateCanvases();
                    var sliderCorners = new Vector3[4];
                    sliderRect.GetWorldCorners(sliderCorners);
                    float chargeMinY = Mathf.Min(sliderCorners[0].y, sliderCorners[2].y);
                    float chargeMaxY = Mathf.Max(sliderCorners[0].y, sliderCorners[2].y);

                    VerifyNoOverlapWithWorldBar(previewScene, playerGo.transform, OutlawReloadBarPrefabPath, chargeMinY, chargeMaxY, "OutlawReloadBar", Check);
                    VerifyNoOverlapWithWorldBar(previewScene, playerGo.transform, ValkyrieHeatBarPrefabPath, chargeMinY, chargeMaxY, "ValkyrieHeatBar", Check);

                    // 4배 확대 캡처
                    CaptureChargeStates(previewScene, ui, weaponA);
                }
                finally
                {
                    EditorSceneManager.ClosePreviewScene(previewScene);
                }
            }

            lines.Insert(0, allPassed ? "OVERALL PASS" : "OVERALL FAIL");
            File.WriteAllLines(OutputDir + "/verify_result.txt", lines);
            Debug.Log("[ChargeBarSetup] 검증 완료: " + (allPassed ? "PASS" : "FAIL"));
        }

        private static void VerifyNoOverlapWithWorldBar(
            Scene previewScene,
            Transform playerTransform,
            string prefabPath,
            float chargeMinY,
            float chargeMaxY,
            string label,
            Action<bool, string, string> check)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null)
            {
                string[] guids = AssetDatabase.FindAssets(label + " t:Prefab");
                if (guids.Length > 0)
                {
                    prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guids[0]));
                }
            }
            if (prefab == null)
            {
                check(false, $"{label} 차징 바 비겹침 확인", "프리팹을 찾을 수 없음");
                return;
            }

            GameObject barGo = (GameObject)PrefabUtility.InstantiatePrefab(prefab, previewScene);
            if (barGo.TryGetComponent(out OutlawReloadBar reloadBar))
            {
                reloadBar.Bind(playerTransform);
                reloadBar.ShowProgress(0.5f);
            }
            else if (barGo.TryGetComponent(out ValkyrieHeatBar heatBar))
            {
                heatBar.Bind(playerTransform);
                heatBar.ShowOverheatProgress(0.5f);
            }

            float barY = barGo.transform.position.y;
            float barHalfH = (9f / 32f) * 0.6f * 0.5f;
            bool noOverlap = (barY - barHalfH) > chargeMaxY || (barY + barHalfH) < chargeMinY;
            check(noOverlap, $"{label}와 차징 바 비겹침",
                $"chargeY=[{chargeMinY:F3},{chargeMaxY:F3}], {label}Y={barY:F3}±{barHalfH:F3}");
        }

        private static void CaptureChargeStates(Scene previewScene, PlayerChargeBarUI ui, GameObject dummyWeapon)
        {
            string capDir = OutputDir + "/captures";
            Directory.CreateDirectory(capDir);

            // 카메라 세팅: 20x5 픽셀 바(월드 0.625 x 0.15625)를 4배 확대(80x20px 이상)로 선명하게 캡처
            var camGo = new GameObject("ChargeCaptureCam");
            SceneManager.MoveGameObjectToScene(camGo, previewScene);
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 0.25f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.14f, 0.15f, 0.20f, 1f);
            cam.transform.position = new Vector3(0f, ExpectedCanvasY, -10f);
            cam.scene = previewScene;

            var canvas = ui.ChargeSlider.GetComponentInParent<Canvas>();
            if (canvas != null) canvas.worldCamera = cam;

            var rt = new RenderTexture(160, 64, 24, RenderTextureFormat.ARGB32);
            rt.filterMode = FilterMode.Point;
            cam.targetTexture = rt;
            var tex = new Texture2D(160, 64, TextureFormat.RGBA32, false);

            try
            {
                void Snap(string fileName)
                {
                    Canvas.ForceUpdateCanvases();
                    cam.Render();
                    RenderTexture prev = RenderTexture.active;
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                    tex.Apply();
                    RenderTexture.active = prev;
                    File.WriteAllBytes(Path.Combine(capDir, fileName), tex.EncodeToPNG());
                }

                ui.ApplyChargeState(false, 0f, null, false, 0f);
                ui.ApplyChargeState(true, 0f, dummyWeapon, false, 0.016f);
                Snap("charge_000.png");

                ui.ApplyChargeState(true, 0.5f, dummyWeapon, false, 0.016f);
                Snap("charge_050.png");

                ui.ApplyChargeState(true, 1.0f, dummyWeapon, false, 0.016f);
                Snap("charge_100_flash.png");

                ui.ApplyChargeState(true, 1.0f, dummyWeapon, false, 0.15f);
                Snap("charge_100_full.png");
            }
            finally
            {
                cam.targetTexture = null;
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(tex);
                Object.DestroyImmediate(camGo);
            }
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
