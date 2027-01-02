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

            Debug.Log("[FrostStreamWeaponSetup] 냉기 방사기 새 그림 적용 완료", data);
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

        [MenuItem("Tools/Nytherion/Frost Stream/냉기 방사 전투 수치 적용")]
        private static void ApplyCombatTuning()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode) return;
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
