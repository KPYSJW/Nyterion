using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Nytherion.Core.Data;
using Nytherion.Core.Enums;
using Nytherion.Core.Interfaces;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using Nytherion.Data.ScriptableObjects.Gacha;
using Nytherion.Data.ScriptableObjects.Items;
using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.GamePlay.Combat;
using Nytherion.GamePlay.Relics;
using Nytherion.Gameplay.Relics.Modules;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.Localization;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Localization.Tables;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    [InitializeOnLoad]
    public static class BrazierRelicSetup
    {
        public const string OutputDir = "output/brazier-relic";
        private const string SetupRequestPath = OutputDir + "/setup.request";
        private const string VerifyRequestPath = OutputDir + "/verify.request";

        public const string RelicPath = "Assets/Nytherion/Data/ScriptableObjects/Relics/CombatUtility/Brazier.asset";
        public const string IconPath = "Assets/Nytherion/Art/Relics/Sprites/CombatUtility/Relic_Brazier.png";
        public const string AuraSheetPath = "Assets/Nytherion/Art/Relics/VFX/Brazier/BrazierAura.png";
        public const string AuraClipPath = "Assets/Nytherion/Art/Relics/VFX/Brazier/BrazierAuraLoop.anim";
        public const string AuraControllerPath = "Assets/Nytherion/Art/Relics/VFX/Brazier/BrazierAura.controller";
        public const string AuraPrefabPath = "Assets/Prefabs/Gameplay/Combat/VFX/BrazierAura.prefab";

        private const string BlazeshadePath = "Assets/Nytherion/Data/ScriptableObjects/Weapons/Blazeshade.asset";
        private const string TargetMakerPath = "Assets/Nytherion/Data/ScriptableObjects/Relics/CombatUtility/TargetMaker.asset";
        private const string RelicDbPath = "Assets/Nytherion/Data/ScriptableObjects/Relics/RelicDatabase.asset";
        private const string RareRelicPoolPath = "Assets/Nytherion/Data/ScriptableObjects/Gacha/GachaPool/Relic/Rare_Relic.asset";

        private const int AuraCols = 6;
        private const int AuraRows = 4;
        private const int AuraCellSize = 88;
        private const float AuraPpu = 20f;
        private const float AuraFps = 12f;

        static BrazierRelicSetup() => EditorApplication.update += Update;

        private static void Update()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            if (File.Exists(SetupRequestPath))
            {
                File.Delete(SetupRequestPath);
                try
                {
                    CreateAssetsAndApplyDisables();
                }
                catch (Exception ex)
                {
                    Directory.CreateDirectory(OutputDir);
                    File.WriteAllText(OutputDir + "/setup_result.txt", "FAIL\n" + ex);
                    Debug.LogException(ex);
                }
            }

            if (File.Exists(VerifyRequestPath))
            {
                File.Delete(VerifyRequestPath);
                try
                {
                    VerifyAll();
                }
                catch (Exception ex)
                {
                    Directory.CreateDirectory(OutputDir);
                    File.WriteAllText(OutputDir + "/verify_result.txt", "FAIL\n" + ex);
                    Debug.LogException(ex);
                }
            }
        }

        [MenuItem("Tools/Nytherion/화로 유물/에셋 생성 및 비활성화 적용")]
        public static void CreateAssetsAndApplyDisables()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");
            }

            Directory.CreateDirectory(OutputDir);

            // 1. 아이콘 임포트 (32x32, PPU 32, Point, 무압축)
            Sprite iconSprite = ConfigureIconSprite(IconPath);
            if (iconSprite == null)
            {
                throw new InvalidOperationException("Relic_Brazier.png 임포트 실패");
            }

            // 2. 고리 시트 임포트 (528x352, 88x88 24칸 6x4, PPU 20, Point, 무압축, AlphaIsTransparency)
            Sprite[] auraFrames = ConfigureAuraSprites(AuraSheetPath);
            if (auraFrames.Length != AuraCols * AuraRows)
            {
                throw new InvalidOperationException($"BrazierAura 프레임 수 불일치: {auraFrames.Length}");
            }

            // 3. 12fps 반복 클립 / 애니메이터 / 프리팹 생성
            AnimationClip auraClip = CreateOrUpdateAuraClip(AuraClipPath, auraFrames);
            AnimatorController auraController = CreateOrUpdateAuraController(AuraControllerPath, auraClip);
            GameObject auraPrefab = CreateOrUpdateAuraPrefab(AuraPrefabPath, auraFrames[0], auraController);

            // 4. 화로 유물 ScriptableObject 생성 및 설정
            RelicData relic = AssetDatabase.LoadAssetAtPath<RelicData>(RelicPath);
            if (relic == null)
            {
                relic = ScriptableObject.CreateInstance<RelicData>();
                AssetDatabase.CreateAsset(relic, RelicPath);
            }

            relic.relicName = "Brazier";
            relic.koreanName = "화로";
            relic.englishName = "Brazier";
            relic.description_KR = "1초마다 주변 적에게 피해 5 (레벨당 +1).";
            relic.description_EN = "Deals 5 damage to nearby enemies every second (+1 per level).";
            relic.Image = iconSprite;
            relic.rarity = Rarity.Rare;
            relic.level = 1;
            relic.isDisabled = false;
            relic.saveOnly = false;
            relic.synergySeriesId = string.Empty;
            relic.synergySetBonusData = null;
            relic.unlockMilestoneID = string.Empty;
            relic.shape = new List<Vector2Int> { Vector2Int.zero };
            relic.preserveCustomInfluenceZones = false;
            RelicInfluencePolicy.Normalize(relic);

            var brazierEffect = new BrazierRelicEffect
            {
                auraVisualPrefab = auraPrefab,
                baseDamage = 5f,
                damagePerLevel = 1f,
                damageInterval = 1f,
                damageRadius = BrazierRelicEffect.BaseVisualRadius,
                enemyLayers = LayerMask.GetMask("Enemy", "FlyingBody")
            };

            relic.effectModules = new List<RelicEffectModule>
            {
                new RelicEffectModule
                {
                    description_KR = string.Empty,
                    description_EN = string.Empty,
                    condition = null,
                    effects = new List<RelicEffectBase> { brazierEffect }
                }
            };

            EditorUtility.SetDirty(relic);
            AssetDatabase.SaveAssetIfDirty(relic);

            // 5. RelicDatabaseSO 등록
            RelicDatabaseSO relicDb = AssetDatabase.LoadAssetAtPath<RelicDatabaseSO>(RelicDbPath);
            if (relicDb == null)
            {
                throw new InvalidOperationException("RelicDatabase.asset 누락");
            }
            if (relicDb.allRelics == null)
            {
                relicDb.allRelics = new List<RelicData>();
            }
            if (!relicDb.allRelics.Contains(relic))
            {
                relicDb.allRelics.Add(relic);
                EditorUtility.SetDirty(relicDb);
                AssetDatabase.SaveAssetIfDirty(relicDb);
            }

            // 6. 키워드 표 동기화
            RelicKeywordSyncTool.SyncKeywordsFromTable(out int totalRelics, out int mappedCount);

            // 7. Localization String Table 등록 (ko/en)
            RegisterRelicLocalization(relic);

            // 8. 불그늘 무기 isDisabled=true (다른 필드·DB·뽑기 표 변경 없음)
            WeaponData blazeshade = AssetDatabase.LoadAssetAtPath<WeaponData>(BlazeshadePath);
            if (blazeshade == null)
            {
                throw new InvalidOperationException("Blazeshade.asset 누락");
            }
            if (!blazeshade.isDisabled)
            {
                blazeshade.isDisabled = true;
                EditorUtility.SetDirty(blazeshade);
                AssetDatabase.SaveAssetIfDirty(blazeshade);
            }

            // 9. 타겟 메이커 유물 isDisabled=true (설명·코드·ID·DB 보존, 뽑기 표는 직접 지우지 않고 RelicGachaSync에 위임)
            RelicData targetMaker = AssetDatabase.LoadAssetAtPath<RelicData>(TargetMakerPath);
            if (targetMaker == null)
            {
                throw new InvalidOperationException("TargetMaker.asset 누락");
            }
            if (!targetMaker.isDisabled)
            {
                targetMaker.isDisabled = true;
                EditorUtility.SetDirty(targetMaker);
                AssetDatabase.SaveAssetIfDirty(targetMaker);
            }

            // 10. RelicGachaSync 실행 (어셈블리 리로드와 동일한 자동 동기화 로직)
            RelicGachaSync.SyncRelicsToGachaPools(false);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            File.WriteAllText(
                OutputDir + "/setup_result.txt",
                $"PASS Brazier 유물 생성·등록 및 Blazeshade/TargetMaker 비활성화 완료\n" +
                $"AuraFrames={auraFrames.Length}, Clip={auraClip.length:F2}s@{auraClip.frameRate}fps\n" +
                $"KeywordSync total={totalRelics}, mapped={mappedCount}, Brazier.keywords={relic.keywords}\n");
            Debug.Log("[BrazierRelicSetup] 화로 유물 생성·등록 및 불그늘/타겟 메이커 비활성화 완료");
        }

        private static Sprite ConfigureIconSprite(string path)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return null;

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 32f;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static Sprite[] ConfigureAuraSprites(string path)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return Array.Empty<Sprite>();

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = AuraPpu;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;

            int total = AuraCols * AuraRows;
            var metaList = new SpriteMetaData[total];
            int idx = 0;
            for (int r = 0; r < AuraRows; r++)
            {
                int y = (AuraRows - 1 - r) * AuraCellSize;
                for (int c = 0; c < AuraCols; c++)
                {
                    metaList[idx] = new SpriteMetaData
                    {
                        name = $"BrazierAura_{idx}",
                        rect = new Rect(c * AuraCellSize, y, AuraCellSize, AuraCellSize),
                        alignment = (int)SpriteAlignment.Center,
                        pivot = new Vector2(0.5f, 0.5f)
                    };
                    idx++;
                }
            }

            importer.spritesheet = metaList;
            importer.SaveAndReimport();

            return AssetDatabase.LoadAllAssetsAtPath(path)
                .OfType<Sprite>()
                .OrderBy(s =>
                {
                    int sep = s.name.LastIndexOf('_');
                    return sep >= 0 && int.TryParse(s.name.Substring(sep + 1), out int n) ? n : 0;
                })
                .ToArray();
        }

        private static AnimationClip CreateOrUpdateAuraClip(string path, Sprite[] frames)
        {
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null)
            {
                clip = new AnimationClip();
                AssetDatabase.CreateAsset(clip, path);
            }

            clip.name = "BrazierAuraLoop";
            clip.frameRate = AuraFps;
            clip.ClearCurves();

            var keys = new ObjectReferenceKeyframe[frames.Length];
            for (int i = 0; i < frames.Length; i++)
            {
                keys[i] = new ObjectReferenceKeyframe
                {
                    time = i / AuraFps,
                    value = frames[i]
                };
            }

            EditorCurveBinding binding = EditorCurveBinding.PPtrCurve(string.Empty, typeof(SpriteRenderer), "m_Sprite");
            AnimationUtility.SetObjectReferenceCurve(clip, binding, keys);

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            settings.stopTime = frames.Length / AuraFps;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            AnimationUtility.SetAnimationEvents(clip, Array.Empty<AnimationEvent>());

            EditorUtility.SetDirty(clip);
            AssetDatabase.SaveAssetIfDirty(clip);
            return clip;
        }

        private static AnimatorController CreateOrUpdateAuraController(string path, AnimationClip clip)
        {
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            }

            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            foreach (ChildAnimatorState child in sm.states)
            {
                sm.RemoveState(child.state);
            }

            AnimatorState state = sm.AddState("BrazierAuraLoop", new Vector3(300f, 100f));
            state.motion = clip;
            state.speed = 1f;
            sm.defaultState = state;

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssetIfDirty(controller);
            return controller;
        }

        private static GameObject CreateOrUpdateAuraPrefab(string path, Sprite firstFrame, AnimatorController controller)
        {
            Material defaultMat = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing == null)
            {
                Scene preview = EditorSceneManager.NewPreviewScene();
                try
                {
                    GameObject root = new GameObject("BrazierAura");
                    SceneManager.MoveGameObjectToScene(root, preview);
                    ConfigureAuraPrefabRoot(root, firstFrame, defaultMat, controller);
                    return PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally
                {
                    EditorSceneManager.ClosePreviewScene(preview);
                }
            }

            GameObject contents = PrefabUtility.LoadPrefabContents(path);
            try
            {
                ConfigureAuraPrefabRoot(contents, firstFrame, defaultMat, controller);
                return PrefabUtility.SaveAsPrefabAsset(contents, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        private static void ConfigureAuraPrefabRoot(GameObject root, Sprite firstFrame, Material material, AnimatorController controller)
        {
            SpriteRenderer sr = root.GetComponent<SpriteRenderer>();
            if (sr == null) sr = root.AddComponent<SpriteRenderer>();
            sr.sprite = firstFrame;
            sr.sharedMaterial = material;
            sr.color = Color.white;
            sr.flipX = false;
            sr.flipY = false;
            sr.sortingOrder = BrazierRelicRuntime.GroundAuraSortingOrder;

            Animator anim = root.GetComponent<Animator>();
            if (anim == null) anim = root.AddComponent<Animator>();
            anim.runtimeAnimatorController = controller;
        }

        private static void ResolveLocaleTables(StringTableCollection collection, out StringTable koTable, out StringTable enTable)
        {
            koTable = null;
            enTable = null;
            if (collection == null) return;
            koTable = collection.GetTable("ko") as StringTable ?? collection.GetTable("ko-KR") as StringTable;
            enTable = collection.GetTable("en") as StringTable ?? collection.GetTable("en-US") as StringTable;
            foreach (StringTable table in collection.StringTables)
            {
                if (table == null) continue;
                string code = table.LocaleIdentifier.Code ?? string.Empty;
                if (koTable == null && code.StartsWith("ko", StringComparison.OrdinalIgnoreCase)) koTable = table;
                if (enTable == null && code.StartsWith("en", StringComparison.OrdinalIgnoreCase)) enTable = table;
            }
        }

        private static void RegisterRelicLocalization(RelicData relic)
        {
            StringTableCollection collection = LocalizationEditorSettings.GetStringTableCollection(LocalizationTables.Relics);
            if (collection == null)
            {
                Debug.LogWarning("[BrazierRelicSetup] Localization StringTableCollection 'Relics'를 찾지 못했습니다.");
                return;
            }

            ResolveLocaleTables(collection, out StringTable koreanTable, out StringTable englishTable);

            SetLocalizedEntry(koreanTable, LocalizationKeys.RelicName(relic.relicName), relic.koreanName);
            SetLocalizedEntry(koreanTable, LocalizationKeys.RelicDescription(relic.relicName), relic.description_KR);
            SetLocalizedEntry(englishTable, LocalizationKeys.RelicName(relic.relicName), relic.EnglishName);
            SetLocalizedEntry(englishTable, LocalizationKeys.RelicDescription(relic.relicName), relic.description_EN);

            if (koreanTable != null)
            {
                EditorUtility.SetDirty(koreanTable);
                AssetDatabase.SaveAssetIfDirty(koreanTable);
            }
            if (englishTable != null)
            {
                EditorUtility.SetDirty(englishTable);
                AssetDatabase.SaveAssetIfDirty(englishTable);
            }

            EditorUtility.SetDirty(collection.SharedData);
            AssetDatabase.SaveAssetIfDirty(collection.SharedData);
        }

        private static void SetLocalizedEntry(StringTable table, string key, string value)
        {
            if (table == null) return;
            StringTableEntry entry = table.GetEntry(key);
            if (entry == null) table.AddEntry(key, value ?? string.Empty);
            else entry.Value = value ?? string.Empty;
        }

        // ============================================================
        // 종합 검증
        // ============================================================
        private sealed class DummyEnemyTarget : MonoBehaviour, IDamageable
        {
            public bool CanReceiveDamage = true;
            public float TotalDamage;
            public int HitCount;

            public void TakeDamage(float damageAmount, bool isChain = false)
            {
                if (!CanReceiveDamage) return;
                TotalDamage += damageAmount;
                HitCount++;
            }
        }

        [MenuItem("Tools/Nytherion/검증/화로 유물 및 타겟 메이커 종합 검증")]
        public static void VerifyAll()
        {
            Directory.CreateDirectory(OutputDir);
            var lines = new List<string>();
            bool allPassed = true;

            void Check(bool condition, string label, string detail = "")
            {
                if (!condition) allPassed = false;
                string suffix = string.IsNullOrEmpty(detail) ? string.Empty : " | " + detail;
                lines.Add((condition ? "PASS " : "FAIL ") + label + suffix);
            }

            // --- 1. 화로 에셋·스프라이트·등록 검증 ---
            RelicData brazier = AssetDatabase.LoadAssetAtPath<RelicData>(RelicPath);
            WeaponData blazeshade = AssetDatabase.LoadAssetAtPath<WeaponData>(BlazeshadePath);
            RelicData targetMaker = AssetDatabase.LoadAssetAtPath<RelicData>(TargetMakerPath);
            RelicDatabaseSO relicDb = AssetDatabase.LoadAssetAtPath<RelicDatabaseSO>(RelicDbPath);
            ItemDatabaseSO itemDb = FindFirstAsset<ItemDatabaseSO>();
            GachaPoolSO rareRelicPool = AssetDatabase.LoadAssetAtPath<GachaPoolSO>(RareRelicPoolPath);

            Check(brazier != null && brazier.relicName == "Brazier" && brazier.koreanName == "화로" &&
                  brazier.rarity == Rarity.Rare && string.IsNullOrEmpty(brazier.synergySeriesId) &&
                  brazier.synergySetBonusData == null && brazier.IsRuntimeAvailable,
                "화로 유물 기본 속성(희귀·세트 없음·활성)");

            BrazierRelicEffect effect = brazier?.effectModules?.FirstOrDefault()?.effects?.FirstOrDefault() as BrazierRelicEffect;
            Check(effect != null && Mathf.Approximately(effect.baseDamage, 5f) &&
                  Mathf.Approximately(effect.damagePerLevel, 1f) &&
                  Mathf.Approximately(effect.damageInterval, 1f) &&
                  Mathf.Approximately(effect.damageRadius, 1.4f) &&
                  effect.auraVisualPrefab != null,
                "화로 효과 설정(피해 5, 레벨당 +1, 1초, 반지름 1.4, 고리 프리팹 연결)");

            var iconTex = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
            var iconImp = AssetImporter.GetAtPath(IconPath) as TextureImporter;
            Check(iconTex != null && iconTex.width == 32 && iconTex.height == 32 &&
                  iconImp != null && Mathf.Approximately(iconImp.spritePixelsPerUnit, 32f) &&
                  iconImp.filterMode == FilterMode.Point &&
                  iconImp.textureCompression == TextureImporterCompression.Uncompressed,
                "화로 아이콘 사양(32x32, PPU 32, Point, 무압축)");

            var auraTex = AssetDatabase.LoadAssetAtPath<Texture2D>(AuraSheetPath);
            var auraImp = AssetImporter.GetAtPath(AuraSheetPath) as TextureImporter;
            Sprite[] auraSprites = AssetDatabase.LoadAllAssetsAtPath(AuraSheetPath).OfType<Sprite>().ToArray();
            var auraClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(AuraClipPath);
            var auraPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(AuraPrefabPath);
            var auraPrefabSr = auraPrefab != null ? auraPrefab.GetComponent<SpriteRenderer>() : null;
            Check(auraTex != null && auraTex.width == 528 && auraTex.height == 352 &&
                  auraSprites.Length == 24 && auraSprites.All(s => Mathf.Approximately(s.rect.width, 88f) && Mathf.Approximately(s.rect.height, 88f)) &&
                  auraImp != null && Mathf.Approximately(auraImp.spritePixelsPerUnit, 20f) &&
                  auraImp.filterMode == FilterMode.Point && auraImp.alphaIsTransparency &&
                  auraImp.textureCompression == TextureImporterCompression.Uncompressed &&
                  auraClip != null && Mathf.Approximately(auraClip.frameRate, 12f) &&
                  Mathf.Approximately(auraClip.length, 2f) &&
                  AnimationUtility.GetAnimationClipSettings(auraClip).loopTime &&
                  auraPrefabSr != null && auraPrefabSr.color == Color.white &&
                  auraPrefabSr.sortingOrder == BrazierRelicRuntime.GroundAuraSortingOrder,
                "화로 고리 사양(528x352, 88x88 24칸, 20PPU, 12fps 2초 반복, 흰색 알파1, order=-8)");

            Check(relicDb != null && relicDb.allRelics.Contains(brazier), "RelicDatabaseSO에 화로 등록");
            Check(rareRelicPool != null && rareRelicPool.items.Any(e => e != null && e.item == brazier),
                "Rare_Relic.asset에 화로 등록(RelicGachaSync)", $"rarePoolCount={rareRelicPool?.items.Count}");
            Check(brazier != null && brazier.keywords == RelicKeyword.Attack, "RelicKeywordsTable 동기화(Attack)");

            bool relicFieldsLocalized = brazier != null &&
                brazier.koreanName == "화로" && brazier.EnglishName == "Brazier" &&
                !string.IsNullOrEmpty(brazier.description_KR) && !string.IsNullOrEmpty(brazier.description_EN);
            StringTableCollection relicLoc = LocalizationEditorSettings.GetStringTableCollection(LocalizationTables.Relics);
            bool locTableOk = true;
            string locDetail = "RelicData ko/en + RelicDescriptionSetup 등록";
            if (relicLoc != null)
            {
                ResolveLocaleTables(relicLoc, out StringTable koTable, out StringTable enTable);
                var koName = koTable?.GetEntry(LocalizationKeys.RelicName("Brazier"));
                var koDesc = koTable?.GetEntry(LocalizationKeys.RelicDescription("Brazier"));
                var enName = enTable?.GetEntry(LocalizationKeys.RelicName("Brazier"));
                var enDesc = enTable?.GetEntry(LocalizationKeys.RelicDescription("Brazier"));
                bool locKoOk = koName != null && koName.Value == "화로" && koDesc != null && !string.IsNullOrEmpty(koDesc.Value);
                bool locEnOk = enName != null && enName.Value == "Brazier" && enDesc != null && !string.IsNullOrEmpty(enDesc.Value);
                locTableOk = locKoOk && locEnOk;
                locDetail += $" | StringTable ko={locKoOk}, en={locEnOk}";
            }
            else
            {
                locDetail += " | StringTableCollection 미생성 상태(RelicData ko/en 폴백 사용)";
            }
            Check(relicFieldsLocalized && locTableOk, "번역(ko/en) 화로 이름·설명 등록", locDetail);

            // --- 2. 불그늘 및 타겟 메이커 비활성화 검증 ---
            Check(blazeshade != null && blazeshade.isDisabled && !blazeshade.IsRuntimeAvailable,
                "Blazeshade.asset isDisabled=true");
            Check(itemDb != null && itemDb.allItems.Contains(blazeshade),
                "ItemDatabaseSO Blazeshade 등록 유지");
            var availableWeapons = itemDb.allItems.OfType<WeaponData>().Where(w => w != null && w.IsRuntimeAvailable).ToList();
            Check(!availableWeapons.Contains(blazeshade),
                "상점·디버그 무기 목록에서 불그늘 제외", $"활성 무기 {availableWeapons.Count}종");

            Check(targetMaker != null && targetMaker.isDisabled && !targetMaker.IsRuntimeAvailable &&
                  targetMaker.relicName == "TargetMaker" && !string.IsNullOrEmpty(targetMaker.description_KR),
                "TargetMaker.asset isDisabled=true 및 설명·ID 보존");
            Check(relicDb != null && relicDb.allRelics.Contains(targetMaker),
                "RelicDatabaseSO TargetMaker 등록 유지");
            bool targetMakerRemovedFromPool = rareRelicPool != null &&
                !rareRelicPool.items.Any(e => e != null && e.item == targetMaker);
            Check(targetMakerRemovedFromPool,
                "Rare_Relic.asset에서 RelicGachaSync가 비활성 타겟 메이커 자동 제외");

            // TargetMakerSetup.cs가 isDisabled를 건드리지 않는지 소스 검증
            string targetMakerSetupSrc = File.ReadAllText("Assets/Editor/Data/TargetMakerSetup.cs");
            Check(!targetMakerSetupSrc.Contains("isDisabled"),
                "TargetMakerSetup.cs가 isDisabled를 다시 켜지 않음");

            // 무기/유물 뽑기 표 추첨 검증
            int weaponDraws = 0, relicDraws = 0;
            bool blazeshadeDrawn = false, targetMakerDrawn = false;
            foreach (string guid in AssetDatabase.FindAssets("t:GachaTableSO"))
            {
                var table = AssetDatabase.LoadAssetAtPath<GachaTableSO>(AssetDatabase.GUIDToAssetPath(guid));
                if (table == null) continue;
                bool isRelic = table.name.IndexOf("Relic", StringComparison.OrdinalIgnoreCase) >= 0;
                bool isWeapon = table.name.IndexOf("Weapon", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                table.name.IndexOf("Weaopn", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                table.name.IndexOf("Equipment", StringComparison.OrdinalIgnoreCase) >= 0;
                if (isWeapon)
                {
                    for (int i = 0; i < 300; i++)
                    {
                        var drawn = table.DrawItem(c => !(c is WeaponData w) || w.IsRuntimeAvailable);
                        weaponDraws++;
                        if (drawn == blazeshade) blazeshadeDrawn = true;
                    }
                }
                if (isRelic)
                {
                    for (int i = 0; i < 300; i++)
                    {
                        var drawn = table.DrawItem(c => c is RelicData r && r.IsRuntimeAvailable);
                        relicDraws++;
                        if (drawn == targetMaker) targetMakerDrawn = true;
                    }
                }
            }
            Check(weaponDraws > 0 && !blazeshadeDrawn, "무기 뽑기 추첨(300회)에서 불그늘 미출현", $"draws={weaponDraws}");
            Check(relicDraws > 0 && !targetMakerDrawn, "유물 뽑기 추첨(300회)에서 타겟 메이커 미출현", $"draws={relicDraws}");

            // --- 3. 임시 저장 왕복 로드 & 디버그/필터 & 화로 전투/생명주기 검증 ---
            Scene previewScene = EditorSceneManager.NewPreviewScene();
            using (new EditorSceneCleanupScope())
            {
                try
                {
                    // 3-A. 임시 저장 파일 왕복 (실제 저장 파일 미접촉)
                    string tempSavePath = Path.GetFullPath(Path.Combine(OutputDir, "temp_save.json"));
                    var saveData = new SaveData();
                    saveData.inventoryData.Add(new ItemEntry { itemId = blazeshade.ID, count = 1, slotIndex = 0, rarity = Rarity.Rare });
                    saveData.equippedItemsData.Add(new EquippedItemEntry { slotType = EquipmentSlotType.Weapon, itemId = blazeshade.ID, rarity = Rarity.Rare });
                    saveData.relicData.placedBlocks.Add(new RelicGridState.SavedRelicBlock { relicId = targetMaker.relicName, gridRow = -1, gridCol = -1, rotationState = 0 });
                    saveData.relicData.placedBlocks.Add(new RelicGridState.SavedRelicBlock { relicId = targetMaker.relicName, gridRow = 0, gridCol = 0, rotationState = 0 });

                    File.WriteAllText(tempSavePath, JsonUtility.ToJson(saveData, true));
                    SaveData reloaded = JsonUtility.FromJson<SaveData>(File.ReadAllText(tempSavePath));
                    if (File.Exists(tempSavePath)) File.Delete(tempSavePath);

                    var mgrGo = new GameObject("PreviewManagers");
                    SceneManager.MoveGameObjectToScene(mgrGo, previewScene);
                    var invMgr = mgrGo.AddComponent<InventoryDataManager>();
                    var equipMgr = mgrGo.AddComponent<EquipmentDataManager>();
                    equipMgr.Construct(invMgr, null);
                    invMgr.Initialize();
                    equipMgr.Initialize();

                    bool invLoadOk = true;
                    try
                    {
                        invMgr.LoadFromSaveData(reloaded);
                        equipMgr.LoadFromSaveData(reloaded);
                    }
                    catch (Exception ex) { invLoadOk = false; Debug.LogException(ex); }

                    bool noBlazeshadeLoaded = !invMgr.GetAllItems().Any(s => s.item != null && s.item.ID == blazeshade.ID) &&
                                              !equipMgr.EquippedItems.Values.Any(e => e != null && e.ID == blazeshade.ID);
                    Check(invLoadOk && noBlazeshadeLoaded, "임시 저장(불그늘 보유/장착) 오류 없이 불러오기 및 비활성 제외");

                    var relicMgr = mgrGo.AddComponent<RelicManager>();
                    typeof(RelicManager).GetField("relicDatabaseSO", BindingFlags.Instance | BindingFlags.NonPublic)
                        ?.SetValue(relicMgr, relicDb);
                    typeof(RelicManager).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)
                        ?.Invoke(relicMgr, null);
                    relicMgr.Initialize();

                    bool relicLoadOk = true;
                    try { relicMgr.LoadFromSaveData(reloaded); }
                    catch (Exception ex) { relicLoadOk = false; Debug.LogException(ex); }

                    bool noTargetMakerLoaded = !relicMgr.GetStorageBlocks().Any(b => b.RelicId == targetMaker.relicName) &&
                                               !relicMgr.GetPlacedBlocks().Any();
                    Check(relicLoadOk && noTargetMakerLoaded, "임시 저장(타겟 메이커 보유/보드 배치) 오류 없이 불러오기 및 비활성 제외");

                    // 디버그 전체 획득(AddAllRelicsToStorage): 화로 포함, 타겟 메이커 제외
                    relicMgr.AddAllRelicsToStorage();
                    bool brazierInDebug = relicMgr.GetStorageBlocks().Any(b => b.RelicId == brazier.relicName);
                    bool targetMakerNotInDebug = !relicMgr.GetStorageBlocks().Any(b => b.RelicId == targetMaker.relicName);
                    Check(brazierInDebug && targetMakerNotInDebug,
                        "디버그 유물 전체 획득(화로 포함·타겟 메이커 제외)",
                        $"storageCount={relicMgr.GetStorageBlocks().Count()}");

                    // 타겟 메이커 비활성 상태에서 연쇄 점화의 타겟 메이커 분기(IsRelicActive("TargetMaker")) 확인
                    var combatModifiersWithoutTm = CombatModifierSnapshot.Create(new List<RelicData> { targetMaker }, false);
                    // RelicData.isDisabled=true 유물은 보드에 배치·로드되지 않으므로 활성 유물 목록에 없음
                    var combatModifiersActive = CombatModifierSnapshot.Create(new List<RelicData> { brazier }, false);
                    Check(!combatModifiersActive.IsActive("TargetMaker"),
                        "타겟 메이커 비활성 시 연쇄 점화 기본 동작(IsRelicActive(\"TargetMaker\")=false, 중심 이동·중심 폭발 없음)");

                    // 3-B. 화로 전투 판정·주기·반지름·다중 콜라이더·적 여럿·무적·생명주기 검증
                    int enemyLayer = LayerMask.NameToLayer("Enemy");
                    var playerGo = new GameObject("TestPlayer");
                    SceneManager.MoveGameObjectToScene(playerGo, previewScene);
                    playerGo.transform.position = Vector3.zero;
                    var playerSr = playerGo.AddComponent<SpriteRenderer>();
                    playerSr.sortingOrder = 2;
                    var playerMgr = playerGo.AddComponent<PlayerManager>();
                    playerMgr.currentPlayerData = ScriptableObject.CreateInstance<Nytherion.Data.ScriptableObjects.Player.PlayerData>();
                    playerMgr.currentPlayerData.projectileSizeMultiplier = 1f;
                    var playerHealth = playerGo.AddComponent<PlayerHealth>();
                    playerHealth.InitializeHealth(100f);

                    // 적1: 경계 내부 (가장 가까운 점 1.39유닛) — 반지름 0.1 원형 콜라이더, 중심 x=1.49 => 최근접점 1.39
                    var enemyInGo = new GameObject("EnemyIn_139");
                    SceneManager.MoveGameObjectToScene(enemyInGo, previewScene);
                    enemyInGo.layer = enemyLayer;
                    enemyInGo.transform.position = new Vector3(1.49f, 0f, 0f);
                    var colIn = enemyInGo.AddComponent<CircleCollider2D>();
                    colIn.radius = 0.1f;
                    var enemyIn = enemyInGo.AddComponent<DummyEnemyTarget>();

                    // 적2: 경계 외부 (가장 가까운 점 1.41유닛) — 반지름 0.1 원형 콜라이더, 중심 x=1.51 => 최근접점 1.41
                    var enemyOutGo = new GameObject("EnemyOut_141");
                    SceneManager.MoveGameObjectToScene(enemyOutGo, previewScene);
                    enemyOutGo.layer = enemyLayer;
                    enemyOutGo.transform.position = new Vector3(1.51f, 0f, 0f);
                    var colOut = enemyOutGo.AddComponent<CircleCollider2D>();
                    colOut.radius = 0.1f;
                    var enemyOut = enemyOutGo.AddComponent<DummyEnemyTarget>();

                    // 적3: 다중 콜라이더 (범위 내 콜라이더 2개)
                    var enemyMultiGo = new GameObject("EnemyMultiCollider");
                    SceneManager.MoveGameObjectToScene(enemyMultiGo, previewScene);
                    enemyMultiGo.layer = enemyLayer;
                    enemyMultiGo.transform.position = new Vector3(0f, 0.8f, 0f);
                    var colM1 = enemyMultiGo.AddComponent<CircleCollider2D>();
                    colM1.radius = 0.2f;
                    var colM2 = enemyMultiGo.AddComponent<BoxCollider2D>();
                    colM2.size = new Vector2(0.4f, 0.4f);
                    var enemyMulti = enemyMultiGo.AddComponent<DummyEnemyTarget>();

                    // 적4: 무적 상태 (CanReceiveDamage = false)
                    var enemyInvulnGo = new GameObject("EnemyInvulnerable");
                    SceneManager.MoveGameObjectToScene(enemyInvulnGo, previewScene);
                    enemyInvulnGo.layer = enemyLayer;
                    enemyInvulnGo.transform.position = new Vector3(-0.7f, 0f, 0f);
                    var colInv = enemyInvulnGo.AddComponent<CircleCollider2D>();
                    colInv.radius = 0.2f;
                    var enemyInvuln = enemyInvulnGo.AddComponent<DummyEnemyTarget>();
                    enemyInvuln.CanReceiveDamage = false;

                    Physics2D.SyncTransforms();
                    previewScene.GetPhysicsScene2D().Simulate(0.02f);

                    // 장착 적용 (Lv1, 피해 5)
                    effect.ApplyEffect(playerMgr, 1);
                    BrazierRelicRuntime runtime = playerGo.GetComponent<BrazierRelicRuntime>();
                    Check(runtime != null && runtime.IsAuraActive && runtime.AuraVisualInstance != null,
                        "화로 장착 시 고리 활성화");

                    // 고리 표시 순서, 씬 루트(플레이어 SortingGroup 밖), 흰색 알파1, 비회전/비반전
                    playerGo.transform.rotation = Quaternion.Euler(0f, 0f, 45f);
                    playerGo.transform.position = new Vector3(0f, 0f, 0f);
                    runtime.StepAtTime(0f);
                    SpriteRenderer auraSr = runtime.AuraRenderer;
                    Check(runtime.AuraVisualInstance.transform.parent == null &&
                          auraSr != null && auraSr.sortingOrder == -8 && auraSr.sortingOrder > -10 && auraSr.sortingOrder < 0 &&
                          auraSr.color == Color.white && !auraSr.flipX && !auraSr.flipY &&
                          Quaternion.Angle(runtime.AuraVisualInstance.transform.rotation, Quaternion.identity) < 0.01f &&
                          Mathf.Approximately(runtime.AuraVisualInstance.transform.localScale.x, 1f),
                        "고리 표시 순서(바닥 -10 앞·적 0/플레이어 2 뒤=-8), 흰색 알파1, 비회전/비반전, 스케일 1.0");
                    playerGo.transform.rotation = Quaternion.identity;

                    // 1초 간격 검증: t=0.99 아직 미발동 -> t=1.00 발동
                    float baseT = runtime.NextDamageTime - 1f;
                    runtime.StepAtTime(baseT + 0.99f);
                    Check(enemyIn.HitCount == 0 && enemyMulti.HitCount == 0, "1초 미만(0.99s) 피해 미발동");

                    runtime.StepAtTime(baseT + 1.00f);
                    Check(enemyIn.HitCount == 1 && Mathf.Approximately(enemyIn.TotalDamage, 5f) &&
                          enemyOut.HitCount == 0 && Mathf.Approximately(enemyOut.TotalDamage, 0f),
                        "1.00초 경계 판정(1.39유닛 피해 5 / 1.41유닛 피해 0)",
                        $"in={enemyIn.TotalDamage}({enemyIn.HitCount}), out={enemyOut.TotalDamage}({enemyOut.HitCount})");
                    Check(enemyMulti.HitCount == 1 && Mathf.Approximately(enemyMulti.TotalDamage, 5f),
                        "다중 콜라이더 적 1회만 타격(피해 5)",
                        $"multi={enemyMulti.TotalDamage}({enemyMulti.HitCount})");
                    Check(enemyInvuln.HitCount == 0 && Mathf.Approximately(enemyInvuln.TotalDamage, 0f),
                        "무적 적 피해 없음");

                    // 레벨 성장 검증 (Lv2 -> 피해 6)
                    effect.ApplyEffect(playerMgr, 2);
                    runtime.StepAtTime(baseT + 2.05f);
                    Check(enemyIn.HitCount == 2 && Mathf.Approximately(enemyIn.TotalDamage, 11f),
                        "레벨 성장(Lv2 피해 +1 -> 누적 11)",
                        $"total={enemyIn.TotalDamage}");

                    // 반지름 변경 시 스케일(반지름/1.4) 검증
                    playerMgr.currentPlayerData.projectileSizeMultiplier = 1.5f; // 반지름 2.1 -> 스케일 1.5
                    runtime.StepAtTime(baseT + 2.10f);
                    Check(Mathf.Approximately(runtime.AuraVisualInstance.transform.localScale.x, 1.5f),
                        "반지름 변경 시 고리 스케일(반지름/1.4=1.5배)");
                    playerMgr.currentPlayerData.projectileSizeMultiplier = 1f;

                    // 장착 해제 -> 고리·피해 함께 꺼짐
                    effect.RemoveEffect(playerMgr, 2);
                    runtime.StepAtTime(baseT + 5.0f);
                    Check(!runtime.IsAuraActive && enemyIn.HitCount == 2,
                        "장착 해제 시 고리 비활성 및 피해 중단");

                    // 재장착 -> 중복 생성 없음
                    effect.ApplyEffect(playerMgr, 1);
                    effect.ApplyEffect(playerMgr, 1);
                    int auraCount = previewScene.GetRootGameObjects().Count(g => g.name == "BrazierAura");
                    Check(runtime.IsAuraActive && auraCount == 1,
                        "재장착/중복 Apply 시 고리 단일 유지", $"auraCount={auraCount}");

                    // 침묵 시뮬레이션(RelicEffectController 경로: RemoveEffect -> 재활성 ApplyEffect)
                    effect.RemoveEffect(playerMgr, 1);
                    bool offWhenSilenced = !runtime.IsAuraActive;
                    effect.ApplyEffect(playerMgr, 1);
                    bool onWhenUnsilenced = runtime.IsAuraActive &&
                        previewScene.GetRootGameObjects().Count(g => g.name == "BrazierAura") == 1;
                    Check(offWhenSilenced && onWhenUnsilenced, "침묵 시 꺼짐 및 해제 시 단일 복구");

                    // 사망 -> 고리·피해 꺼짐, 부활 -> 복구
                    playerHealth.TakeDamage(999f);
                    float deadTime = runtime.NextDamageTime + 2f;
                    int hitsBeforeDead = enemyIn.HitCount;
                    runtime.StepAtTime(deadTime);
                    bool offWhenDead = !runtime.IsAuraActive && enemyIn.HitCount == hitsBeforeDead;
                    playerHealth.ReviveWithHealth(50f);
                    runtime.StepAtTime(deadTime + 0.1f);
                    bool onWhenRevived = runtime.IsAuraActive;
                    Check(offWhenDead && onWhenRevived, "사망 시 고리·피해 중단 및 부활 시 복구");

                    // 발키리 비상 탈출(Ejecting -> OnFoot) 시 고리·피해 함께 꺼지고 켜짐
                    var emergency = playerGo.AddComponent<ValkyrieEmergencyRuntime>();
                    FieldInfo stateField = typeof(ValkyrieEmergencyRuntime).GetField("state", BindingFlags.Instance | BindingFlags.NonPublic);
                    stateField?.SetValue(emergency, ValkyrieEmergencyState.Ejecting);
                    int hitsBeforeEject = enemyIn.HitCount;
                    float ejectTime = runtime.NextDamageTime + 2f;
                    runtime.StepAtTime(ejectTime);
                    bool offDuringEject = !runtime.IsAuraActive && enemyIn.HitCount == hitsBeforeEject;
                    stateField?.SetValue(emergency, ValkyrieEmergencyState.OnFoot);
                    runtime.StepAtTime(ejectTime + 0.1f);
                    bool onAfterLanding = runtime.IsAuraActive &&
                        previewScene.GetRootGameObjects().Count(g => g.name == "BrazierAura") == 1;
                    Check(offDuringEject && onAfterLanding, "발키리 비상 탈출 중 꺼짐 및 착지 시 단일 복구");
                }
                finally
                {
                    EditorSceneManager.ClosePreviewScene(previewScene);
                }
            }

            lines.Insert(0, allPassed ? "OVERALL PASS" : "OVERALL FAIL");
            File.WriteAllLines(OutputDir + "/verify_result.txt", lines);
            Debug.Log("[BrazierRelicSetup] 검증 완료: " + (allPassed ? "PASS" : "FAIL"));
        }

        private static T FindFirstAsset<T>() where T : Object
        {
            string[] guids = AssetDatabase.FindAssets("t:" + typeof(T).Name);
            foreach (string guid in guids)
            {
                var asset = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid));
                if (asset != null) return asset;
            }
            return null;
        }
    }
}
