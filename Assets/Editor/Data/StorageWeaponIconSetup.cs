using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Nytherion.Core.Enums;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.UI.Components;
using Nytherion.UI.Inventory;
using Nytherion.UI.Inventory.Utils;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    /// <summary>
    /// 보관함·분해·툴팁·끌기 전용 무기 아이콘(두꺼운 외곽선) 임포트·연결 및 산군 수정 스프라이트 검증 도구.
    /// </summary>
    [InitializeOnLoad]
    public static class StorageWeaponIconSetup
    {
        public const string OutputDir = "output/storage-icon";
        public const string ApplyRequestPath = OutputDir + "/apply.request";
        public const string VerifyRequestPath = OutputDir + "/verify.request";
        public const string ResultPath = OutputDir + "/result.txt";

        private const string StorageIconsRoot = "Assets/Nytherion/Art/Combat/Weapons/Icons/Storage";
        private const string WeaponsRoot = "Assets/Nytherion/Data/ScriptableObjects/Weapons";
        private const string TigerHeldPath = "Assets/Nytherion/Art/Combat/Weapons/Sprites/TigerPaw/TigerPaw.png";
        private const string TigerBodyPath = "Assets/Nytherion/Art/Combat/Weapons/Sprites/TigerPaw/TigerPawBody.png";
        private const string TigerIconPath = "Assets/Nytherion/Art/Combat/Weapons/Icons/TigerPaw/TigerPaw_Icon.png";

        static StorageWeaponIconSetup() => EditorApplication.update += Update;

        private static void Update()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            if (File.Exists(ApplyRequestPath))
            {
                File.Delete(ApplyRequestPath);
                try
                {
                    ApplyAndVerify();
                }
                catch (Exception ex)
                {
                    Directory.CreateDirectory(OutputDir);
                    File.WriteAllText(ResultPath, "RESULT: FAIL\nEXCEPTION: " + ex, Encoding.UTF8);
                    Debug.LogException(ex);
                }
                return;
            }

            if (File.Exists(VerifyRequestPath))
            {
                File.Delete(VerifyRequestPath);
                try
                {
                    VerifyOnly();
                }
                catch (Exception ex)
                {
                    Directory.CreateDirectory(OutputDir);
                    File.WriteAllText(ResultPath, "RESULT: FAIL\nEXCEPTION: " + ex, Encoding.UTF8);
                    Debug.LogException(ex);
                }
            }
        }

        [MenuItem("Tools/Nytherion/Inventory/보관함 무기 아이콘 적용 및 검증")]
        public static void ApplyAndVerify()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");

            Directory.CreateDirectory(OutputDir);
            Dictionary<string, Sprite> storageSprites = ConfigureAndLoadStorageIcons();
            int updatedWeapons = AssignStorageIconsToAllWeapons(storageSprites);
            AssetDatabase.SaveAssets();
            RunVerification(storageSprites, updatedWeapons);
        }

        [MenuItem("Tools/Nytherion/Inventory/보관함 무기 아이콘 검증만 실행")]
        public static void VerifyOnly()
        {
            Directory.CreateDirectory(OutputDir);
            Dictionary<string, Sprite> storageSprites = LoadStorageIconsOnly();
            RunVerification(storageSprites, 0);
        }

        private static Dictionary<string, Sprite> ConfigureAndLoadStorageIcons()
        {
            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { StorageIconsRoot });
            var toReimport = new List<string>();

            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (string guid in guids)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (!path.EndsWith("_StorageIcon.png", StringComparison.OrdinalIgnoreCase)) continue;

                    var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                    if (importer == null) continue;

                    var settings = new TextureImporterSettings();
                    importer.ReadTextureSettings(settings);

                    bool dirty = importer.textureType != TextureImporterType.Sprite ||
                                 importer.spriteImportMode != SpriteImportMode.Single ||
                                 !Mathf.Approximately(importer.spritePixelsPerUnit, 32f) ||
                                 importer.filterMode != FilterMode.Point ||
                                 importer.textureCompression != TextureImporterCompression.Uncompressed ||
                                 importer.mipmapEnabled ||
                                 !importer.alphaIsTransparency ||
                                 importer.wrapMode != TextureWrapMode.Clamp ||
                                 settings.spriteMeshType != SpriteMeshType.FullRect;

                    if (dirty)
                    {
                        importer.textureType = TextureImporterType.Sprite;
                        importer.spriteImportMode = SpriteImportMode.Single;
                        importer.spritePixelsPerUnit = 32f;
                        importer.filterMode = FilterMode.Point;
                        importer.textureCompression = TextureImporterCompression.Uncompressed;
                        importer.mipmapEnabled = false;
                        importer.alphaIsTransparency = true;
                        importer.wrapMode = TextureWrapMode.Clamp;
                        importer.ReadTextureSettings(settings);
                        settings.spriteMeshType = SpriteMeshType.FullRect;
                        importer.SetTextureSettings(settings);
                        toReimport.Add(path);
                    }
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }

            foreach (string path in toReimport)
            {
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            }

            return LoadStorageIconsOnly();
        }

        private static Dictionary<string, Sprite> LoadStorageIconsOnly()
        {
            var dict = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
            string[] guids = AssetDatabase.FindAssets("t:Sprite", new[] { StorageIconsRoot });
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                Sprite sp = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sp != null) dict[sp.name] = sp;
            }
            return dict;
        }

        private static Sprite ResolveStorageSprite(Sprite originalIcon, WeaponData weapon, Dictionary<string, Sprite> storageSprites)
        {
            if (weapon != null && string.Equals(weapon.name, "ValkyrieEmergencyPistol", StringComparison.OrdinalIgnoreCase))
            {
                if (storageSprites.TryGetValue("Valkyrie_EmergencyPistol_StorageIcon", out Sprite pistolSp))
                    return pistolSp;
            }

            if (originalIcon == null) return null;
            string name = originalIcon.name;

            if (name.EndsWith("_Icon", StringComparison.OrdinalIgnoreCase))
            {
                string candidate = name.Substring(0, name.Length - "_Icon".Length) + "_StorageIcon";
                if (storageSprites.TryGetValue(candidate, out Sprite sp)) return sp;
            }

            if (storageSprites.TryGetValue(name + "_StorageIcon", out Sprite directSp))
                return directSp;

            return null;
        }

        private static int AssignStorageIconsToAllWeapons(Dictionary<string, Sprite> storageSprites)
        {
            WeaponData[] weapons = LoadAllWeapons();
            int updated = 0;

            foreach (WeaponData weapon in weapons)
            {
                if (weapon.isDisabled) continue;

                bool changed = false;

                Sprite baseStorage = ResolveStorageSprite(weapon.icon, weapon, storageSprites);
                if (baseStorage != null && weapon.storageIcon != baseStorage)
                {
                    weapon.storageIcon = baseStorage;
                    changed = true;
                }

                if (weapon.tierVisuals != null && weapon.tierVisuals.Length > 0)
                {
                    for (int i = 0; i < weapon.tierVisuals.Length; i++)
                    {
                        Sprite srcIcon = weapon.tierVisuals[i].icon != null ? weapon.tierVisuals[i].icon : weapon.icon;
                        Sprite tierStorage = ResolveStorageSprite(srcIcon, weapon, storageSprites);
                        if (tierStorage != null && weapon.tierVisuals[i].storageIcon != tierStorage)
                        {
                            WeaponTierVisual v = weapon.tierVisuals[i];
                            v.storageIcon = tierStorage;
                            weapon.tierVisuals[i] = v;
                            changed = true;
                        }
                    }
                }

                if (weapon.rarityIcons != null && weapon.rarityIcons.Length > 0)
                {
                    Sprite[] nextRarityStorage = new Sprite[weapon.rarityIcons.Length];
                    bool anyMatched = false;
                    for (int i = 0; i < weapon.rarityIcons.Length; i++)
                    {
                        Sprite matched = ResolveStorageSprite(weapon.rarityIcons[i], weapon, storageSprites);
                        if (matched != null) anyMatched = true;
                        // 등급별 보관함 그림이 아직 없는 칸은 일반 그림으로 폴백하지 않도록 해당 등급 원래 아이콘을 채운다.
                        nextRarityStorage[i] = matched != null ? matched : weapon.rarityIcons[i];
                    }

                    if (anyMatched)
                    {
                        bool differs = weapon.rarityStorageIcons == null ||
                                       weapon.rarityStorageIcons.Length != nextRarityStorage.Length;
                        if (!differs)
                        {
                            for (int i = 0; i < nextRarityStorage.Length; i++)
                            {
                                if (weapon.rarityStorageIcons[i] != nextRarityStorage[i])
                                {
                                    differs = true;
                                    break;
                                }
                            }
                        }

                        if (differs)
                        {
                            weapon.rarityStorageIcons = nextRarityStorage;
                            changed = true;
                        }
                    }
                }

                if (weapon is ShotgunWeaponData shotgun && shotgun.tierConfigs != null && shotgun.tierConfigs.Length > 0)
                {
                    for (int i = 0; i < shotgun.tierConfigs.Length; i++)
                    {
                        Sprite srcIcon = shotgun.tierConfigs[i].icon != null ? shotgun.tierConfigs[i].icon : weapon.icon;
                        Sprite tierStorage = ResolveStorageSprite(srcIcon, weapon, storageSprites);
                        if (tierStorage != null && shotgun.tierConfigs[i].storageIcon != tierStorage)
                        {
                            ShotgunTierConfig cfg = shotgun.tierConfigs[i];
                            cfg.storageIcon = tierStorage;
                            shotgun.tierConfigs[i] = cfg;
                            changed = true;
                        }
                    }
                }

                if (changed)
                {
                    EditorUtility.SetDirty(weapon);
                    updated++;
                }
            }

            return updated;
        }

        private static WeaponData[] LoadAllWeapons()
        {
            return AssetDatabase.FindAssets("t:WeaponData", new[] { WeaponsRoot })
                .Select(g => AssetDatabase.LoadAssetAtPath<WeaponData>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(w => w != null)
                .OrderBy(w => w.name, StringComparer.OrdinalIgnoreCase)
                .ToArray();
        }

        private static void RunVerification(Dictionary<string, Sprite> storageSprites, int updatedWeapons)
        {
            var sb = new StringBuilder();
            var failures = new List<string>();

            sb.AppendLine($"보관함 전용 아이콘 스프라이트 수: {storageSprites.Count}");
            sb.AppendLine($"이번 실행에서 갱신된 무기 에셋 수: {updatedWeapons}");

            // 1. 산군 스프라이트 검증
            VerifyTigerPaw(sb, failures);

            // 2. 전 무기·등급 연결, 복제·복원, 배율 불변, 겉크기, 장착 불변, 끌기 복구 검증
            VerifyAllWeapons(sb, failures);

            string header = failures.Count == 0 ? "RESULT: PASS" : $"RESULT: FAIL ({failures.Count}건)";
            var finalOut = new StringBuilder();
            finalOut.AppendLine(header);
            finalOut.AppendLine();
            finalOut.Append(sb);
            if (failures.Count > 0)
            {
                finalOut.AppendLine();
                finalOut.AppendLine("=== 실패 목록 ===");
                foreach (string f in failures) finalOut.AppendLine("- " + f);
            }

            File.WriteAllText(ResultPath, finalOut.ToString(), Encoding.UTF8);
            Debug.Log($"[StorageWeaponIconSetup] {header} -> {ResultPath}");
        }

        private static void VerifyTigerPaw(StringBuilder sb, List<string> failures)
        {
            sb.AppendLine("=== 산군(TigerPaw) 검증 ===");
            Sprite held = AssetDatabase.LoadAssetAtPath<Sprite>(TigerHeldPath);
            Sprite icon = AssetDatabase.LoadAssetAtPath<Sprite>(TigerIconPath);
            Sprite[] bodySprites = AssetDatabase.LoadAllAssetsAtPath(TigerBodyPath).OfType<Sprite>().ToArray();

            if (held == null) failures.Add("TigerPaw.png 스프라이트 로드 실패");
            else
            {
                Vector2 sz = held.rect.size;
                Vector2 pivotNorm = new Vector2(held.pivot.x / sz.x, held.pivot.y / sz.y);
                sb.AppendLine($"  TigerPaw.png: {sz.x:F0}x{sz.y:F0}, pivot=({pivotNorm.x:F3},{pivotNorm.y:F3}), PPU={held.pixelsPerUnit}");
                if (Mathf.RoundToInt(sz.x) != 40 || Mathf.RoundToInt(sz.y) != 28)
                    failures.Add($"TigerPaw.png 크기 불일치: {sz.x}x{sz.y} != 40x28");
                if (Vector2.Distance(pivotNorm, new Vector2(0.5f, 0.5f)) > 0.01f)
                    failures.Add($"TigerPaw.png 피벗 변경됨: {pivotNorm}");
            }

            Texture2D bodyTex = AssetDatabase.LoadAssetAtPath<Texture2D>(TigerBodyPath);
            if (bodyTex == null) failures.Add("TigerPawBody.png 텍스처 로드 실패");
            else
            {
                sb.AppendLine($"  TigerPawBody.png: {bodyTex.width}x{bodyTex.height}, sub-sprites={bodySprites.Length}");
                if (bodyTex.width != 64 || bodyTex.height != 28)
                    failures.Add($"TigerPawBody.png 크기 불일치: {bodyTex.width}x{bodyTex.height} != 64x28");
                if (!bodySprites.Any(s => s.name == "TigerPawBody_Idle") || !bodySprites.Any(s => s.name == "TigerPawBody_Hidden"))
                    failures.Add("TigerPawBody.png 서브 스프라이트(Idle/Hidden) 누락");
            }

            if (icon == null) failures.Add("TigerPaw_Icon.png 스프라이트 로드 실패");
            else
            {
                Vector2 sz = icon.rect.size;
                Rect vis = FixedScaleItemIcon.GetVisibleRect(icon);
                sb.AppendLine($"  TigerPaw_Icon.png: {sz.x:F0}x{sz.y:F0}, visible={vis.width:F0}x{vis.height:F0}, equip4x={vis.width * 4f:F0}x{vis.height * 4f:F0}");
                if (Mathf.RoundToInt(sz.x) != 72 || Mathf.RoundToInt(sz.y) != 72)
                    failures.Add($"TigerPaw_Icon.png 크기 불일치: {sz.x}x{sz.y} != 72x72");
                if (vis.width * 4f > 305f || vis.height * 4f > 410f)
                    failures.Add($"TigerPaw 장착 4배 크기({vis.width * 4f}x{vis.height * 4f})가 장착 영역(305x410)을 초과");
            }
            sb.AppendLine();
        }

        private static void VerifyAllWeapons(StringBuilder sb, List<string> failures)
        {
            sb.AppendLine("=== 전 무기·등급 보관함 아이콘 검증 ===");
            WeaponData[] allWeapons = LoadAllWeapons();
            WeaponData[] activeWeapons = allWeapons.Where(w => !w.isDisabled).ToArray();
            Rarity[] allRarities = (Rarity[])Enum.GetValues(typeof(Rarity));

            var root = new GameObject("StorageIconVerifyRoot", typeof(RectTransform), typeof(Canvas));
            root.hideFlags = HideFlags.HideAndDontSave;
            DragItemIcon prevDragInstance = DragItemIcon.Instance;

            try
            {
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;

                // 보관함 슬롯
                var storageSlotGo = new GameObject("StorageSlot", typeof(RectTransform), typeof(Image), typeof(InventorySlotUI));
                storageSlotGo.transform.SetParent(root.transform, false);
                var storageRt = storageSlotGo.GetComponent<RectTransform>();
                storageRt.sizeDelta = new Vector2(120f, 120f);
                var storageIconGo = new GameObject("Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                storageIconGo.transform.SetParent(storageRt, false);
                var storageIconImg = storageIconGo.GetComponent<Image>();
                var storageSlot = storageSlotGo.GetComponent<InventorySlotUI>();
                typeof(BaseSlotUI).GetField("iconImage", flags).SetValue(storageSlot, storageIconImg);
                typeof(InventorySlotUI).GetField("useFixedWindowLayout", flags).SetValue(storageSlot, true);

                // 분해 슬롯
                var dismantleSlotGo = new GameObject("DismantleSlot", typeof(RectTransform), typeof(Image), typeof(DismantleSlotUI));
                dismantleSlotGo.transform.SetParent(root.transform, false);
                var dismantleRt = dismantleSlotGo.GetComponent<RectTransform>();
                dismantleRt.sizeDelta = new Vector2(120f, 120f);
                var dismantleIconGo = new GameObject("Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                dismantleIconGo.transform.SetParent(dismantleRt, false);
                var dismantleIconImg = dismantleIconGo.GetComponent<Image>();
                var dismantleSlot = dismantleSlotGo.GetComponent<DismantleSlotUI>();
                typeof(BaseSlotUI).GetField("iconImage", flags).SetValue(dismantleSlot, dismantleIconImg);
                typeof(DismantleSlotUI).GetField("useFixedWindowLayout", flags).SetValue(dismantleSlot, true);

                // 장착 슬롯
                var equipSlotGo = new GameObject("EquipSlot", typeof(RectTransform), typeof(Image), typeof(EquipmentSlotUI));
                equipSlotGo.transform.SetParent(root.transform, false);
                var equipRt = equipSlotGo.GetComponent<RectTransform>();
                equipRt.sizeDelta = new Vector2(305f, 410f);
                var equipIconGo = new GameObject("Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                equipIconGo.transform.SetParent(equipRt, false);
                var equipIconImg = equipIconGo.GetComponent<Image>();
                var equipSlot = equipSlotGo.GetComponent<EquipmentSlotUI>();
                typeof(BaseSlotUI).GetField("iconImage", flags).SetValue(equipSlot, equipIconImg);
                typeof(EquipmentSlotUI).GetField("useFixedWindowLayout", flags).SetValue(equipSlot, true);
                typeof(EquipmentSlotUI).GetField("windowIconContainer", flags).SetValue(equipSlot, equipRt);

                // 툴팁
                var tooltipRoot = new GameObject("TooltipRoot", typeof(RectTransform), typeof(CanvasGroup), typeof(TooltipPanel));
                tooltipRoot.transform.SetParent(root.transform, false);
                var tooltipPanelObj = new GameObject("Panel", typeof(RectTransform));
                tooltipPanelObj.transform.SetParent(tooltipRoot.transform, false);
                var ttBgGo = new GameObject("ItemImageBackground", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                ttBgGo.transform.SetParent(tooltipPanelObj.transform, false);
                ttBgGo.GetComponent<RectTransform>().sizeDelta = new Vector2(120f, 120f);
                var ttImgGo = new GameObject("ItemImage", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                ttImgGo.transform.SetParent(ttBgGo.transform, false);
                var ttImg = ttImgGo.GetComponent<Image>();
                var tooltip = tooltipRoot.GetComponent<TooltipPanel>();
                typeof(TooltipPanel).GetField("panel", flags).SetValue(tooltip, tooltipPanelObj);
                typeof(TooltipPanel).GetField("canvasGroup", flags).SetValue(tooltip, tooltipRoot.GetComponent<CanvasGroup>());
                typeof(TooltipPanel).GetField("itemImage", flags).SetValue(tooltip, ttImg);
                typeof(TooltipPanel).GetField("itemImageBackground", flags).SetValue(tooltip, ttBgGo.GetComponent<Image>());
                tooltip.Initialize();
                MethodInfo applyTooltipLayout = typeof(TooltipPanel).GetMethod("ApplyItemIconLayout", flags);

                // 끌기 아이콘
                var dragGo = new GameObject("DragIcon", typeof(RectTransform), typeof(CanvasGroup), typeof(DragItemIcon));
                dragGo.transform.SetParent(root.transform, false);
                var dragImgGo = new GameObject("Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                dragImgGo.transform.SetParent(dragGo.transform, false);
                var dragIcon = dragGo.GetComponent<DragItemIcon>();
                dragIcon.iconImage = dragImgGo.GetComponent<Image>();
                typeof(DragItemIcon).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
                    .SetValue(null, dragIcon);

                int checkedVariants = 0;
                int missingStorageCount = 0;
                float maxStorageVisiblePx = 0f;
                string maxStorageVisibleWeapon = string.Empty;

                foreach (WeaponData weapon in activeWeapons)
                {
                    foreach (Rarity rarity in allRarities)
                    {
                        if (!weapon.SupportsRarity(rarity)) continue;

                        WeaponData clone = Object.Instantiate(weapon);
                        WeaponData reclone = null;
                        try
                        {
                            clone.ApplyRarityStats(rarity);
                            checkedVariants++;

                            if (clone.icon == null)
                            {
                                failures.Add($"{weapon.name}/{rarity}: 원래 icon이 null");
                                continue;
                            }

                            if (clone.storageIcon == null)
                            {
                                missingStorageCount++;
                                failures.Add($"{weapon.name}/{rarity}: storageIcon 미연결");
                                continue;
                            }

                            if (clone.StorageIcon != clone.storageIcon)
                                failures.Add($"{weapon.name}/{rarity}: StorageIcon 프로퍼티 불일치");

                            if (clone.storageIcon == clone.icon)
                            {
                                failures.Add($"{weapon.name}/{rarity}: storageIcon이 원래 icon과 동일");
                            }

                            // 복제 후 유지 및 재적용 검증
                            reclone = Object.Instantiate(clone);
                            if (reclone.storageIcon != clone.storageIcon)
                                failures.Add($"{weapon.name}/{rarity}: Instantiate 복제 후 storageIcon 손실");
                            if (weapon.SupportsRarity(Rarity.Legendary) && rarity != Rarity.Legendary)
                            {
                                reclone.ApplyRarityStats(Rarity.Legendary);
                                if (reclone.storageIcon == null)
                                    failures.Add($"{weapon.name}/{rarity}->Legendary: 복제본 재적용 후 storageIcon null");
                            }

                            // 원래 아이콘 기준 배율 계산
                            Rect origVis = FixedScaleItemIcon.GetVisibleRect(clone.icon);
                            float origLongest = Mathf.Max(origVis.width, origVis.height);
                            float expectedScale = InventoryWindowLayout.GetStorageIconScale(clone, origLongest);

                            // 1) 보관함 칸
                            storageSlot.SetItem(clone, 1);
                            if (storageIconImg.sprite != clone.storageIcon)
                                failures.Add($"{weapon.name}/{rarity}: 보관함 칸이 storageIcon을 쓰지 않음");
                            FixedScaleItemIcon sFixed = storageIconImg.GetComponent<FixedScaleItemIcon>();
                            if (sFixed == null || Mathf.Abs(sFixed.LastAppliedScale - expectedScale) > 0.001f)
                                failures.Add($"{weapon.name}/{rarity}: 보관함 배율 불일치 ({sFixed?.LastAppliedScale:F3} != {expectedScale:F3})");
                            else
                            {
                                float visL = Mathf.Max(sFixed.LastVisibleSizePx.x, sFixed.LastVisibleSizePx.y);
                                if (visL > maxStorageVisiblePx)
                                {
                                    maxStorageVisiblePx = visL;
                                    maxStorageVisibleWeapon = $"{weapon.name}/{rarity}";
                                }
                                if (visL > 120f)
                                    failures.Add($"{weapon.name}/{rarity}: 보관함 겉크기({visL:F1}px)가 120px 칸을 초과");
                            }

                            // 2) 분해 칸
                            dismantleSlot.SetItem(clone, 1);
                            if (dismantleIconImg.sprite != clone.storageIcon)
                                failures.Add($"{weapon.name}/{rarity}: 분해 칸이 storageIcon을 쓰지 않음");
                            FixedScaleItemIcon dFixed = dismantleIconImg.GetComponent<FixedScaleItemIcon>();
                            if (dFixed == null || Mathf.Abs(dFixed.LastAppliedScale - expectedScale) > 0.001f)
                                failures.Add($"{weapon.name}/{rarity}: 분해 배율 불일치 ({dFixed?.LastAppliedScale:F3} != {expectedScale:F3})");

                            // 3) 툴팁
                            tooltip.ShowTooltip(clone);
                            applyTooltipLayout.Invoke(tooltip, null);
                            if (ttImg.sprite != clone.storageIcon)
                                failures.Add($"{weapon.name}/{rarity}: 툴팁이 storageIcon을 쓰지 않음");
                            FixedScaleItemIcon tFixed = ttImg.GetComponent<FixedScaleItemIcon>();
                            if (tFixed == null || Mathf.Abs(tFixed.LastAppliedScale - expectedScale) > 0.001f)
                                failures.Add($"{weapon.name}/{rarity}: 툴팁 배율 불일치 ({tFixed?.LastAppliedScale:F3} != {expectedScale:F3})");

                            // 4) 장착 칸 불변
                            equipSlot.SetItem(clone, 1);
                            if (equipIconImg.sprite != clone.icon)
                                failures.Add($"{weapon.name}/{rarity}: 장착 칸이 원래 icon을 유지하지 않음");
                            float expectedEquipScale = (weapon.name == "Gauntlet" || weapon.name == "TigerPaw") ? 4f : 5f;
                            FixedScaleItemIcon eFixed = equipIconImg.GetComponent<FixedScaleItemIcon>();
                            if (eFixed == null || Mathf.Abs(eFixed.LastAppliedScale - expectedEquipScale) > 0.001f)
                                failures.Add($"{weapon.name}/{rarity}: 장착 배율 변함 ({eFixed?.LastAppliedScale:F3} != {expectedEquipScale:F3})");

                            // 5) 장착 칸에서 끌기 -> 보관함 아이콘·배율 표시 -> 취소/종료 후 복구
                            DragDropUIHandler.HandleBeginDragShared(equipSlot);
                            if (dragIcon.iconImage.sprite != clone.storageIcon)
                                failures.Add($"{weapon.name}/{rarity}: 장착 칸 끌기 시 storageIcon 미표시");
                            Vector2 expectedDragSize = clone.storageIcon.rect.size * expectedScale;
                            if (Vector2.Distance(dragIcon.iconImage.rectTransform.sizeDelta, expectedDragSize) > 0.5f)
                                failures.Add($"{weapon.name}/{rarity}: 장착 칸 끌기 크기 불일치 ({dragIcon.iconImage.rectTransform.sizeDelta} != {expectedDragSize})");
                            if (equipIconImg.color.a > 0.01f)
                                failures.Add($"{weapon.name}/{rarity}: 끌기 중 장착 칸 아이콘 투명화 안 됨");

                            DragDropUIHandler.dropHandled = true;
                            var endEvt = new PointerEventData(null) { button = PointerEventData.InputButton.Left };
                            DragDropUIHandler.HandleEndDragShared(equipSlot, endEvt);
                            if (equipIconImg.color.a < 0.99f || equipIconImg.sprite != clone.icon)
                                failures.Add($"{weapon.name}/{rarity}: 끌기 종료 후 장착 칸 복구 실패");
                            if (dragIcon.iconImage.enabled)
                                failures.Add($"{weapon.name}/{rarity}: 끌기 종료 후 DragItemIcon 숨김 실패");
                        }
                        finally
                        {
                            if (reclone != null) Object.DestroyImmediate(reclone);
                            Object.DestroyImmediate(clone);
                        }
                    }
                }

                // 빈 storageIcon 폴백 검증
                if (activeWeapons.Length > 0)
                {
                    WeaponData fallbackClone = Object.Instantiate(activeWeapons[0]);
                    try
                    {
                        fallbackClone.storageIcon = null;
                        if (fallbackClone.StorageIcon != fallbackClone.icon)
                            failures.Add("storageIcon이 null일 때 원래 icon 폴백 실패");
                    }
                    finally
                    {
                        Object.DestroyImmediate(fallbackClone);
                    }
                }

                sb.AppendLine($"활성 무기 {activeWeapons.Length}종, 검사 조합 {checkedVariants}건, 연결 누락 {missingStorageCount}건");
                sb.AppendLine($"최대 겉크기: {maxStorageVisiblePx:F1}px ({maxStorageVisibleWeapon}, 칸 120px)");
            }
            finally
            {
                typeof(DragItemIcon).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
                    .SetValue(null, prevDragInstance);
                Object.DestroyImmediate(root);
            }
        }
    }
}
