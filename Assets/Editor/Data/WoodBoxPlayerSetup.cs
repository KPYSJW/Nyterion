using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.GamePlay.Combat;
using UnityEditor;
using UnityEngine;

namespace Nytherion.Editor
{
    /// <summary>
    /// 나무 상자 플레이어 스프라이트 임포트 설정과 Player/무기 프리팹 참조를 적용합니다.
    /// 메뉴 실행 시에만 동작합니다.
    /// </summary>
    public static class WoodBoxPlayerSetup
    {
        private const string MenuPath = "Tools/Nytherion/캐릭터/나무 상자 플레이어 적용";
        private const string WoodBoxFolder = "Assets/Nytherion/Art/Characters/Player/WoodBox";
        private const string WoodBoxSheetPath = WoodBoxFolder + "/WoodBoxSheet.png";
        private const string DashDustPath = WoodBoxFolder + "/DashDust.png";
        private const string RunDustPath = WoodBoxFolder + "/RunDust.png";
        private const string PivotsJsonPath = @"C:\Users\kyung\Desktop\ArtDrafts\PlayerCharacter\WoodBox_Final\pivots.json";
        private const string AfterimageMatPath = "Assets/Nytherion/Art/Common/Shaders/Mat_DashAfterimage.mat";
        private const string PlayerPrefabPath = "Assets/Prefabs/Gameplay/Characters/Player/Player.prefab";
        private const string WeaponsFolder = "Assets/Prefabs/Gameplay/Combat/Weapons/Generated";

        private static readonly string[] DirectionNames =
        {
            "Down", "DownRight", "Right", "UpRight", "Up", "UpLeft", "Left", "DownLeft"
        };

        private static readonly string[] RowNames =
        {
            "Idle0", "Idle1", "Idle2", "Idle3",
            "Blink",
            "Run0", "Run1", "Run2", "Run3", "Run4", "Run5",
            "Dash0", "Dash1", "Dash2"
        };

        [MenuItem(MenuPath, false)]
        public static void ApplyWoodBoxPlayer()
        {
            ConfigureWoodBoxSheet();
            ConfigureDustSheet(DashDustPath, "DashDust", 48, 48, 6);
            ConfigureDustSheet(RunDustPath, "RunDust", 16, 16, 6);
            AssetDatabase.Refresh();

            ConfigurePlayerPrefab();
            ConfigureMeleeWeaponPrefabs();

            AssetDatabase.SaveAssets();
            Debug.Log("[WoodBoxPlayerSetup] 나무 상자 플레이어 적용을 완료했습니다.");
        }

        private static void ConfigureWoodBoxSheet()
        {
            TextureImporter importer = AssetImporter.GetAtPath(WoodBoxSheetPath) as TextureImporter;
            if (importer == null)
            {
                throw new InvalidOperationException("WoodBoxSheet.png를 찾을 수 없습니다: " + WoodBoxSheetPath);
            }

            ApplyCommonSpriteImportSettings(importer);

            JObject pivotsJson = File.Exists(PivotsJsonPath)
                ? JObject.Parse(File.ReadAllText(PivotsJsonPath))
                : null;

            const int cellSize = 32;
            const int sheetHeight = 448;
            List<SpriteMetaData> metas = new List<SpriteMetaData>(112);

            for (int row = 0; row < RowNames.Length; row++)
            {
                for (int col = 0; col < DirectionNames.Length; col++)
                {
                    string spriteName = $"WoodBox_{RowNames[row]}_{DirectionNames[col]}";
                    int x = col * cellSize;
                    int yTop = row * cellSize;
                    float pivotX = 0.5f;
                    float pivotY = 0.4375f;

                    if (pivotsJson != null && pivotsJson[spriteName] is JObject entry)
                    {
                        x = entry.Value<int>("x");
                        yTop = entry.Value<int>("yTop");
                        pivotX = entry.Value<float>("pivotX");
                        pivotY = entry.Value<float>("pivotY");
                    }
                    else if (row >= 11)
                    {
                        if (col >= 1 && col <= 3) pivotX = 0.53125f;
                        else if (col >= 5 && col <= 7) pivotX = 0.46875f;
                    }

                    int rectY = sheetHeight - yTop - cellSize;
                    metas.Add(new SpriteMetaData
                    {
                        name = spriteName,
                        rect = new Rect(x, rectY, cellSize, cellSize),
                        alignment = (int)SpriteAlignment.Custom,
                        pivot = new Vector2(pivotX, pivotY)
                    });
                }
            }

            importer.spritesheet = metas.ToArray();
            importer.SaveAndReimport();
        }

