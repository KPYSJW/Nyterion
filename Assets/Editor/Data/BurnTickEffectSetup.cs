using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using Nytherion.Data.ScriptableObjects;
using Nytherion.GamePlay.Combat;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    [InitializeOnLoad]
    public static class BurnTickEffectSetup
    {
        private const string Output = "output/burn-vfx";
        private const string SparkSheetPath = "Assets/Nytherion/Art/Combat/VFX/Sprites/StatusEffects/BurnSparkSheet.png";
        private const string TongueSheetPath = "Assets/Nytherion/Art/Combat/VFX/Sprites/StatusEffects/BurnTongueSheet.png";
        private const string PrefabPath = "Assets/Prefabs/Gameplay/Combat/VFX/BurnTickVFX.prefab";
        private const string DataPath = "Assets/Nytherion/Data/StatusEffectDatabase.asset";

        static BurnTickEffectSetup() => EditorApplication.update += ProcessRequest;

        private static void ProcessRequest()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode) return;

            if (File.Exists(Output + "/apply.request"))
            {
                File.Delete(Output + "/apply.request");
                try { Apply(); }
                catch (Exception error)
                {
                    Directory.CreateDirectory(Output);
                    File.WriteAllText(Output + "/result.txt", "RESULT: FAIL\n" + error, Encoding.UTF8);
                    Debug.LogException(error);
                }
                return;
            }

            if (File.Exists(Output + "/verify.request"))
            {
                File.Delete(Output + "/verify.request");
                try { Verify(); }
                catch (Exception error)
                {
                    Directory.CreateDirectory(Output);
                    File.WriteAllText(Output + "/result.txt", "RESULT: FAIL\n" + error, Encoding.UTF8);
                    Debug.LogException(error);
                }
            }
        }

        [MenuItem("Tools/Nytherion/상태이상/화상 피해 이펙트 연결")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");

            Directory.CreateDirectory(Output);
            ConfigureSheetImporter(SparkSheetPath);
            ConfigureSheetImporter(TongueSheetPath);

            Texture2D sparkSheet = AssetDatabase.LoadAssetAtPath<Texture2D>(SparkSheetPath);
            Texture2D tongueSheet = AssetDatabase.LoadAssetAtPath<Texture2D>(TongueSheetPath);
            StatusEffectDatabase data = AssetDatabase.LoadAssetAtPath<StatusEffectDatabase>(DataPath);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);

            if (sparkSheet == null || tongueSheet == null || data == null || prefab == null || prefab.GetComponent<BurnTickVFX>() == null)
                throw new InvalidOperationException("화상 시트 2장, 프리팹 또는 상태이상 데이터베이스를 확인해 주세요.");

            GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                BurnTickVFX effect = root.GetComponent<BurnTickVFX>();
                SerializedObject so = new SerializedObject(effect);

                // 불똥(주 입자)
                so.FindProperty("animationSheet").objectReferenceValue = sparkSheet;
                so.FindProperty("emissionPerSecond").floatValue = 13f;
                so.FindProperty("maxParticles").intValue = 48;
                so.FindProperty("minLifetime").floatValue = 0.6f;
                so.FindProperty("maxLifetime").floatValue = 0.9f;
                so.FindProperty("minRiseSpeed").floatValue = 0.8f;
                so.FindProperty("maxRiseSpeed").floatValue = 1.3f;
                so.FindProperty("horizontalDrift").floatValue = 0.08f;

                // 화상 전용 확장 옵션 (저주/어둠 프리팹은 기본값 false 유지)
                so.FindProperty("disableSizeOverLifetime").boolValue = true;
                so.FindProperty("disableFadeOverLifetime").boolValue = true;
                so.FindProperty("scaleEmissionByBodyWidth").boolValue = true;
                so.FindProperty("minBodyWidthEmissionScale").floatValue = 1f;
                so.FindProperty("maxBodyWidthEmissionScale").floatValue = 2.5f;

                // 작은 불꽃(보조 입자)
                so.FindProperty("secondaryAnimationSheet").objectReferenceValue = tongueSheet;
                so.FindProperty("secondaryEmissionPerSecond").floatValue = 3f;
                so.FindProperty("secondaryMaxParticles").intValue = 48;
                so.FindProperty("secondaryMinLifetime").floatValue = 0.45f;
                so.FindProperty("secondaryMaxLifetime").floatValue = 0.6f;
                so.FindProperty("secondaryMinRiseSpeed").floatValue = 0.6f;
                so.FindProperty("secondaryMaxRiseSpeed").floatValue = 0.9f;
                so.FindProperty("secondaryHorizontalDrift").floatValue = 0.08f;
                so.FindProperty("secondaryCenterBiasedX").boolValue = true;

                so.ApplyModifiedPropertiesWithoutUndo();

                foreach (SpriteRenderer oldFlame in root.GetComponentsInChildren<SpriteRenderer>(true))
                    oldFlame.enabled = false;
                effect.enabled = false;

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                BurnTickVFX savedEffect = saved.GetComponent<BurnTickVFX>();
                if (data.burnTickPrefab != savedEffect)
                {
                    data.burnTickPrefab = savedEffect;
                    EditorUtility.SetDirty(data);
                    AssetDatabase.SaveAssetIfDirty(data);
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            Verify();
            Debug.Log("[BurnTickEffectSetup] 화상 V2(불똥 + 작은 불꽃) 설정 및 검증을 완료했습니다.", data);
        }

        private static void ConfigureSheetImporter(string sheetPath)
        {
            if (!File.Exists(sheetPath))
                throw new FileNotFoundException("화상 시트 PNG 누락", sheetPath);

            AssetDatabase.ImportAsset(sheetPath, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(sheetPath) as TextureImporter;
            if (importer == null)
                throw new InvalidOperationException("TextureImporter를 찾을 수 없습니다: " + sheetPath);

            bool dirty = importer.textureType != TextureImporterType.Default ||
                         importer.filterMode != FilterMode.Point ||
                         importer.wrapMode != TextureWrapMode.Clamp ||
                         importer.mipmapEnabled ||
                         !importer.alphaIsTransparency ||
                         importer.textureCompression != TextureImporterCompression.Uncompressed;
            if (dirty)
            {
                importer.textureType = TextureImporterType.Default;
                importer.filterMode = FilterMode.Point;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
        }

        public static void Verify()
        {
            Directory.CreateDirectory(Output);
            var sb = new StringBuilder();
            var failures = new List<string>();

            StatusEffectDatabase data = AssetDatabase.LoadAssetAtPath<StatusEffectDatabase>(DataPath);
            Texture2D sparkSheet = AssetDatabase.LoadAssetAtPath<Texture2D>(SparkSheetPath);
            Texture2D tongueSheet = AssetDatabase.LoadAssetAtPath<Texture2D>(TongueSheetPath);

            // 1) 시트 임포트 및 10x2 규격 검증
            VerifySheet(SparkSheetPath, sparkSheet, "BurnSparkSheet", sb, failures);
            VerifySheet(TongueSheetPath, tongueSheet, "BurnTongueSheet", sb, failures);

            // 2) BurnTickVFX.prefab 명세 값 검증
            if (data == null || data.burnTickPrefab == null)
            {
                failures.Add("StatusEffectDatabase.burnTickPrefab이 비어 있습니다.");
            }
            else
            {
                var so = new SerializedObject(data.burnTickPrefab);
                CheckObj(so, "animationSheet", sparkSheet, failures);
                CheckFloat(so, "emissionPerSecond", 13f, failures);
                CheckInt(so, "maxParticles", 48, failures);
                CheckFloat(so, "minLifetime", 0.6f, failures);
                CheckFloat(so, "maxLifetime", 0.9f, failures);
                CheckFloat(so, "minRiseSpeed", 0.8f, failures);
                CheckFloat(so, "maxRiseSpeed", 1.3f, failures);
                CheckFloat(so, "horizontalDrift", 0.08f, failures);
                CheckBool(so, "disableSizeOverLifetime", true, failures);
                CheckBool(so, "disableFadeOverLifetime", true, failures);
                CheckBool(so, "scaleEmissionByBodyWidth", true, failures);
                CheckFloat(so, "minBodyWidthEmissionScale", 1f, failures);
                CheckFloat(so, "maxBodyWidthEmissionScale", 2.5f, failures);

                CheckObj(so, "secondaryAnimationSheet", tongueSheet, failures);
                CheckFloat(so, "secondaryEmissionPerSecond", 3f, failures);
                CheckInt(so, "secondaryMaxParticles", 48, failures);
                CheckFloat(so, "secondaryMinLifetime", 0.45f, failures);
                CheckFloat(so, "secondaryMaxLifetime", 0.6f, failures);
                CheckFloat(so, "secondaryMinRiseSpeed", 0.6f, failures);
                CheckFloat(so, "secondaryMaxRiseSpeed", 0.9f, failures);
                CheckFloat(so, "secondaryHorizontalDrift", 0.08f, failures);
                CheckBool(so, "secondaryCenterBiasedX", true, failures);
                sb.AppendLine("BurnTickVFX.prefab 명세 값(불똥 13/s, 작은 불꽃 3/s, 수명·속도·고정 크기/알파·너비 배율): 확인 완료");
            }

            // 3) 저주·어둠 프리팹 불변 검증
            VerifyUnchangedVariant(data?.curseParticlePrefab, "Curse", sb, failures);
            VerifyUnchangedVariant(data?.darknessParticlePrefab, "Darkness", sb, failures);

            // 4) 작은 적 / 큰 적 / 보스 크기 배치·너비 배율·층 순서·사망/비활성/풀 재사용 검증
            if (data != null && data.burnTickPrefab != null)
            {
                VerifyRuntimeBehavior(data.burnTickPrefab, data.curseParticlePrefab, sb, failures);
            }

            var header = new StringBuilder();
            header.AppendLine(failures.Count == 0 ? "RESULT: PASS" : $"RESULT: FAIL ({failures.Count}건)");
            if (failures.Count > 0)
            {
                header.AppendLine("=== FAILURES ===");
                foreach (string f in failures) header.AppendLine("FAIL: " + f);
                header.AppendLine();
            }
            header.Append(sb);

            File.WriteAllText(Output + "/result.txt", header.ToString(), Encoding.UTF8);
            Debug.Log($"[BurnTickEffectSetup] 검증 완료: {(failures.Count == 0 ? "PASS" : "FAIL")} ({failures.Count} failures)");
        }

        private static void VerifySheet(string path, Texture2D tex, string label, StringBuilder sb, List<string> failures)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (tex == null || imp == null)
            {
                failures.Add($"[{label}] 텍스처 또는 임포터 누락");
                return;
            }
            int tilesX = 10;
            int tilesY = tex.width > 0 ? Mathf.RoundToInt(tex.height * 10f / tex.width) : 0;
            bool ok = tex.width == 320 && tex.height == 64 && tilesX == 10 && tilesY == 2 &&
                      imp.textureType == TextureImporterType.Default &&
                      imp.filterMode == FilterMode.Point &&
                      imp.wrapMode == TextureWrapMode.Clamp &&
                      !imp.mipmapEnabled &&
                      imp.alphaIsTransparency &&
                      imp.textureCompression == TextureImporterCompression.Uncompressed;
            if (!ok)
            {
                failures.Add($"[{label}] 규격/임포트 불일치 ({tex.width}x{tex.height}, tiles={tilesX}x{tilesY}, filter={imp.filterMode}, comp={imp.textureCompression})");
            }
            sb.AppendLine($"{label}: {tex.width}x{tex.height} (10열x{tilesY}행=20프레임), Point/Clamp/Uncompressed/NoMipmap ok={ok}");
        }

        private static void VerifyUnchangedVariant(BurnTickVFX variant, string label, StringBuilder sb, List<string> failures)
        {
            if (variant == null)
            {
                sb.AppendLine($"{label}: 프리팹 미할당 (건너뜀)");
                return;
            }
            var so = new SerializedObject(variant);
            bool sizeOff = so.FindProperty("disableSizeOverLifetime").boolValue;
            bool fadeOff = so.FindProperty("disableFadeOverLifetime").boolValue;
            bool widthScale = so.FindProperty("scaleEmissionByBodyWidth").boolValue;
            Object secSheet = so.FindProperty("secondaryAnimationSheet").objectReferenceValue;
            float secRate = so.FindProperty("secondaryEmissionPerSecond").floatValue;
            if (sizeOff || fadeOff || widthScale || secSheet != null || secRate > 0f)
            {
                failures.Add($"[{label}] 새 화상 설정이 저주/어둠 프리팹에 켜져 있음");
            }
            sb.AppendLine($"{label} ({variant.name}): 기본 동작 유지 확인 (sizeOff={sizeOff}, fadeOff={fadeOff}, widthScale={widthScale}, secondary={secSheet != null})");
        }

        private static void VerifyRuntimeBehavior(BurnTickVFX burnPrefab, BurnTickVFX cursePrefab, StringBuilder sb, List<string> failures)
        {
            var root = new GameObject("BurnVfxVerifyRoot");
            Texture2D dummyTex = new Texture2D(32, 32, TextureFormat.RGBA32, false);
            Sprite dummySprite = null;
            try
            {
                Color32[] px = new Color32[32 * 32];
                for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, 255);
                dummyTex.SetPixels32(px);
                dummyTex.Apply();
                dummySprite = Sprite.Create(dummyTex, new Rect(0, 0, 32, 32), new Vector2(0.5f, 0.5f), 32f);

                // 작은 적(0.7u), 큰 적(1.6u), 보스(3.2u -> clamp 2.5)
                (string name, float scaleX, float scaleY, float expectedWidthScale, float expectedSizeMin, float expectedSizeMax)[] cases =
                {
                    ("SmallEnemy", 0.7f, 0.5f, 1.0f, 0.6f * 0.85f, 0.6f),
                    ("LargeEnemy", 1.6f, 1.4f, 1.6f, 1.4f * 0.85f, 1.4f),
                    ("BossEnemy", 3.2f, 2.4f, 2.5f, 1.8f * 0.85f, 1.8f),
                };

                var enemyGo = new GameObject("Enemy", typeof(SpriteRenderer));
                enemyGo.transform.SetParent(root.transform, false);
                var sr = enemyGo.GetComponent<SpriteRenderer>();
                sr.sprite = dummySprite;
                sr.sortingOrder = 10;

                var vfx = Object.Instantiate(burnPrefab, enemyGo.transform, false);
                foreach (var c in cases)
                {
                    enemyGo.transform.localScale = new Vector3(c.scaleX, c.scaleY, 1f);
                    vfx.Play(sr);

                    if (vfx.PrimaryParticles == null || vfx.SecondaryParticles == null)
                    {
                        failures.Add($"[{c.name}] 주/보조 ParticleSystem 생성 실패");
                        continue;
                    }

                    if (Mathf.Abs(vfx.CurrentWidthEmissionScale - c.expectedWidthScale) > 0.01f)
                        failures.Add($"[{c.name}] 너비 배율 {vfx.CurrentWidthEmissionScale:F2} != {c.expectedWidthScale:F2}");

                    var pMain = vfx.PrimaryParticles.main;
                    if (Mathf.Abs(pMain.startSize.constantMin - c.expectedSizeMin) > 0.02f ||
                        Mathf.Abs(pMain.startSize.constantMax - c.expectedSizeMax) > 0.02f)
                    {
                        failures.Add($"[{c.name}] 입자 크기 [{pMain.startSize.constantMin:F2},{pMain.startSize.constantMax:F2}] != [{c.expectedSizeMin:F2},{c.expectedSizeMax:F2}]");
                    }

                    if (vfx.PrimaryParticles.sizeOverLifetime.enabled || vfx.PrimaryParticles.colorOverLifetime.enabled ||
                        vfx.SecondaryParticles.sizeOverLifetime.enabled || vfx.SecondaryParticles.colorOverLifetime.enabled)
                    {
                        failures.Add($"[{c.name}] 화상 입자의 sizeOverLifetime 또는 colorOverLifetime이 꺼지지 않음");
                    }

                    if (vfx.PrimaryRenderer.sortingOrder != 11 || vfx.SecondaryRenderer.sortingOrder != 11 ||
                        vfx.SecondaryRenderer.sortingFudge <= vfx.PrimaryRenderer.sortingFudge)
                    {
                        failures.Add($"[{c.name}] 정렬 순서 불일치 (primary={vfx.PrimaryRenderer.sortingOrder}/{vfx.PrimaryRenderer.sortingFudge}, secondary={vfx.SecondaryRenderer.sortingOrder}/{vfx.SecondaryRenderer.sortingFudge})");
                    }

                    // 사망/비활성/풀 반환 시 두 레이어 모두 정지 및 정리
                    vfx.Stop();
                    if (vfx.PrimaryParticles.isPlaying || vfx.SecondaryParticles.isPlaying || vfx.enabled)
                    {
                        failures.Add($"[{c.name}] Stop 후 입자 정지 실패");
                    }
                }

                // 풀 재사용 확인 (비활성화 -> 재활성화 -> Play -> Stop)
                enemyGo.SetActive(false);
                enemyGo.SetActive(true);
                vfx.Play(sr);
                if (!vfx.PrimaryParticles.isPlaying || !vfx.SecondaryParticles.isPlaying)
                    failures.Add("[풀 재사용] 비활성화 후 재재생 실패");
                vfx.Stop();

                // 저주 프리팹은 보조 레이어를 만들지 않고 기존 크기/페이드 모듈 유지 확인
                if (cursePrefab != null)
                {
                    var curseVfx = Object.Instantiate(cursePrefab, enemyGo.transform, false);
                    curseVfx.Play(sr);
                    if (curseVfx.SecondaryParticles != null)
                        failures.Add("[저주 호환] 저주 프리팹에 보조 입자 레이어가 생성됨");
                    if (!curseVfx.PrimaryParticles.sizeOverLifetime.enabled || !curseVfx.PrimaryParticles.colorOverLifetime.enabled)
                        failures.Add("[저주 호환] 저주 프리팹의 기존 크기/페이드 모듈이 꺼짐");
                    if (Mathf.Abs(curseVfx.CurrentWidthEmissionScale - 1f) > 0.001f)
                        failures.Add($"[저주 호환] 저주 너비 배율이 1이 아님 ({curseVfx.CurrentWidthEmissionScale})");
                    curseVfx.Stop();
                }

                sb.AppendLine("적 크기 3종(0.7u/1.6u/3.2u 보스) 배치·배율·층 순서·Stop·풀 재사용·저주 호환: 검증 완료");
            }
            finally
            {
                Object.DestroyImmediate(root);
                if (dummySprite != null) Object.DestroyImmediate(dummySprite);
                Object.DestroyImmediate(dummyTex);
            }
        }

        private static void CheckObj(SerializedObject so, string prop, Object expected, List<string> failures)
        {
            if (so.FindProperty(prop).objectReferenceValue != expected)
                failures.Add($"[BurnTickVFX] {prop} 불일치");
        }
        private static void CheckFloat(SerializedObject so, string prop, float expected, List<string> failures)
        {
            float v = so.FindProperty(prop).floatValue;
            if (Mathf.Abs(v - expected) > 0.001f) failures.Add($"[BurnTickVFX] {prop}={v} != {expected}");
        }
        private static void CheckInt(SerializedObject so, string prop, int expected, List<string> failures)
        {
            int v = so.FindProperty(prop).intValue;
            if (v != expected) failures.Add($"[BurnTickVFX] {prop}={v} != {expected}");
        }
        private static void CheckBool(SerializedObject so, string prop, bool expected, List<string> failures)
        {
            bool v = so.FindProperty(prop).boolValue;
            if (v != expected) failures.Add($"[BurnTickVFX] {prop}={v} != {expected}");
        }
    }
}
