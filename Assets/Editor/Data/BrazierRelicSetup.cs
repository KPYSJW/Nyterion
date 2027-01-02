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
    public static class BrazierRelicSetup
    {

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

        [MenuItem("Tools/Nytherion/화로 유물/에셋 생성 및 비활성화 적용")]
        public static void CreateAssetsAndApplyDisables()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");
            }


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

            Debug.Log($"[BrazierRelicSetup] 화로 유물 생성·등록 및 불그늘/타겟 메이커 비활성화 완료 (total={totalRelics}, mapped={mappedCount})");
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

    }
}