        private static void ConfigureDustSheet(string assetPath, string prefix, int frameWidth, int frameHeight, int frameCount)
        {
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
            {
                throw new InvalidOperationException("먼지 스프라이트를 찾을 수 없습니다: " + assetPath);
            }

            ApplyCommonSpriteImportSettings(importer);

            SpriteMetaData[] metas = new SpriteMetaData[frameCount];
            for (int i = 0; i < frameCount; i++)
            {
                metas[i] = new SpriteMetaData
                {
                    name = $"{prefix}_{i}",
                    rect = new Rect(i * frameWidth, 0, frameWidth, frameHeight),
                    alignment = (int)SpriteAlignment.Center,
                    pivot = new Vector2(0.5f, 0.5f)
                };
            }

            importer.spritesheet = metas;
            importer.SaveAndReimport();
        }

        private static void ApplyCommonSpriteImportSettings(TextureImporter importer)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = 32f;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.sRGBTexture = true;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;

            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spritePixelsPerUnit = 32f;
            settings.mipmapEnabled = false;
            settings.sRGBTexture = true;
            settings.alphaIsTransparency = true;
            settings.filterMode = FilterMode.Point;
            settings.wrapMode = TextureWrapMode.Clamp;
            importer.SetTextureSettings(settings);
        }

