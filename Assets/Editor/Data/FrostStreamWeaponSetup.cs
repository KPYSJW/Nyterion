using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Nytherion.Core.Enums;
using Nytherion.Core.Interfaces;
using Nytherion.Data.ScriptableObjects.Items;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.GamePlay.Combat;
using Nytherion.GamePlay.Combat.Weapons;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Nytherion.Editor
{
    [InitializeOnLoad]
    public static class FrostStreamWeaponSetup
    {
        private const string WeaponSpriteFolder = "Assets/Nytherion/Art/Combat/Weapons/Sprites/FrostStream";
        private const string WeaponIconFolder = "Assets/Nytherion/Art/Combat/Weapons/Icons/FrostStream";
        private const string SheetPath = "Assets/Nytherion/Art/Combat/VFX/Sprites/Weapons/FrostStream/FrostStream.png";
        private const string StartupSheetPath = "Assets/Nytherion/Art/Combat/VFX/Sprites/Weapons/FrostStream/FrostStreamStart.png";
        private const string EndSheetPath = "Assets/Nytherion/Art/Combat/VFX/Sprites/Weapons/FrostStream/FrostStreamEnd.png";
        private const string HitSheetPath = "Assets/Nytherion/Art/Combat/VFX/Sprites/Weapons/FrostStream/FrostStreamHit.png";
        private const string HitPrefabPath = "Assets/Prefabs/Gameplay/Combat/VFX/FrostStreamHitEffect.prefab";
        private const string PlayerPrefabPath = "Assets/Prefabs/Gameplay/Characters/Player/Player.prefab";
        public const string DataPath = "Assets/Nytherion/Data/ScriptableObjects/Weapons/FrostStream.asset";
        public const string PrefabPath = "Assets/Prefabs/Gameplay/Combat/Weapons/Generated/FrostStream.prefab";
        private const string DatabasePath = "Assets/Nytherion/Data/ScriptableObjects/Items/ItemDatabaseSO.asset";
        private const string Output = "output/frost-stream";

        private const int StreamFrameWidth = 128;
        private const int StreamFrameHeight = 56;
        private const int HitFrameSize = 48;
        private const byte OutlineAlphaThreshold = 120;
        private const int OutlineBinWidth = 8;

        private static readonly Rarity[] TierRarities =
        {
            Rarity.Common,
            Rarity.Uncommon,
            Rarity.Rare,
            Rarity.Epic,
            Rarity.Legendary
        };

        private static readonly string[] TierNames =
        {
            "Common",
            "Uncommon",
            "Rare",
            "Epic",
            "Legendary"
        };

        static FrostStreamWeaponSetup() => EditorApplication.update += Update;

        private static void Update()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists(Output + "/setup.request")) return;
            string request = File.ReadAllText(Output + "/setup.request").Trim();
            File.Delete(Output + "/setup.request");
            try
            {
                if (request == "combat-tuning")
                {
                    ApplyCombatTuning();
                    return;
                }
                Apply();
            }
            catch (Exception error)
            {
                File.WriteAllText(Output + "/setup.txt", "FAIL " + error);
                Debug.LogException(error);
            }
        }

        [MenuItem("Tools/Nytherion/Frost Stream/냉기 방사 무기 생성")]
        public static void Apply()
        {
            Directory.CreateDirectory(Output);
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");
            WeaponData reference = AssetDatabase.LoadAssetAtPath<WeaponData>("Assets/Nytherion/Data/ScriptableObjects/Weapons/Frenzy.asset");
            ItemDatabaseSO database = AssetDatabase.LoadAssetAtPath<ItemDatabaseSO>(DatabasePath);
            if (reference == null || database == null || LayerMask.NameToLayer("Enemy") < 0)
                throw new InvalidOperationException("Frenzy 데이터, 아이템 데이터베이스 또는 Enemy 레이어 누락");

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            string[] databaseLines = File.ReadAllLines(DatabasePath);

            // 1. 등짐/관/멜빵 스프라이트 임포트 설정
            FrostStreamBackpackTierVisual[] backpackTiers = ImportBackpackTierVisuals();
            Sprite frontStrap = ImportSingleSprite($"{WeaponSpriteFolder}/FrostStrap_Front.png", false);
            Sprite sideStrap = ImportSingleSprite($"{WeaponSpriteFolder}/FrostStrap_Side.png", false);

            // 2. 방사 시작(5x1), 반복(8x1), 마무리(6x1), 타격(7x1) 시트 임포트
            Sprite[] frames = ImportFrames(SheetPath, "FrostStream", 8, 1, StreamFrameWidth, StreamFrameHeight,
                centered: false, customOutline: true, requirePhysicsShape: true);
            Sprite[] startupFrames = ImportFrames(StartupSheetPath, "FrostStreamStart", 5, 1, StreamFrameWidth, StreamFrameHeight,
                centered: false, customOutline: true, requirePhysicsShape: true);
            Sprite[] endFrames = ImportFrames(EndSheetPath, "FrostStreamEnd", 6, 1, StreamFrameWidth, StreamFrameHeight,
                centered: false, customOutline: false, requirePhysicsShape: false);
            Sprite[] hitFrames = ImportFrames(HitSheetPath, "FrostStreamHit", 7, 1, HitFrameSize, HitFrameSize,
                centered: true, customOutline: false, requirePhysicsShape: false);

            Sprite frostParticleSource = AssetDatabase.LoadAllAssetsAtPath("Assets/Nytherion/Art/Combat/VFX/Sprites/StatusEffects/ChillStatusSheet.png")
                .OfType<Sprite>().FirstOrDefault(sprite => sprite.name == "ChillStatusSheet_00");
            if (frostParticleSource == null) throw new InvalidOperationException("ChillStatusSheet 첫 프레임 누락");

            Sprite[] activeStreamFrames = startupFrames.Concat(frames).ToArray();
            FrostStreamEmissionFrame[] emissionFrames = BakeEmissionPoints(activeStreamFrames);
            GameObject hitEffect = CreateHitEffect(hitFrames);

            // 3. WeaponData 갱신 (기존 공격력/간격/사거리/uniqueID/등급 그림 유지)
            WeaponData data = AssetDatabase.LoadAssetAtPath<WeaponData>(DataPath);
            if (data == null)
            {
                data = UnityEngine.Object.Instantiate(reference);
                data.name = "FrostStream";
                SerializedObject serialized = new SerializedObject(data);
                serialized.FindProperty("uniqueID").stringValue = Guid.NewGuid().ToString();
                serialized.ApplyModifiedPropertiesWithoutUndo();
                data.damage = 7.5f;
                data.cooldown = 0.4f;
                data.range = 4f;
                data.traits = new List<EquipmentTrait> { EquipmentTrait.Ice };
                data.statModifiers = new List<Nytherion.Core.Data.StatModifier>();
                AssetDatabase.CreateAsset(data, DataPath);
            }

            data.itemName_KR = "냉기 방사기";
            data.itemName_EN = "Frost Stream";
            data.description_KR = "전방으로 냉기를 방사해 범위 안의 적에게 지속적으로 피해를 줍니다.";
            data.description_EN = "Sprays frost forward, repeatedly damaging enemies within the stream.";
            data.visualScale = 0.6f;
            data.visualPositionOffset = new Vector3(-0.28f, -0.15f, 0f);
            data.firePointOffset = new Vector3(0.53f, 0f, 0f);
            data.weaponEffectPrefab = null;
            data.fireEffectPrefab = null;
            data.chargedFireEffectPrefab = null;
            data.chargeEffectPrefab = null;
            data.projectilePrefab = null;
            data.chargedProjectilePrefab = null;
            data.hitEffectPrefab = hitEffect;
            data.animatorController = null;
            data.fireSound = null;
            data.isArchivable = false;

            // 등급별 무기 스프라이트·아이콘 참조 유지/보장
            WeaponTierVisual[] weaponTiers = new WeaponTierVisual[TierNames.Length];
            for (int i = 0; i < TierNames.Length; i++)
            {
                Sprite gunSprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{WeaponSpriteFolder}/FrostStream_{TierNames[i]}.png");
                Sprite gunIcon = AssetDatabase.LoadAssetAtPath<Sprite>($"{WeaponIconFolder}/FrostStream_{TierNames[i]}_Icon.png");
                if (gunSprite == null || gunIcon == null)
                    throw new InvalidOperationException($"냉기 방사기 {TierNames[i]} 등급 무기/아이콘 스프라이트 누락");
                weaponTiers[i] = new WeaponTierVisual
                {
                    rarity = TierRarities[i],
                    weaponSprite = gunSprite,
                    icon = gunIcon
                };
            }
            data.tierVisuals = weaponTiers;
            data.weaponSprite = weaponTiers[0].weaponSprite;
            data.icon = weaponTiers[0].icon;

            // 4. 무기 프리팹 갱신
            bool exists = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null;
            Scene preview = exists ? default : EditorSceneManager.NewPreviewScene();
            GameObject root = exists ? PrefabUtility.LoadPrefabContents(PrefabPath) : new GameObject("FrostStream");
            GameObject prefab;
            try
            {
                if (!exists) SceneManager.MoveGameObjectToScene(root, preview);
                SpriteRenderer renderer = root.GetComponent<SpriteRenderer>();
                if (renderer == null) renderer = root.AddComponent<SpriteRenderer>();
                renderer.sprite = data.weaponSprite;
                renderer.sharedMaterial = reference.weaponPrefab.GetComponent<SpriteRenderer>().sharedMaterial;

                FrostStreamWeapon weapon = root.GetComponent<FrostStreamWeapon>();
                if (weapon == null) weapon = root.AddComponent<FrostStreamWeapon>();
                weapon.weaponData = data;

                Transform firePoint = root.transform.Find("FirePoint");
                if (firePoint == null)
                {
                    firePoint = new GameObject("FirePoint").transform;
                    firePoint.SetParent(root.transform, false);
                }
                firePoint.localPosition = data.firePointOffset;
                weapon.firePoint = firePoint;

                SerializedObject serialized = new SerializedObject(weapon);
                serialized.FindProperty("frostParticleSource").objectReferenceValue = frostParticleSource;
                SerializedProperty emissionArray = serialized.FindProperty("particleEmissionFrames");
                emissionArray.arraySize = emissionFrames.Length;
                for (int i = 0; i < emissionFrames.Length; i++)
                {
                    SerializedProperty entry = emissionArray.GetArrayElementAtIndex(i);
                    entry.FindPropertyRelative("sprite").objectReferenceValue = emissionFrames[i].sprite;
                    SerializedProperty points = entry.FindPropertyRelative("points");
                    points.arraySize = emissionFrames[i].points.Length;
                    for (int j = 0; j < points.arraySize; j++)
                        points.GetArrayElementAtIndex(j).vector2Value = emissionFrames[i].points[j];
                }
                SetSpriteArray(serialized.FindProperty("frames"), frames);
                SetSpriteArray(serialized.FindProperty("startupFrames"), startupFrames);
                SetSpriteArray(serialized.FindProperty("endFrames"), endFrames);
                serialized.FindProperty("enemyLayers").intValue = LayerMask.GetMask("Enemy");
                serialized.ApplyModifiedPropertiesWithoutUndo();

                FrostStreamBackpack backpack = root.GetComponent<FrostStreamBackpack>();
                if (backpack == null) backpack = root.AddComponent<FrostStreamBackpack>();
                SerializedObject backpackSerialized = new SerializedObject(backpack);
                SerializedProperty backpackArray = backpackSerialized.FindProperty("tierVisuals");
                backpackArray.arraySize = backpackTiers.Length;
                for (int i = 0; i < backpackTiers.Length; i++)
                {
                    SerializedProperty elem = backpackArray.GetArrayElementAtIndex(i);
                    elem.FindPropertyRelative("rarity").enumValueIndex = (int)backpackTiers[i].rarity;
                    elem.FindPropertyRelative("backTankSprite").objectReferenceValue = backpackTiers[i].backTankSprite;
                    elem.FindPropertyRelative("sideTankSprite").objectReferenceValue = backpackTiers[i].sideTankSprite;
                    elem.FindPropertyRelative("hoseSprite").objectReferenceValue = backpackTiers[i].hoseSprite;
                }
                backpackSerialized.FindProperty("frontStrapSprite").objectReferenceValue = frontStrap;
                backpackSerialized.FindProperty("sideStrapSprite").objectReferenceValue = sideStrap;
                backpackSerialized.ApplyModifiedPropertiesWithoutUndo();

                prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                if (prefab == null) throw new InvalidOperationException("무기 프리팹 저장 실패");
            }
            finally
            {
                if (exists) PrefabUtility.UnloadPrefabContents(root);
                else EditorSceneManager.ClosePreviewScene(preview);
            }

            data.weaponPrefab = prefab.GetComponent<FrostStreamWeapon>();
            EditorUtility.SetDirty(data);
            if (!database.allItems.Contains(data))
            {
                database.allItems.Add(data);
                EditorUtility.SetDirty(database);
            }
            AssetDatabase.SaveAssets();

            // 기존 Missing 참조가 이번 데이터베이스 저장으로 지워지지 않도록 보존합니다.
            string[] saved = File.ReadAllLines(DatabasePath);
            bool restored = false;
            for (int i = 0; i < Mathf.Min(databaseLines.Length, saved.Length); i++)
            {
                if (!databaseLines[i].StartsWith("  - {fileID: 11400000, guid:") || saved[i] != "  - {fileID: 0}") continue;
                saved[i] = databaseLines[i];
                restored = true;
            }
            if (restored) File.WriteAllLines(DatabasePath, saved);

            // 5. 자동 검증 및 프리뷰 렌더
            VerifyPhysicsOutlines(activeStreamFrames);
            VerifyInertia(frames, startupFrames);
            VerifyResidue(frostParticleSource, emissionFrames[0]);
            VerifyStreamLifecycle(prefab, data, startupFrames, frames, endFrames);
            VerifyBackpack(prefab, data, backpackTiers, frontStrap, sideStrap);
            RenderEquipPreview(prefab, data, frames[0]);

            File.WriteAllText(Output + "/setup.txt",
                "PASS 시작 5프레임 → 반복 8프레임 → 마무리 6프레임 / 왼쪽 총구 / Enemy 윤곽 판정 / 등짐 5등급\n" +
                $"damage={data.damage}, interval={data.cooldown}, range={data.range}, fps=16, visualScale={data.visualScale}, " +
                $"visualOffset={data.visualPositionOffset}, firePointOffset={data.firePointOffset}\n" +
                string.Join("\n", activeStreamFrames.Select(frame => frame.name + ": shapes=" + frame.GetPhysicsShapeCount())));
            Debug.Log("[FrostStreamWeaponSetup] 냉기 방사기 새 그림 적용 및 전체 검증 완료", data);
        }

        private static void SetSpriteArray(SerializedProperty arrayProp, Sprite[] sprites)
        {
            arrayProp.arraySize = sprites.Length;
            for (int i = 0; i < sprites.Length; i++)
                arrayProp.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
        }

        private static FrostStreamBackpackTierVisual[] ImportBackpackTierVisuals()
        {
            FrostStreamBackpackTierVisual[] result = new FrostStreamBackpackTierVisual[TierNames.Length];
            for (int i = 0; i < TierNames.Length; i++)
            {
                string tier = TierNames[i];
                result[i] = new FrostStreamBackpackTierVisual
                {
                    rarity = TierRarities[i],
                    backTankSprite = ImportSingleSprite($"{WeaponSpriteFolder}/FrostTank_Back_{tier}.png", false),
                    sideTankSprite = ImportSingleSprite($"{WeaponSpriteFolder}/FrostTank_Side_{tier}.png", false),
                    hoseSprite = ImportSingleSprite($"{WeaponSpriteFolder}/FrostHose_{tier}.png", true)
                };
            }
            return result;
        }

        private static Sprite ImportSingleSprite(string path, bool isHose)
        {
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                importer = AssetImporter.GetAtPath(path) as TextureImporter;
            }
            if (importer == null) throw new InvalidOperationException("스프라이트 임포터 누락: " + path);

            bool changed = false;
            if (importer.textureType != TextureImporterType.Sprite) { importer.textureType = TextureImporterType.Sprite; changed = true; }
            if (importer.spriteImportMode != SpriteImportMode.Single) { importer.spriteImportMode = SpriteImportMode.Single; changed = true; }
            if (Mathf.Abs(importer.spritePixelsPerUnit - 32f) > 0.001f) { importer.spritePixelsPerUnit = 32f; changed = true; }
            if (importer.filterMode != FilterMode.Point) { importer.filterMode = FilterMode.Point; changed = true; }
            if (importer.textureCompression != TextureImporterCompression.Uncompressed) { importer.textureCompression = TextureImporterCompression.Uncompressed; changed = true; }
            if (importer.mipmapEnabled) { importer.mipmapEnabled = false; changed = true; }
            if (!importer.alphaIsTransparency) { importer.alphaIsTransparency = true; changed = true; }

            TextureWrapMode targetWrap = isHose ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            if (importer.wrapMode != targetWrap) { importer.wrapMode = targetWrap; changed = true; }
            if (isHose && importer.npotScale != TextureImporterNPOTScale.None)
            {
                importer.npotScale = TextureImporterNPOTScale.None;
                changed = true;
            }

            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            if (settings.spriteAlignment != (int)SpriteAlignment.Center)
            {
                settings.spriteAlignment = (int)SpriteAlignment.Center;
                settings.spritePivot = new Vector2(0.5f, 0.5f);
                changed = true;
            }
            if (settings.spriteMeshType != SpriteMeshType.FullRect)
            {
                settings.spriteMeshType = SpriteMeshType.FullRect;
                changed = true;
            }
            if (changed)
            {
                importer.SetTextureSettings(settings);
                importer.SaveAndReimport();
            }

            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null) throw new InvalidOperationException("스프라이트 로드 실패: " + path);
            return sprite;
        }

        private static Sprite[] ImportFrames(string path, string prefix, int columns, int rows,
            int width, int height, bool centered, bool customOutline, bool requirePhysicsShape)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture == null || texture.width != columns * width || texture.height != rows * height)
                throw new InvalidOperationException($"냉기 방사 시트 크기 확인 필요: {path} (expected {columns * width}x{rows * height})");

            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = 32f;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;

            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteGenerateFallbackPhysicsShape = !customOutline && requirePhysicsShape;
            importer.SetTextureSettings(settings);

            SpriteDataProviderFactories factories = new SpriteDataProviderFactories();
            factories.Init();
            ISpriteEditorDataProvider provider = factories.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            SpriteRect[] previous = provider.GetSpriteRects();
            SpriteRect[] rects = new SpriteRect[columns * rows];
            for (int i = 0; i < rects.Length; i++)
            {
                string name = prefix + "_" + i.ToString("D2");
                SpriteRect old = previous.FirstOrDefault(rect => rect.name == name);
                rects[i] = new SpriteRect
                {
                    name = name,
                    rect = new Rect(i % columns * width, rows * height - (i / columns + 1) * height, width, height),
                    alignment = SpriteAlignment.Custom,
                    pivot = new Vector2(centered ? 0.5f : 0f, 0.5f),
                    spriteID = old != null ? old.spriteID : GUID.Generate()
                };
            }
            provider.SetSpriteRects(rects);
            provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(
                rects.Select(rect => new SpriteNameFileIdPair(rect.name, rect.spriteID)));

            if (customOutline)
            {
                ISpritePhysicsOutlineDataProvider outlineProvider = provider.GetDataProvider<ISpritePhysicsOutlineDataProvider>();
                if (outlineProvider == null)
                    throw new InvalidOperationException("ISpritePhysicsOutlineDataProvider 획득 실패: " + path);

                Texture2D readable = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                try
                {
                    if (!readable.LoadImage(File.ReadAllBytes(path)))
                        throw new InvalidOperationException("윤곽 계산용 PNG 읽기 실패: " + path);
                    Color32[] pixels = readable.GetPixels32();
                    for (int i = 0; i < rects.Length; i++)
                    {
                        Vector2[] polygon = BuildSimpleOutlinePolygon(pixels, readable.width, rects[i].rect);
                        if (polygon == null || polygon.Length < 3)
                            throw new InvalidOperationException("유효한 피해 윤곽 생성 실패: " + rects[i].name);
                        outlineProvider.SetOutlines(rects[i].spriteID, new List<Vector2[]> { polygon });
                    }
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(readable);
                }
            }

            provider.Apply();
            importer.SaveAndReimport();

            Sprite[] frames = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().OrderBy(sprite => sprite.name).ToArray();
            if (frames.Length != columns * rows)
                throw new InvalidOperationException("프레임 수 불일치: " + path);
            if (requirePhysicsShape && frames.Any(frame => frame.GetPhysicsShapeCount() == 0))
                throw new InvalidOperationException("이미지 윤곽 판정 생성 실패: " + path);

            return frames;
        }

        private struct OutlineBin
        {
            public float minX;
            public float maxX;
            public float minY;
            public float maxY;
        }

        private static Vector2[] BuildSimpleOutlinePolygon(Color32[] pixels, int texWidth, Rect rect)
        {
            int rectX = Mathf.RoundToInt(rect.x);
            int rectY = Mathf.RoundToInt(rect.y);
            int w = Mathf.RoundToInt(rect.width);
            int h = Mathf.RoundToInt(rect.height);

            List<OutlineBin> bins = new List<OutlineBin>();
            for (int bx = 0; bx < w; bx += OutlineBinWidth)
            {
                int endX = Mathf.Min(w, bx + OutlineBinWidth);
                int minX = int.MaxValue;
                int maxX = int.MinValue;
                int minY = int.MaxValue;
                int maxY = int.MinValue;

                for (int x = bx; x < endX; x++)
                {
                    for (int y = 0; y < h; y++)
                    {
                        byte a = pixels[(rectY + y) * texWidth + (rectX + x)].a;
                        if (a < OutlineAlphaThreshold) continue;
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                    }
                }

                if (minX <= maxX && minY <= maxY)
                {
                    bins.Add(new OutlineBin
                    {
                        minX = minX,
                        maxX = maxX + 1f,
                        minY = minY,
                        maxY = maxY + 1f
                    });
                }
            }

            if (bins.Count == 0) return null;

            float halfW = w * 0.5f;
            float halfH = h * 0.5f;
            List<Vector2> poly = new List<Vector2>();

            if (bins.Count == 1)
            {
                OutlineBin b = bins[0];
                poly.Add(new Vector2(b.minX - halfW, b.maxY - halfH));
                poly.Add(new Vector2(b.maxX - halfW, b.maxY - halfH));
                poly.Add(new Vector2(b.maxX - halfW, b.minY - halfH));
                poly.Add(new Vector2(b.minX - halfW, b.minY - halfH));
                return poly.ToArray();
            }

            float[] xs = new float[bins.Count];
            for (int i = 0; i < bins.Count; i++)
            {
                if (i == 0) xs[i] = bins[i].minX;
                else if (i == bins.Count - 1) xs[i] = bins[i].maxX;
                else xs[i] = (bins[i].minX + bins[i].maxX) * 0.5f;
            }

            // 위쪽 경계(좌 -> 우)
            for (int i = 0; i < bins.Count; i++)
            {
                poly.Add(new Vector2(xs[i] - halfW, bins[i].maxY - halfH));
            }
            // 아래쪽 경계(우 -> 좌)
            for (int i = bins.Count - 1; i >= 0; i--)
            {
                poly.Add(new Vector2(xs[i] - halfW, bins[i].minY - halfH));
            }

            return poly.ToArray();
        }

        private static void VerifyPhysicsOutlines(Sprite[] activeFrames)
        {
            List<string> reportLines = new List<string>();
            List<Vector2> shape = new List<Vector2>();

            foreach (Sprite frame in activeFrames)
            {
                if (frame.GetPhysicsShapeCount() != 1)
                    throw new InvalidOperationException($"단순 다각형 1개여야 함: {frame.name} (count={frame.GetPhysicsShapeCount()})");

                frame.GetPhysicsShape(0, shape);
                if (shape.Count < 3)
                    throw new InvalidOperationException($"피해 윤곽 꼭짓점 부족: {frame.name}");

                if (HasSelfIntersection(shape))
                    throw new InvalidOperationException($"피해 윤곽 자기 교차 감지: {frame.name}");

                float shapeMinX = float.MaxValue, shapeMaxX = float.MinValue;
                float shapeMinY = float.MaxValue, shapeMaxY = float.MinValue;
                for (int i = 0; i < shape.Count; i++)
                {
                    float px = shape[i].x * frame.pixelsPerUnit + frame.pivot.x;
                    float py = shape[i].y * frame.pixelsPerUnit + frame.pivot.y;
                    if (px < shapeMinX) shapeMinX = px;
                    if (px > shapeMaxX) shapeMaxX = px;
                    if (py < shapeMinY) shapeMinY = py;
                    if (py > shapeMaxY) shapeMaxY = py;
                }

                Texture2D readable = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                try
                {
                    string assetPath = AssetDatabase.GetAssetPath(frame.texture);
                    if (!readable.LoadImage(File.ReadAllBytes(assetPath)))
                        throw new InvalidOperationException("윤곽 검증용 PNG 읽기 실패: " + frame.name);
                    Color32[] pixels = readable.GetPixels32();
                    Rect rect = frame.rect;
                    int rectX = Mathf.RoundToInt(rect.x);
                    int rectY = Mathf.RoundToInt(rect.y);
                    int w = Mathf.RoundToInt(rect.width);
                    int h = Mathf.RoundToInt(rect.height);

                    int visMinX = int.MaxValue, visMaxX = int.MinValue;
                    int visMinY = int.MaxValue, visMaxY = int.MinValue;
                    for (int y = 0; y < h; y++)
                    {
                        for (int x = 0; x < w; x++)
                        {
                            if (pixels[(rectY + y) * readable.width + (rectX + x)].a < OutlineAlphaThreshold) continue;
                            if (x < visMinX) visMinX = x;
                            if (x > visMaxX) visMaxX = x;
                            if (y < visMinY) visMinY = y;
                            if (y > visMaxY) visMaxY = y;
                        }
                    }

                    float visLen = visMaxX + 1f - visMinX;
                    float visWidth = visMaxY + 1f - visMinY;
                    float shapeLen = shapeMaxX - shapeMinX;
                    float shapeWidth = shapeMaxY - shapeMinY;

                    if (Mathf.Abs(shapeMinX - visMinX) > 2f || Mathf.Abs(shapeMaxX - (visMaxX + 1f)) > 2f ||
                        Mathf.Abs(shapeMinY - visMinY) > 2f || Mathf.Abs(shapeMaxY - (visMaxY + 1f)) > 2f ||
                        Mathf.Abs(shapeLen - visLen) > 2f || Mathf.Abs(shapeWidth - visWidth) > 2f)
                    {
                        throw new InvalidOperationException(
                            $"피해 윤곽이 보이는 그림과 2px 초과 불일치: {frame.name} " +
                            $"shape=({shapeMinX:F1}..{shapeMaxX:F1}, {shapeMinY:F1}..{shapeMaxY:F1}, len={shapeLen:F1}, w={shapeWidth:F1}) " +
                            $"vis=({visMinX}..{visMaxX + 1}, {visMinY}..{visMaxY + 1}, len={visLen:F1}, w={visWidth:F1})");
                    }

                    reportLines.Add($"{frame.name}: vertices={shape.Count}, len={shapeLen:F1}/{visLen:F1}px, width={shapeWidth:F1}/{visWidth:F1}px");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(readable);
                }
            }

            File.WriteAllText(Output + "/outline-verification.txt",
                $"PASS 시작+반복 {activeFrames.Length}장 피해 윤곽 단순 다각형 1개 / 자기 교차 없음 / 알파 120 영역 폭·길이 2px 이내 일치\n" +
                string.Join("\n", reportLines) + "\n");
        }

        private static bool HasSelfIntersection(List<Vector2> poly)
        {
            int n = poly.Count;
            for (int i = 0; i < n; i++)
            {
                Vector2 a1 = poly[i];
                Vector2 a2 = poly[(i + 1) % n];
                for (int j = i + 2; j < n; j++)
                {
                    if (i == 0 && j == n - 1) continue;
                    Vector2 b1 = poly[j];
                    Vector2 b2 = poly[(j + 1) % n];
                    if (SegmentsProperlyIntersect(a1, a2, b1, b2)) return true;
                }
            }
            return false;
        }

        private static bool SegmentsProperlyIntersect(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            float d1 = Cross(b - a, c - a);
            float d2 = Cross(b - a, d - a);
            float d3 = Cross(d - c, a - c);
            float d4 = Cross(d - c, b - c);
            return ((d1 > 0f && d2 < 0f) || (d1 < 0f && d2 > 0f)) &&
                   ((d3 > 0f && d4 < 0f) || (d3 < 0f && d4 > 0f));
        }

        private static float Cross(Vector2 u, Vector2 v) => u.x * v.y - u.y * v.x;

        private static void VerifyInertia(Sprite[] frames, Sprite[] startupFrames)
        {
            Scene preview = EditorSceneManager.NewPreviewScene();
            GameObject root = new GameObject("냉기 관성 계산 검증");
            SceneManager.MoveGameObjectToScene(root, preview);
            try
            {
                // 실제 런타임처럼 기존 SpriteRenderer가 있는 상태에서 메시를 생성합니다.
                root.AddComponent<SpriteRenderer>();
                PolygonCollider2D collider = root.AddComponent<PolygonCollider2D>();
                collider.enabled = false;
                FrostStreamDeformation bend = root.AddComponent<FrostStreamDeformation>();
                if (!bend.SetVisible(true) || root.GetComponent<MeshFilter>() != null ||
                    root.GetComponentInChildren<MeshRenderer>() == null)
                    throw new InvalidOperationException("스프라이트와 곡선 메시의 분리 생성 실패");
                bend.ResetDirection(Vector2.right);
                bend.Draw(frames[0], Vector2.right, 4f, 0.2f, 65f, 1f / 60f, collider, 0, 0);
                Mesh mesh = root.GetComponentInChildren<MeshFilter>().sharedMesh;
                Vector3[] vertices = mesh.vertices;
                Vector3 tip = (vertices[vertices.Length - 1] + vertices[vertices.Length - 2]) * 0.5f;
                if (Vector2.Distance(tip, Vector2.right * 4f) > 0.001f)
                    throw new InvalidOperationException("초기 직선 길이 불일치");
                Vector2[] previousPhysicsPath = collider.GetPath(0);
                bend.Draw(frames[0], Vector2.up, 4f, 0.2f, 65f, 1f / 60f, collider, 0, 0, 1f, false);
                if (!previousPhysicsPath.SequenceEqual(collider.GetPath(0)))
                    throw new InvalidOperationException("피해 틱 사이에 물리 윤곽이 갱신됨");
                vertices = mesh.vertices;
                Vector3 origin = (vertices[0] + vertices[1]) * 0.5f;
                tip = (vertices[vertices.Length - 1] + vertices[vertices.Length - 2]) * 0.5f;
                if (origin.sqrMagnitude > 0.000001f || tip.x <= 0.1f || tip.y <= 0.1f)
                    throw new InvalidOperationException("총구 고정 또는 끝부분 지연 불일치");
                for (int i = 0; i < 240; i++)
                    bend.Draw(frames[0], Vector2.up, 4f, 0.2f, 65f, 1f / 60f, collider, 0, 0);
                vertices = mesh.vertices;
                tip = (vertices[vertices.Length - 1] + vertices[vertices.Length - 2]) * 0.5f;
                if (Vector2.Distance(tip, Vector2.up * 4f) > 0.01f)
                    throw new InvalidOperationException("조준 정지 후 직선 복귀 실패");
                if (previousPhysicsPath.SequenceEqual(collider.GetPath(0)))
                    throw new InvalidOperationException("피해 틱에 물리 윤곽 갱신 누락");
                foreach (Sprite frame in startupFrames.Concat(frames))
                {
                    bend.Draw(frame, Vector2.up, 4f, 0.2f, 65f, 1f / 60f, collider, 0, 0);
                    if (collider.pathCount != frame.GetPhysicsShapeCount())
                        throw new InvalidOperationException("프레임 전환 시 피해 윤곽 누락: " + frame.name);
                    for (int path = 0; path < collider.pathCount; path++)
                    {
                        foreach (Vector2 point in collider.GetPath(path))
                            if (float.IsNaN(point.x) || float.IsNaN(point.y) || float.IsInfinity(point.x) || float.IsInfinity(point.y))
                                throw new InvalidOperationException("피해 윤곽에 유효하지 않은 좌표: " + frame.name);
                    }
                }
                // 새 widthSign 부호: 오른쪽(+1), 왼쪽(-1) 모두 이미지 위쪽(+y)이 화면 위(+y)로 가고 좌우 대칭이어야 합니다.
                Sprite sample = frames[0];
                Vector2 topPoint = new Vector2(sample.bounds.center.x, sample.bounds.max.y * 0.5f);
                bend.ResetDirection(Vector2.right);
                bend.Draw(sample, Vector2.right, 4f, 0.2f, 65f, 1f / 60f, collider, 0, 0, 1f);
                Vector2 rightPoint = bend.TransformSpritePoint(sample, topPoint, 4f);
                bend.ResetDirection(Vector2.left);
                bend.Draw(sample, Vector2.left, 4f, 0.2f, 65f, 1f / 60f, collider, 0, 0, -1f);
                Vector2 leftPoint = bend.TransformSpritePoint(sample, topPoint, 4f);
                if (rightPoint.y <= 0.1f || leftPoint.y <= 0.1f)
                    throw new InvalidOperationException($"좌우 조준 시 방사 이미지 위쪽이 화면 위로 향하지 않음: rightY={rightPoint.y}, leftY={leftPoint.y}");
                if (Mathf.Abs(rightPoint.y - leftPoint.y) > 0.001f || Mathf.Abs(rightPoint.x + leftPoint.x) > 0.001f)
                    throw new InvalidOperationException("좌우 조준 시 방사 이미지 높이 대칭 불일치");
                File.WriteAllText(Output + "/inertia-verification.txt",
                    "PASS 메시와 스프라이트 공존 / 총구 고정 / 관성 및 직선 복귀 / 13프레임 윤곽 / 좌우 모두 위쪽이 위로 및 대칭 / 피해 틱에만 물리 윤곽 갱신\n");
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
        }

        private sealed class DummyDamageable : MonoBehaviour, IDamageable
        {
            public int HitCount { get; private set; }
            public void TakeDamage(float damage, bool isCritical = false) => HitCount++;
        }

        private static void VerifyStreamLifecycle(GameObject weaponPrefab, WeaponData data,
            Sprite[] startupFrames, Sprite[] loopFrames, Sprite[] endFrames)
        {
            Scene preview = EditorSceneManager.NewPreviewScene();
            try
            {
                GameObject weaponGo = (GameObject)PrefabUtility.InstantiatePrefab(weaponPrefab, preview);
                FrostStreamWeapon weapon = weaponGo.GetComponent<FrostStreamWeapon>();
                weapon.Initialize(data);

                // 적 더미를 총구 앞 사거리 안에 배치 (Enemy 레이어)
                int enemyLayer = LayerMask.NameToLayer("Enemy");
                GameObject enemyGo = new GameObject("검증용 적");
                SceneManager.MoveGameObjectToScene(enemyGo, preview);
                enemyGo.layer = enemyLayer;
                enemyGo.transform.position = new Vector3(2f, 0f, 0f);
                BoxCollider2D enemyCollider = enemyGo.AddComponent<BoxCollider2D>();
                enemyCollider.size = new Vector2(1f, 1f);
                DummyDamageable dummy = enemyGo.AddComponent<DummyDamageable>();

                float frameDt = 1f / 16f;

                // 0. 발사 중이 아닐 때 AttackEnd 호출 안전성
                weapon.SetTestTimeForVerification(1f);
                weapon.AttackEnd();
                weapon.AttackEnd();
                if (weapon.IsFiring || weapon.IsEnding || weapon.IsStreamActive)
                    throw new InvalidOperationException("비발사 중 AttackEnd가 상태를 변경함");

                // 1. 반복 중 놓기 -> 놓은 뒤 피해 0회, 마무리 6장 재생 후 꺼짐
                weapon.SetTestTimeForVerification(2f);
                if (!weapon.CanAttack()) throw new InvalidOperationException("초기 공격 불가");
                weapon.Attack(Vector2.right);
                // 시작 5장 + 반복 2장 진행 (7프레임 = 0.4375s)
                for (int i = 0; i < 7; i++)
                {
                    weapon.SetTestTimeForVerification(2f + i * frameDt + 0.001f);
                    weapon.StepStreamForVerification(frameDt);
                }
                if (!weapon.IsFiring || weapon.CurrentStreamFrame != loopFrames[1])
                    throw new InvalidOperationException("반복 프레임 진입 실패");

                int hitsBeforeRelease = dummy.HitCount;
                float releaseTime = 2f + 7 * frameDt + 0.001f;
                weapon.SetTestTimeForVerification(releaseTime);
                weapon.AttackEnd();
                weapon.AttackEnd(); // 중복 호출 안전
                if (weapon.IsFiring || !weapon.IsEnding)
                    throw new InvalidOperationException("반복 중 AttackEnd 후 마무리 상태 진입 실패");

                for (int i = 0; i < endFrames.Length; i++)
                {
                    weapon.SetTestTimeForVerification(releaseTime + i * frameDt + 0.001f);
                    weapon.StepStreamForVerification(frameDt);
                    if (!weapon.IsStreamActive || weapon.CurrentStreamFrame != endFrames[i])
                        throw new InvalidOperationException($"마무리 프레임 {i} 불일치");
                }
                // 마무리 완료 후 꺼짐
                weapon.SetTestTimeForVerification(releaseTime + endFrames.Length * frameDt + 0.005f);
                weapon.StepStreamForVerification(frameDt);
                if (weapon.IsStreamActive || weapon.IsEnding)
                    throw new InvalidOperationException("마무리 6장 재생 후 방사가 꺼지지 않음");
                if (dummy.HitCount != hitsBeforeRelease)
                    throw new InvalidOperationException($"놓은 뒤 피해 발생: {dummy.HitCount - hitsBeforeRelease}회");

                // 2. 시작 5장 중 놓기 -> 남은 시작 장 피해 없이 마저 재생 후 마무리 6장 재생 후 꺼짐
                weapon.SetTestTimeForVerification(10f);
                if (!weapon.CanAttack()) throw new InvalidOperationException("재공격 불가(시나리오 2)");
                weapon.Attack(Vector2.right);
                weapon.SetTestTimeForVerification(10f + 1 * frameDt + 0.001f); // startup[1]
                weapon.StepStreamForVerification(frameDt);
                if (weapon.CurrentStreamFrame != startupFrames[1])
                    throw new InvalidOperationException("시작 프레임 1 불일치");

                int hitsBeforeStartupRelease = dummy.HitCount;
                weapon.AttackEnd();
                // 남은 시작 프레임 2, 3, 4 재생 확인
                for (int s = 2; s < startupFrames.Length; s++)
                {
                    weapon.SetTestTimeForVerification(10f + s * frameDt + 0.001f);
                    weapon.StepStreamForVerification(frameDt);
                    if (!weapon.IsStreamActive || weapon.CurrentStreamFrame != startupFrames[s])
                        throw new InvalidOperationException($"시작 중 놓기 후 남은 시작 프레임 {s} 불일치");
                }
                // 이어서 마무리 6장 재생 확인
                float startupEndTime = 10f + startupFrames.Length * frameDt;
                for (int e = 0; e < endFrames.Length; e++)
                {
                    weapon.SetTestTimeForVerification(startupEndTime + e * frameDt + 0.001f);
                    weapon.StepStreamForVerification(frameDt);
                    if (!weapon.IsStreamActive || weapon.CurrentStreamFrame != endFrames[e])
                        throw new InvalidOperationException($"시작 중 놓기 후 마무리 프레임 {e} 불일치");
                }
                weapon.SetTestTimeForVerification(startupEndTime + endFrames.Length * frameDt + 0.005f);
                weapon.StepStreamForVerification(frameDt);
                if (weapon.IsStreamActive || weapon.IsEnding)
                    throw new InvalidOperationException("시작 중 놓기 마무리 후 방사가 꺼지지 않음");
                if (dummy.HitCount != hitsBeforeStartupRelease)
                    throw new InvalidOperationException("시작 중 놓기 이후 피해 발생");

                // 3. 마무리 중 재공격 -> CanAttack 허용, 바로 처음(startup[0])부터 재시작
                weapon.SetTestTimeForVerification(20f);
                weapon.Attack(Vector2.right);
                weapon.SetTestTimeForVerification(20f + 8 * frameDt + 0.001f); // 0.5초 (> cooldown 0.4초)
                weapon.StepStreamForVerification(frameDt);
                weapon.AttackEnd();
                weapon.SetTestTimeForVerification(20f + 9 * frameDt + 0.001f);
                weapon.StepStreamForVerification(frameDt);
                if (!weapon.IsEnding) throw new InvalidOperationException("마무리 진입 실패(재공격 테스트)");
                if (!weapon.CanAttack()) throw new InvalidOperationException("마무리 중 CanAttack이 막힘");
                weapon.Attack(Vector2.right);
                weapon.StepStreamForVerification(frameDt);
                if (!weapon.IsFiring || weapon.IsEnding || weapon.CurrentStreamFrame != startupFrames[0])
                    throw new InvalidOperationException("마무리 중 재공격이 처음부터 시작되지 않음");

                // 4. 비활성화(OnDisable) 및 교체(Initialize) 시 마무리 없이 즉시 정리
                weaponGo.SetActive(false);
                InvokePrivateMethod(weapon, "OnDisable");
                if (weapon.IsFiring || weapon.IsEnding || weapon.IsStreamActive)
                    throw new InvalidOperationException("OnDisable 시 즉시 정리 실패");

                weaponGo.SetActive(true);
                weapon.SetTestTimeForVerification(30f);
                weapon.Attack(Vector2.right);
                weapon.StepStreamForVerification(frameDt);
                weapon.Initialize(data);
                if (weapon.IsFiring || weapon.IsEnding || weapon.IsStreamActive)
                    throw new InvalidOperationException("Initialize(무기 교체) 시 즉시 정리 실패");

                UnityEngine.Object.DestroyImmediate(weaponGo);
                File.WriteAllText(Output + "/lifecycle-verification.txt",
                    "PASS 놓은 뒤 피해 0회·마무리 6장 재생 후 꺼짐 / 시작 중 놓기 / 마무리 중 재공격 / 비활성·교체 즉시 정리 / 중복 AttackEnd 안전\n");
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
        }

        private static void VerifyBackpack(GameObject weaponPrefab, WeaponData baseData,
            FrostStreamBackpackTierVisual[] expectedTiers, Sprite frontStrap, Sprite sideStrap)
        {
            GameObject playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            if (playerPrefab == null) throw new InvalidOperationException("Player 프리팹 누락: " + PlayerPrefabPath);

            Scene preview = EditorSceneManager.NewPreviewScene();
            WeaponData runtimeData = UnityEngine.Object.Instantiate(baseData);
            try
            {
                // 1. 미장착 단독 무기에는 등짐 오브젝트를 생성하지 않음
                GameObject standaloneGo = (GameObject)PrefabUtility.InstantiatePrefab(weaponPrefab, preview);
                FrostStreamBackpack standaloneBackpack = standaloneGo.GetComponent<FrostStreamBackpack>();
                standaloneBackpack.SyncVisuals();
                if (standaloneBackpack.HasVisualRoot)
                    throw new InvalidOperationException("미장착 무기에 등짐 오브젝트가 생성됨");
                UnityEngine.Object.DestroyImmediate(standaloneGo);

                // 2. 플레이어 장착 상태에서 8방향 및 5등급 검증
                GameObject playerGo = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab, preview);
                PlayerCombat combat = playerGo.GetComponent<PlayerCombat>();
                PlayerEightDirectionSprite eightDir = playerGo.GetComponent<PlayerEightDirectionSprite>();
                SpriteRenderer bodyRenderer = playerGo.GetComponent<SpriteRenderer>();
                Transform weaponPoint = playerGo.transform.Find("WeaponPoint");
                SetUseSixDirections(eightDir, false);

                GameObject weaponGo = (GameObject)PrefabUtility.InstantiatePrefab(weaponPrefab, preview);
                weaponGo.transform.SetParent(weaponPoint, false);
                weaponGo.transform.localPosition = runtimeData.visualPositionOffset;
                weaponGo.transform.localScale = Vector3.one * runtimeData.visualScale;
                FrostStreamWeapon weapon = weaponGo.GetComponent<FrostStreamWeapon>();
                FrostStreamBackpack backpack = weaponGo.GetComponent<FrostStreamBackpack>();
                combat.currentWeapon = weapon;
                weapon.Initialize(runtimeData);

                int bodyOrder = bodyRenderer.sortingOrder;
                // 8방향별 기대값 검증 (0:아래 1:우하 2:우 3:우상 4:위 5:좌상 6:좌 7:좌하)
                float[] dirAngles = { -90f, -45f, 0f, 45f, 90f, 135f, 180f, -135f };
                Vector2[] expectedTankOffsets =
                {
                    new Vector2(0f, 0.15f),
                    new Vector2(-0.21f, 0.04f),
                    new Vector2(-0.29f, -0.04f),
                    new Vector2(-0.05f, -0.03f),
                    new Vector2(0f, -0.03f),
                    new Vector2(0.05f, -0.03f),
                    new Vector2(0.29f, -0.04f),
                    new Vector2(0.21f, 0.04f)
                };

                for (int d = 0; d < 8; d++)
                {
                    PositionWeaponForAngle(weaponPoint, dirAngles[d]);
                    Vector2 aim = new Vector2(Mathf.Cos(dirAngles[d] * Mathf.Deg2Rad), Mathf.Sin(dirAngles[d] * Mathf.Deg2Rad));
                    SetDirectionIndex(eightDir, d);
                    bodyRenderer.sprite = GetIdleSpriteForDirection(eightDir, d);
                    backpack.SyncVisuals();

                    if (!backpack.IsVisualActive) throw new InvalidOperationException($"방향 {d}에서 등짐이 비활성");

                    bool isLeft = d >= 5;
                    bool isUp = d >= 3 && d <= 5;
                    bool isSide = d == 2 || d == 6;

                    SpriteRenderer tank = backpack.TankRenderer;
                    SpriteRenderer strap = backpack.StrapRenderer;
                    MeshRenderer hose = backpack.HoseRenderer;

                    Sprite expectedTankSprite = isSide ? expectedTiers[0].sideTankSprite : expectedTiers[0].backTankSprite;
                    if (tank.sprite != expectedTankSprite)
                        throw new InvalidOperationException($"방향 {d} 통 그림 불일치");
                    if (tank.flipX != isLeft)
                        throw new InvalidOperationException($"방향 {d} 통 flipX 불일치");
                    Vector2 actualOffset = (Vector2)tank.transform.position - (Vector2)bodyRenderer.bounds.center;
                    if (Vector2.Distance(actualOffset, expectedTankOffsets[d]) > 0.002f)
                        throw new InvalidOperationException($"방향 {d} 통 위치 불일치: {actualOffset} vs {expectedTankOffsets[d]}");
                    int expectedTankOrder = isUp ? bodyOrder + 1 : bodyOrder - 1;
                    if (tank.sortingOrder != expectedTankOrder)
                        throw new InvalidOperationException($"방향 {d} 통 순서 불일치: {tank.sortingOrder} vs {expectedTankOrder}");

                    bool expectStrap = !isUp;
                    if (strap.enabled != expectStrap)
                        throw new InvalidOperationException($"방향 {d} 멜빵 표시 불일치");
                    if (expectStrap)
                    {
                        Sprite expectedStrap = isSide ? sideStrap : frontStrap;
                        if (strap.sprite != expectedStrap || strap.flipX != isLeft || strap.sortingOrder != bodyOrder + 1)
                            throw new InvalidOperationException($"방향 {d} 멜빵 스프라이트/반전/순서 불일치");
                    }

                    bool expectHose = d != 0;
                    if (hose.enabled != expectHose)
                        throw new InvalidOperationException($"방향 {d} 관 표시 불일치");
                    if (expectHose)
                    {
                        int expectedHoseOrder = isUp ? bodyOrder - 2 : bodyOrder + 2;
                        if (hose.sortingOrder != expectedHoseOrder)
                            throw new InvalidOperationException($"방향 {d} 관 순서 불일치: {hose.sortingOrder} vs {expectedHoseOrder}");
                    }
                }

                // 3. 5등급 그림 교체 검증
                SetDirectionIndex(eightDir, 2); // 우 (Side)
                bodyRenderer.sprite = GetIdleSpriteForDirection(eightDir, 2);
                for (int t = 0; t < TierRarities.Length; t++)
                {
                    runtimeData.ApplyRarityStats(TierRarities[t]);
                    weapon.Initialize(runtimeData);
                    backpack.SyncVisuals();
                    if (backpack.TankRenderer.sprite != expectedTiers[t].sideTankSprite)
                        throw new InvalidOperationException($"등급 {TierRarities[t]} Side 통 그림 불일치");
                    MaterialPropertyBlock block = new MaterialPropertyBlock();
                    backpack.HoseRenderer.GetPropertyBlock(block);
                    if (block.GetTexture("_MainTex") != expectedTiers[t].hoseSprite.texture)
                        throw new InvalidOperationException($"등급 {TierRarities[t]} 관 텍스처 불일치");
                }

                // 4. 숨김 조건 (몸 비활성, 알파 0, 탑승 자세) 및 알파 동기화 검증
                bodyRenderer.color = new Color(1f, 1f, 1f, 0.5f);
                backpack.SyncVisuals();
                if (!backpack.IsVisualActive || Mathf.Abs(backpack.TankRenderer.color.a - 0.5f) > 0.01f)
                    throw new InvalidOperationException("몸 알파 동기화 실패");

                bodyRenderer.enabled = false;
                backpack.SyncVisuals();
                if (backpack.IsVisualActive) throw new InvalidOperationException("몸 숨김 시 등짐 미숨김");
                bodyRenderer.enabled = true;

                bodyRenderer.color = new Color(1f, 1f, 1f, 0f);
                backpack.SyncVisuals();
                if (backpack.IsVisualActive) throw new InvalidOperationException("몸 알파 0 시 등짐 미숨김");
                bodyRenderer.color = Color.white;

                eightDir.SetMountPose(weapon, true);
                backpack.SyncVisuals();
                if (backpack.IsVisualActive) throw new InvalidOperationException("탑승 자세 시 등짐 미숨김");
                eightDir.SetMountPose(weapon, false);
                backpack.SyncVisuals();
                if (!backpack.IsVisualActive) throw new InvalidOperationException("탑승 자세 해제 후 등짐 복구 실패");

                // 5. 비활성/파괴 시 정리 검증
                weaponGo.SetActive(false);
                InvokePrivateMethod(backpack, "OnDisable");
                if (backpack.IsVisualActive) throw new InvalidOperationException("무기 비활성 시 등짐 미숨김");
                InvokePrivateMethod(backpack, "OnDestroy");
                UnityEngine.Object.DestroyImmediate(weaponGo);
                if (playerGo.transform.Find("FrostStream 등짐") != null)
                    throw new InvalidOperationException("무기 파괴 후 등짐 오브젝트 누수");

                File.WriteAllText(Output + "/backpack-verification.txt",
                    "PASS 8방향 통·멜빵·관 표시 및 순서 / 5등급 그림 교체 / 몸 숨김·알파·탑승 자세 연동 / 미장착 미생성 / 비활성·파괴 정리\n");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(runtimeData);
                EditorSceneManager.ClosePreviewScene(preview);
            }
        }

        private static void RenderEquipPreview(GameObject weaponPrefab, WeaponData baseData, Sprite loopFrame0)
        {
            GameObject playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            if (playerPrefab == null) throw new InvalidOperationException("Player 프리팹 누락: " + PlayerPrefabPath);

            const int ppu = 160;
            const int cellW = 512;
            const int cellH = 400;
            Rarity[] previewRarities = { Rarity.Legendary, Rarity.Epic, Rarity.Common };
            // 8방향: 우(2), 우상(3), 위(4), 좌상(5), 좌(6), 좌하(7), 아래(0), 우하(1)
            int[] dirOrder = { 2, 3, 4, 5, 6, 7, 0, 1 };
            float[] dirAngles = { 0f, 45f, 90f, 135f, 180f, -135f, -90f, -45f };

            int totalW = cellW * dirOrder.Length;
            int totalH = cellH * previewRarities.Length;

            Scene preview = EditorSceneManager.NewPreviewScene();
            WeaponData runtimeData = UnityEngine.Object.Instantiate(baseData);
            RenderTexture rt = new RenderTexture(cellW, cellH, 24, RenderTextureFormat.ARGB32);
            Texture2D cellTex = new Texture2D(cellW, cellH, TextureFormat.RGBA32, false);
            Texture2D atlas = new Texture2D(totalW, totalH, TextureFormat.RGBA32, false);

            try
            {
                GameObject camGo = new GameObject("PreviewCamera");
                SceneManager.MoveGameObjectToScene(camGo, preview);
                Camera cam = camGo.AddComponent<Camera>();
                cam.scene = preview;
                cam.orthographic = true;
                cam.orthographicSize = (cellH * 0.5f) / ppu;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(58f / 255f, 60f / 255f, 70f / 255f, 1f);
                cam.nearClipPlane = -10f;
                cam.farClipPlane = 10f;
                cam.targetTexture = rt;
                cam.transform.position = new Vector3(0f, 0f, -5f);

                GameObject playerGo = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab, preview);
                playerGo.transform.position = Vector3.zero;
                Transform canvas = playerGo.transform.Find("WorldSpaceCanvas");
                if (canvas != null) canvas.gameObject.SetActive(false);

                PlayerCombat combat = playerGo.GetComponent<PlayerCombat>();
                PlayerEightDirectionSprite eightDir = playerGo.GetComponent<PlayerEightDirectionSprite>();
                SpriteRenderer bodyRenderer = playerGo.GetComponent<SpriteRenderer>();
                Transform weaponPoint = playerGo.transform.Find("WeaponPoint");
                SetUseSixDirections(eightDir, false);

                GameObject weaponGo = (GameObject)PrefabUtility.InstantiatePrefab(weaponPrefab, preview);
                weaponGo.transform.SetParent(weaponPoint, false);
                weaponGo.transform.localPosition = runtimeData.visualPositionOffset;
                weaponGo.transform.localRotation = Quaternion.Euler(0f, 0f, runtimeData.spriteRotationOffset);
                weaponGo.transform.localScale = Vector3.one * runtimeData.visualScale;

                FrostStreamWeapon weapon = weaponGo.GetComponent<FrostStreamWeapon>();
                FrostStreamBackpack backpack = weaponGo.GetComponent<FrostStreamBackpack>();
                SpriteRenderer weaponRenderer = weaponGo.GetComponent<SpriteRenderer>();
                combat.currentWeapon = weapon;

                RenderTexture prevActive = RenderTexture.active;
                try
                {
                    for (int row = 0; row < previewRarities.Length; row++)
                    {
                        runtimeData.ApplyRarityStats(previewRarities[row]);
                        weapon.Initialize(runtimeData);
                        weaponRenderer.sprite = runtimeData.weaponSprite;

                        for (int col = 0; col < dirOrder.Length; col++)
                        {
                            int dirIndex = dirOrder[col];
                            float angle = dirAngles[col];

                            PositionWeaponForAngle(weaponPoint, angle);
                            SetDirectionIndex(eightDir, dirIndex);
                            bodyRenderer.sprite = GetIdleSpriteForDirection(eightDir, dirIndex);

                            // PlayerCombat과 동일한 무기 정렬 순서 적용
                            int weaponOffset = eightDir.ResolveWeaponSortingOffset(weapon, runtimeData.sortingOrderOffset);
                            weaponRenderer.sortingLayerID = bodyRenderer.sortingLayerID;
                            weaponRenderer.sortingOrder = bodyRenderer.sortingOrder + weaponOffset;

                            backpack.SyncVisuals();

                            // 오른쪽(2), 왼쪽(6), 위(4)에서는 실제 컴포넌트 계산으로 방사 반복 1장을 표시
                            bool showStream = dirIndex == 2 || dirIndex == 6 || dirIndex == 4;
                            if (showStream)
                            {
                                float baseTime = 100f + row * 10f + col;
                                weapon.SetTestTimeForVerification(baseTime);
                                weapon.Attack(new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad)));
                                // 시작 5프레임 이후 반복 0번 프레임(loopFrame0) 시점으로 진행
                                weapon.SetTestTimeForVerification(baseTime + 5f / 16f + 0.001f);
                                weapon.StepStreamForVerification(1f / 60f);
                            }
                            else
                            {
                                weapon.Initialize(runtimeData);
                                weaponRenderer.sprite = runtimeData.weaponSprite;
                                backpack.SyncVisuals();
                            }

                            // 방사가 길게 뻗는 방향은 플레이어를 유지하면서 방사가 잘 보이도록 카메라 중심 유지
                            cam.transform.position = new Vector3(0f, 0f, -5f);
                            cam.Render();

                            RenderTexture.active = rt;
                            cellTex.ReadPixels(new Rect(0, 0, cellW, cellH), 0, 0);
                            cellTex.Apply(false, false);

                            // 위쪽 행이 Legendary가 되도록 Y 반전 배치
                            int destY = (previewRarities.Length - 1 - row) * cellH;
                            atlas.SetPixels32(col * cellW, destY, cellW, cellH, cellTex.GetPixels32());

                            if (showStream)
                            {
                                weapon.Initialize(runtimeData);
                                weaponRenderer.sprite = runtimeData.weaponSprite;
                            }
                        }
                    }
                    atlas.Apply(false, false);
                    File.WriteAllBytes(Output + "/equip-preview.png", atlas.EncodeToPNG());
                }
                finally
                {
                    RenderTexture.active = prevActive;
                }

                UnityEngine.Object.DestroyImmediate(weaponGo);
                UnityEngine.Object.DestroyImmediate(playerGo);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(atlas);
                UnityEngine.Object.DestroyImmediate(cellTex);
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
                UnityEngine.Object.DestroyImmediate(runtimeData);
                EditorSceneManager.ClosePreviewScene(preview);
            }
        }

        private static void PositionWeaponForAngle(Transform weaponPoint, float angleDeg)
        {
            const float orbitRadius = 0.5f;
            float rad = angleDeg * Mathf.Deg2Rad;
            Vector3 dir = new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0f);
            weaponPoint.localPosition = dir * orbitRadius;
            weaponPoint.localRotation = Quaternion.Euler(0f, 0f, angleDeg);
            float normalized = Mathf.DeltaAngle(0f, angleDeg);
            weaponPoint.localScale = Mathf.Abs(normalized) > 90f
                ? new Vector3(1f, -1f, 1f)
                : Vector3.one;
        }

        private static void SetUseSixDirections(PlayerEightDirectionSprite eightDir, bool value)
        {
            FieldInfo field = typeof(PlayerEightDirectionSprite).GetField("useSixDirections", BindingFlags.Instance | BindingFlags.NonPublic);
            field?.SetValue(eightDir, value);
        }

        private static void SetDirectionIndex(PlayerEightDirectionSprite eightDir, int index)
        {
            FieldInfo field = typeof(PlayerEightDirectionSprite).GetField("directionIndex", BindingFlags.Instance | BindingFlags.NonPublic);
            field?.SetValue(eightDir, index);
        }

        private static void InvokePrivateMethod(object target, string methodName)
        {
            MethodInfo method = target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (method == null) throw new InvalidOperationException($"메서드 누락: {target.GetType().Name}.{methodName}");
            method.Invoke(target, null);
        }

        private static Sprite GetIdleSpriteForDirection(PlayerEightDirectionSprite eightDir, int index)
        {
            FieldInfo field = typeof(PlayerEightDirectionSprite).GetField("idleSprites", BindingFlags.Instance | BindingFlags.NonPublic);
            Sprite[] sprites = field?.GetValue(eightDir) as Sprite[];
            return sprites != null && index >= 0 && index < sprites.Length ? sprites[index] : null;
        }

        private static FrostStreamEmissionFrame[] BakeEmissionPoints(Sprite[] frames)
        {
            var result = new List<FrostStreamEmissionFrame>();
            foreach (Sprite frame in frames)
            {
                Texture2D readable = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                try
                {
                    // 원본 PNG만 읽어 위치를 굽고, 런타임 텍스처의 Read/Write 설정은 유지합니다.
                    if (!readable.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(frame.texture))))
                        throw new InvalidOperationException("방사 원본 픽셀 읽기 실패: " + frame.name);
                    Color32[] pixels = readable.GetPixels32();
                    Rect rect = frame.rect;
                    var candidates = new List<Vector2>();
                    for (int y = 1; y < (int)rect.height - 1; y++)
                    {
                        for (int x = 1; x < (int)rect.width - 1; x++)
                        {
                            int index = ((int)rect.y + y) * readable.width + (int)rect.x + x;
                            // 가장자리와 투명 구멍을 피하도록 주변 3×3 픽셀도 불투명한 지점을 고릅니다.
                            bool opaque = true;
                            for (int dy = -1; dy <= 1 && opaque; dy++)
                                for (int dx = -1; dx <= 1; dx++)
                                    if (pixels[index + dy * readable.width + dx].a < 200) { opaque = false; break; }
                            if (opaque) candidates.Add((new Vector2(x + 0.5f, y + 0.5f) - frame.pivot) / frame.pixelsPerUnit);
                        }
                    }
                    if (candidates.Count == 0) throw new InvalidOperationException("입자를 생성할 불투명 영역 없음: " + frame.name);
                    int count = Mathf.Min(128, candidates.Count);
                    Vector2[] points = new Vector2[count];
                    for (int i = 0; i < count; i++) points[i] = candidates[(int)((i + 0.5f) * candidates.Count / count)];
                    result.Add(new FrostStreamEmissionFrame { sprite = frame, points = points });
                }
                finally { UnityEngine.Object.DestroyImmediate(readable); }
            }
            return result.ToArray();
        }

        private static void VerifyResidue(Sprite sourceSprite, FrostStreamEmissionFrame emissionFrame)
        {
            Scene preview = EditorSceneManager.NewPreviewScene();
            GameObject root = new GameObject("서리 입자 수명 검증");
            SceneManager.MoveGameObjectToScene(root, preview);
            GameObject source = new GameObject("검증용 방사 윤곽");
            SceneManager.MoveGameObjectToScene(source, preview);
            UnityEngine.Random.State randomState = UnityEngine.Random.state;
            try
            {
                PolygonCollider2D collider = source.AddComponent<PolygonCollider2D>();
                collider.enabled = false;
                collider.SetPath(0, new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up });
                FrostStreamResidue residue = root.AddComponent<FrostStreamResidue>();
                residue.Initialize(sourceSprite);
                source.transform.position = new Vector3(3f, 2f, 0f);
                residue.EmitFrom(source.transform, emissionFrame.sprite, emissionFrame.points, null,
                    4f, Vector2.right, 35f, 32f, 0.75f, 1f, 0.1f, 0, 0);
                ParticleSystem particles = root.GetComponent<ParticleSystem>();
                ParticleSystem.TextureSheetAnimationModule animation = particles.textureSheetAnimation;
                if (animation.spriteCount != 3 || animation.GetSprite(0).texture != sourceSprite.texture)
                    throw new InvalidOperationException("ChillStatusSheet 눈 결정 3종 연결 실패");
                int count = particles.particleCount;
                if (count == 0 || particles.main.simulationSpace != ParticleSystemSimulationSpace.World ||
                    root.GetComponents<Collider2D>().Length != 0)
                    throw new InvalidOperationException("월드 공간 서리 입자 생성 또는 비전투 효과 설정 실패");
                ParticleSystem.Particle[] emitted = new ParticleSystem.Particle[count];
                particles.GetParticles(emitted);
                foreach (ParticleSystem.Particle particle in emitted)
                {
                    Vector2 local = source.transform.InverseTransformPoint(particle.position);
                    if (!emissionFrame.points.Any(point => Vector2.Distance(point, local) < 0.0001f) ||
                        Vector2.Angle(Vector2.right, particle.velocity) > 35.001f)
                        throw new InvalidOperationException("이미지 내부 생성 또는 전방 부채꼴 방향 검증 실패");
                }
                if (root.GetComponent<ParticleSystemRenderer>().sortingOrder != 0)
                    throw new InvalidOperationException("방사 이미지 아래 입자 정렬 실패");
                residue.Release();
                if (particles.particleCount != count)
                    throw new InvalidOperationException("발사 종료 시 남은 서리 입자가 즉시 지워짐");
                particles.Simulate(1.5f, true, false, false);
                if (particles.particleCount != 0)
                    throw new InvalidOperationException("서리 입자 수명 종료 후 소멸 실패");
                File.WriteAllText(Output + "/residue-verification.txt",
                    "PASS ChillStatusSheet 눈 결정 3종 / 불투명 픽셀 내부 생성 / 전방 ±35도 부채꼴 / 방사 이미지 아래 정렬 / 월드 공간 유지 / 방사 종료 후 잔존 및 소멸\n");
            }
            finally
            {
                UnityEngine.Random.state = randomState;
                EditorSceneManager.ClosePreviewScene(preview);
            }
        }

        private static void ApplyCombatTuning()
        {
            WeaponData data = AssetDatabase.LoadAssetAtPath<WeaponData>(DataPath);
            if (data == null) throw new InvalidOperationException("냉기 방사 무기 데이터 누락");
            GameObject root = PrefabUtility.LoadPrefabContents(HitPrefabPath);
            try
            {
                root.transform.localScale = Vector3.one;
                if (PrefabUtility.SaveAsPrefabAsset(root, HitPrefabPath) == null)
                    throw new InvalidOperationException("타격 이펙트 크기 저장 실패");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            data.cooldown = 0.4f;
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
            Vector3 scale = AssetDatabase.LoadAssetAtPath<GameObject>(HitPrefabPath).transform.localScale;
            if (Mathf.Abs(scale.x - 1f) > 0.0001f || Mathf.Abs(scale.y - 1f) > 0.0001f ||
                Mathf.Abs(data.cooldown - 0.4f) > 0.0001f)
                throw new InvalidOperationException("타격 크기 또는 공격 간격 저장값 불일치");
            File.WriteAllText(Output + "/combat-tuning.txt", "PASS 타격 이펙트 크기 1.0배 / 피해 간격 0.4초\n");
        }

        private static GameObject CreateHitEffect(Sprite[] frames)
        {
            const string folder = "Assets/Nytherion/Art/Combat/VFX/Animations/FrostStreamHit";
            if (!AssetDatabase.IsValidFolder(folder))
                AssetDatabase.CreateFolder("Assets/Nytherion/Art/Combat/VFX/Animations", "FrostStreamHit");
            string clipPath = folder + "/FrostStreamHit.anim";
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            if (clip == null)
            {
                clip = new AnimationClip { name = "FrostStreamHit", frameRate = 20f };
                AssetDatabase.CreateAsset(clip, clipPath);
            }
            else
            {
                clip.frameRate = 20f;
            }
            ObjectReferenceKeyframe[] keys = new ObjectReferenceKeyframe[frames.Length + 1];
            for (int i = 0; i < frames.Length; i++)
                keys[i] = new ObjectReferenceKeyframe { time = i / clip.frameRate, value = frames[i] };
            float duration = frames.Length / clip.frameRate;
            keys[frames.Length] = new ObjectReferenceKeyframe { time = duration, value = null };
            AnimationUtility.SetObjectReferenceCurve(clip,
                EditorCurveBinding.PPtrCurve(string.Empty, typeof(SpriteRenderer), "m_Sprite"), keys);
            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = false;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            AnimationUtility.SetAnimationEvents(clip, new[] { new AnimationEvent
            {
                time = duration, functionName = "AnimationFinished"
            } });
            EditorUtility.SetDirty(clip);

            string controllerPath = folder + "/FrostStreamHit.controller";
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
            if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            AnimatorState state = machine.states.FirstOrDefault(child => child.state.name == "FrostStreamHit").state;
            if (state == null) state = machine.AddState("FrostStreamHit");
            state.motion = clip;
            machine.defaultState = state;
            EditorUtility.SetDirty(controller);

            bool exists = AssetDatabase.LoadAssetAtPath<GameObject>(HitPrefabPath) != null;
            Scene preview = exists ? default : EditorSceneManager.NewPreviewScene();
            GameObject root = exists ? PrefabUtility.LoadPrefabContents(HitPrefabPath) : new GameObject("FrostStreamHitEffect");
            try
            {
                if (!exists) SceneManager.MoveGameObjectToScene(root, preview);
                // 새 48px(1.5유닛) 타격 스프라이트가 원본 크기로 표시되도록 1.0으로 맞춥니다.
                root.transform.localScale = Vector3.one;

                SpriteRenderer renderer = root.GetComponent<SpriteRenderer>();
                if (renderer == null) renderer = root.AddComponent<SpriteRenderer>();
                renderer.sprite = frames[0];
                renderer.sortingOrder = WeaponVFXHelper.HitEffectSortingOrder;
                Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
                string materialPath = folder + "/FrostStreamHit.mat";
                Material material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
                if (material == null)
                {
                    material = new Material(shader);
                    AssetDatabase.CreateAsset(material, materialPath);
                }
                renderer.sharedMaterial = material;
                Animator animator = root.GetComponent<Animator>();
                if (animator == null) animator = root.AddComponent<Animator>();
                animator.runtimeAnimatorController = controller;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                PooledVFXAnimationEvent lifetime = root.GetComponent<PooledVFXAnimationEvent>();
                if (lifetime == null) lifetime = root.AddComponent<PooledVFXAnimationEvent>();
                SerializedObject serialized = new SerializedObject(lifetime);
                serialized.FindProperty("poolTag").stringValue = "FrostStreamHitEffect";
                serialized.ApplyModifiedPropertiesWithoutUndo();
                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, HitPrefabPath);
                if (prefab == null || AnimationUtility.GetAnimationEvents(clip).Length != 1 ||
                    AnimationUtility.GetAnimationClipSettings(clip).loopTime ||
                    Mathf.Abs(prefab.transform.localScale.x - 1f) > 0.0001f)
                    throw new InvalidOperationException("냉기 타격 프리팹 또는 종료 이벤트 연결 실패");
                File.WriteAllText(Output + "/hit-verification.txt",
                    $"PASS 타격 시트 {frames.Length}프레임 / {clip.frameRate}fps / {duration:F2}초 단발 / localScale 1.0 / 종료 시 풀 반환 이벤트\n");
                return prefab;
            }
            finally
            {
                if (exists) PrefabUtility.UnloadPrefabContents(root);
                else EditorSceneManager.ClosePreviewScene(preview);
            }
        }
    }
}