        private static void ConfigurePlayerPrefab()
        {
            Dictionary<string, Sprite> woodSprites = LoadSpritesByName(WoodBoxSheetPath);
            Sprite[] dashDustSprites = LoadOrderedSprites(DashDustPath, "DashDust", 6);
            Sprite[] runDustSprites = LoadOrderedSprites(RunDustPath, "RunDust", 6);

            Sprite[] idle = CollectSpriteGroup(woodSprites, new[] { "Idle0", "Idle1", "Idle2", "Idle3" });
            Sprite[] blink = CollectSpriteGroup(woodSprites, new[] { "Blink" });
            Sprite[] run = CollectSpriteGroup(woodSprites, new[] { "Run0", "Run1", "Run2", "Run3", "Run4", "Run5" });
            Sprite[] dash = CollectSpriteGroup(woodSprites, new[] { "Dash0", "Dash1", "Dash2" });

            GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            try
            {
                PlayerEightDirectionSprite eightDir = root.GetComponent<PlayerEightDirectionSprite>();
                if (eightDir == null) throw new InvalidOperationException("Player.prefab에 PlayerEightDirectionSprite가 없습니다.");

                SerializedObject eightDirSo = new SerializedObject(eightDir);
                SetSpriteArray(eightDirSo.FindProperty("idleSprites"), idle);
                SetSpriteArray(eightDirSo.FindProperty("blinkSprites"), blink);
                SetSpriteArray(eightDirSo.FindProperty("runSprites"), run);
                SetSpriteArray(eightDirSo.FindProperty("dashSprites"), dash);
                eightDirSo.FindProperty("idleFramesPerSecond").floatValue = 4f;
                eightDirSo.FindProperty("runFramesPerSecond").floatValue = 15f;
                eightDirSo.ApplyModifiedPropertiesWithoutUndo();

                DashAfterimageVFX afterimage = root.GetComponent<DashAfterimageVFX>();
                if (afterimage == null) throw new InvalidOperationException("Player.prefab에 DashAfterimageVFX가 없습니다.");

                SerializedObject afterimageSo = new SerializedObject(afterimage);
                afterimageSo.FindProperty("useSpriteSheet").boolValue = false;
                afterimageSo.FindProperty("afterimageSpawnInterval").floatValue = 0.06f;
                afterimageSo.FindProperty("afterimageLifetime").floatValue = 0.26f;

                SerializedProperty colorsProp = afterimageSo.FindProperty("afterimageStageColors");
                Color[] stageColors =
                {
                    new Color(226f / 255f, 216f / 255f, 200f / 255f, 0.62f),
                    new Color(196f / 255f, 184f / 255f, 170f / 255f, 0.46f),
                    new Color(160f / 255f, 150f / 255f, 146f / 255f, 0.32f),
                    new Color(130f / 255f, 124f / 255f, 128f / 255f, 0.18f)
                };
                colorsProp.arraySize = stageColors.Length;
                for (int i = 0; i < stageColors.Length; i++)
                {
                    colorsProp.GetArrayElementAtIndex(i).colorValue = stageColors[i];
                }

                SerializedProperty matProp = afterimageSo.FindProperty("afterimageMaterial");
                if (matProp.objectReferenceValue == null)
                {
                    Material mat = AssetDatabase.LoadAssetAtPath<Material>(AfterimageMatPath);
                    if (mat == null)
                    {
                        Shader shader = Shader.Find("Nytherion/2D/Dash Afterimage");
                        if (shader != null)
                        {
                            mat = new Material(shader);
                            AssetDatabase.CreateAsset(mat, WoodBoxFolder + "/Mat_WoodBoxDashAfterimage.mat");
                        }
                    }
                    matProp.objectReferenceValue = mat;
                }
                afterimageSo.ApplyModifiedPropertiesWithoutUndo();

                PlayerDustVFX dustVfx = root.GetComponent<PlayerDustVFX>();
                if (dustVfx == null) dustVfx = root.AddComponent<PlayerDustVFX>();

                SerializedObject dustSo = new SerializedObject(dustVfx);
                dustSo.FindProperty("sourceRenderer").objectReferenceValue = root.GetComponent<SpriteRenderer>();
                dustSo.FindProperty("rb").objectReferenceValue = root.GetComponent<Rigidbody2D>();
                dustSo.FindProperty("playerController").objectReferenceValue = root.GetComponent<PlayerController>();
                dustSo.FindProperty("eightDirectionSprite").objectReferenceValue = eightDir;
                SetSpriteArray(dustSo.FindProperty("dashDustFrames"), dashDustSprites);
                dustSo.FindProperty("dashDustFrameDuration").floatValue = 0.05f;
                SetSpriteArray(dustSo.FindProperty("runDustFrames"), runDustSprites);
                dustSo.FindProperty("runDustFrameDuration").floatValue = 0.06f;
                dustSo.FindProperty("runDustInterval").floatValue = 0.4f;
                dustSo.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void ConfigureMeleeWeaponPrefabs()
        {
            ConfigureShoulderWeapon(WeaponsFolder + "/GreatSword.prefab", 150f, 12f, new Vector2(11f, 1f));
            ConfigureShoulderWeapon(WeaponsFolder + "/Hammer.prefab", 140f, 18f, new Vector2(0f, 2f));
            ConfigureShoulderWeapon(WeaponsFolder + "/BattleStaff.prefab", 168f, 24f, new Vector2(0f, 1f));
            ConfigureShoulderWeapon(WeaponsFolder + "/Spear.prefab", 168f, 20f, new Vector2(0f, 1f));
            ConfigureLegacyWeapon(WeaponsFolder + "/Gauntlet.prefab");
            ConfigureLegacyWeapon(WeaponsFolder + "/TigerPaw.prefab");
        }

        private static void ConfigureShoulderWeapon(string prefabPath, float angle, float handleDistance, Vector2 position)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                ComboMeleeWeapon weapon = root.GetComponent<ComboMeleeWeapon>();
                SpriteRenderer sr = root.GetComponent<SpriteRenderer>();
                if (weapon == null) throw new InvalidOperationException("ComboMeleeWeapon이 없습니다: " + prefabPath);

                ComputeVisibleBoundsFromSprite(sr != null ? sr.sprite : null, out float leftPx, out float centerYOffsetPx);

                SerializedObject so = new SerializedObject(weapon);
                so.FindProperty("restStyle").enumValueIndex = (int)ComboMeleeWeapon.RestStyle.Shoulder;
                so.FindProperty("restAngle").floatValue = angle;
                so.FindProperty("restHandleDistance").floatValue = handleDistance;
                so.FindProperty("restPosition").vector2Value = position;
                so.FindProperty("restVisibleLeftPx").floatValue = leftPx;
                so.FindProperty("restVisibleCenterYOffsetPx").floatValue = centerYOffsetPx;
                so.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void ConfigureLegacyWeapon(string prefabPath)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                ComboMeleeWeapon weapon = root.GetComponent<ComboMeleeWeapon>();
                if (weapon == null) throw new InvalidOperationException("ComboMeleeWeapon이 없습니다: " + prefabPath);

                SerializedObject so = new SerializedObject(weapon);
                so.FindProperty("restStyle").enumValueIndex = (int)ComboMeleeWeapon.RestStyle.Legacy;
                so.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void ComputeVisibleBoundsFromSprite(Sprite sprite, out float leftPx, out float centerYOffsetPx)
        {
            leftPx = 0f;
            centerYOffsetPx = 0f;
            if (sprite == null || sprite.texture == null) return;

            string assetPath = AssetDatabase.GetAssetPath(sprite.texture);
            if (string.IsNullOrEmpty(assetPath)) return;

            string fullPath = Path.GetFullPath(assetPath);
            if (!File.Exists(fullPath)) return;

            Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!tex.LoadImage(File.ReadAllBytes(fullPath))) return;

                Rect rect = sprite.rect;
                int xStart = Mathf.Clamp(Mathf.RoundToInt(rect.x), 0, tex.width - 1);
                int yStart = Mathf.Clamp(Mathf.RoundToInt(rect.y), 0, tex.height - 1);
                int width = Mathf.Clamp(Mathf.RoundToInt(rect.width), 1, tex.width - xStart);
                int height = Mathf.Clamp(Mathf.RoundToInt(rect.height), 1, tex.height - yStart);

                Color32[] pixels = tex.GetPixels32();
                int minX = width;
                int maxX = -1;
                int minY = height;
                int maxY = -1;

                for (int y = 0; y < height; y++)
                {
                    int rowOffset = (yStart + y) * tex.width + xStart;
                    for (int x = 0; x < width; x++)
                    {
                        if (pixels[rowOffset + x].a == 0) continue;
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                    }
                }

                if (maxX >= minX && maxY >= minY)
                {
                    leftPx = minX;
                    // Unity Texture2D.GetPixels32는 아래가 y=0이므로 (minY + maxY + 1) * 0.5f가 아래 기준 세로 중심입니다.
                    float centerYFromBottom = (minY + maxY + 1) * 0.5f;
                    centerYOffsetPx = centerYFromBottom - sprite.pivot.y;
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tex);
            }
        }

        private static Dictionary<string, Sprite> LoadSpritesByName(string assetPath)
        {
            return AssetDatabase.LoadAllAssetsAtPath(assetPath)
                .OfType<Sprite>()
                .ToDictionary(s => s.name, s => s, StringComparer.Ordinal);
        }

        private static Sprite[] LoadOrderedSprites(string assetPath, string prefix, int count)
        {
            Dictionary<string, Sprite> dict = LoadSpritesByName(assetPath);
            Sprite[] result = new Sprite[count];
            for (int i = 0; i < count; i++)
            {
                string key = $"{prefix}_{i}";
                if (!dict.TryGetValue(key, out Sprite sprite) || sprite == null)
                {
                    throw new InvalidOperationException($"스프라이트를 찾을 수 없습니다: {assetPath} -> {key}");
                }
                result[i] = sprite;
            }
            return result;
        }

        private static Sprite[] CollectSpriteGroup(Dictionary<string, Sprite> dict, string[] rows)
        {
            Sprite[] result = new Sprite[rows.Length * DirectionNames.Length];
            int idx = 0;
            for (int r = 0; r < rows.Length; r++)
            {
                for (int d = 0; d < DirectionNames.Length; d++)
                {
                    string key = $"WoodBox_{rows[r]}_{DirectionNames[d]}";
                    if (!dict.TryGetValue(key, out Sprite sprite) || sprite == null)
                    {
                        throw new InvalidOperationException("스프라이트를 찾을 수 없습니다: " + key);
                    }
                    result[idx++] = sprite;
                }
            }
            return result;
        }

        private static void SetSpriteArray(SerializedProperty prop, Sprite[] sprites)
        {
            prop.arraySize = sprites.Length;
            for (int i = 0; i < sprites.Length; i++)
            {
                prop.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
            }
        }
    }
}
