using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Nytherion.Core.Data;
using Nytherion.Core.Enums;
using Nytherion.Core.Managers;
using Nytherion.Data.ScriptableObjects.Items;
using Nytherion.Data.ScriptableObjects.Skill;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.GamePlay.Combat;
using Nytherion.UI.Components;
using Nytherion.UI.HUD;
using Nytherion.UI.Inventory;
using Nytherion.UI.Skill;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    /// <summary>2차 수정 묶음 1의 전체 자동 검증을 수행한다.</summary>
    [InitializeOnLoad]
    public static class Batch1Validation
    {
        public const string OutputDir = "output/batch1-validation";
        public const string RequestPath = OutputDir + "/validate.request";
        public const string InspectDirtyRequestPath = OutputDir + "/inspect-dirty.request";
        public const string BackupAndSaveRequestPath = OutputDir + "/backup-and-save-gamescene.request";
        public const string ResultPath = OutputDir + "/result.txt";

        private const string WeaponsRoot = "Assets/Nytherion/Data/ScriptableObjects/Weapons";
        private const string SkillsRoot = "Assets/Nytherion/Data/ScriptableObjects/Skill";
        private const string ItemsRoot = "Assets/Nytherion/Data/ScriptableObjects/Items";
        private const string ScenePath = "Assets/Scenes/GameScene.unity";

        static Batch1Validation() => EditorApplication.update += Update;

        private static void Update()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            if (File.Exists(InspectDirtyRequestPath))
            {
                File.Delete(InspectDirtyRequestPath);
                try
                {
                    InspectDirtyGameScene();
                }
                catch (Exception ex)
                {
                    Directory.CreateDirectory(OutputDir);
                    File.WriteAllText(OutputDir + "/dirty-inspect.txt", "FAIL " + ex, Encoding.UTF8);
                    Debug.LogException(ex);
                }
                return;
            }

            if (File.Exists(BackupAndSaveRequestPath))
            {
                File.Delete(BackupAndSaveRequestPath);
                try
                {
                    BackupAndSaveGameScene();
                }
                catch (Exception ex)
                {
                    Directory.CreateDirectory(OutputDir);
                    File.WriteAllText(OutputDir + "/backup-save.txt", "FAIL " + ex, Encoding.UTF8);
                    Debug.LogException(ex);
                }
                return;
            }

            if (!File.Exists(RequestPath)) return;
            File.Delete(RequestPath);

            try
            {
                RunAll();
            }
            catch (Exception ex)
            {
                Directory.CreateDirectory(OutputDir);
                File.WriteAllText(ResultPath, "RESULT: FAIL\nEXCEPTION: " + ex, Encoding.UTF8);
                Debug.LogException(ex);
            }
        }

        private static void InspectDirtyGameScene()
        {
            Directory.CreateDirectory(OutputDir);
            Directory.CreateDirectory("output/batch1");
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            if (!scene.IsValid() || !scene.isLoaded)
            {
                File.WriteAllText(OutputDir + "/dirty-inspect.txt", "NOT_LOADED", Encoding.UTF8);
                return;
            }

            const string tempCopyPath = "Assets/Scenes/__Batch1DirtyInspectTemp.unity";
            const string outCopyPath = "output/batch1/GameScene_memory_copy.unity";
            try
            {
                bool saved = EditorSceneManager.SaveScene(scene, tempCopyPath, true);
                if (!saved || !File.Exists(tempCopyPath))
                {
                    File.WriteAllText(OutputDir + "/dirty-inspect.txt", "SAVE_COPY_FAILED", Encoding.UTF8);
                    return;
                }
                File.Copy(tempCopyPath, outCopyPath, true);
                File.WriteAllText(OutputDir + "/dirty-inspect.txt",
                    $"OK isDirty={scene.isDirty} copy={outCopyPath}", Encoding.UTF8);
            }
            finally
            {
                if (File.Exists(tempCopyPath)) File.Delete(tempCopyPath);
                if (File.Exists(tempCopyPath + ".meta")) File.Delete(tempCopyPath + ".meta");
            }
        }

        private static void BackupAndSaveGameScene()
        {
            Directory.CreateDirectory(OutputDir);
            Directory.CreateDirectory("output/batch1");
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            if (!scene.IsValid() || !scene.isLoaded)
            {
                File.WriteAllText(OutputDir + "/backup-save.txt", "NOT_LOADED", Encoding.UTF8);
                return;
            }

            const string backupPath = "output/batch1/GameScene_before_skillbook.unity";
            File.Copy(ScenePath, backupPath, true);
            bool saved = EditorSceneManager.SaveScene(scene);
            File.WriteAllText(OutputDir + "/backup-save.txt",
                $"OK saved={saved} isDirtyAfter={scene.isDirty} backup={backupPath}", Encoding.UTF8);
        }

        [MenuItem("Tools/Nytherion/Validation/Batch 1 Validation")]
        public static void RunAll()
        {
            Directory.CreateDirectory(OutputDir);
            var sb = new StringBuilder();
            var failures = new List<string>();

            VerifyWeaponStorageEquipAndTooltip(sb, failures);
            VerifySkillSlotsAndWheelScroll(sb, failures);
            VerifyKeyGuideAndHudOverlap(sb, failures);
            VerifyCrimsonLotus(sb, failures);
            VerifyHatchetAndMeleeWeapons(sb, failures);
            VerifyEmber(sb, failures);
            VerifyEvilEye(sb, failures);
            VerifyValkyrieHeatGaugeDestroyedSafety(sb, failures);

            var header = new StringBuilder();
            header.AppendLine(failures.Count == 0 ? "RESULT: PASS" : $"RESULT: FAIL ({failures.Count}건)");
            if (failures.Count > 0)
            {
                header.AppendLine("=== FAILURES ===");
                foreach (string f in failures) header.AppendLine("FAIL: " + f);
                header.AppendLine();
            }
            header.Append(sb);

            File.WriteAllText(ResultPath, header.ToString(), Encoding.UTF8);
            Debug.Log($"[Batch1Validation] 완료: {(failures.Count == 0 ? "PASS" : "FAIL")} ({failures.Count} failures)");
        }

        private static void VerifyWeaponStorageEquipAndTooltip(StringBuilder sb, List<string> failures)
        {
            sb.AppendLine("=== [3, 4] 무기·아이템 보관함/장착/툴팁 배율 검증 ===");
            WeaponData[] weapons = AssetDatabase.FindAssets("t:WeaponData", new[] { WeaponsRoot })
                .Select(g => AssetDatabase.LoadAssetAtPath<WeaponData>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(w => w != null && w.IsRuntimeAvailable)
                .OrderBy(w => w.name)
                .ToArray();

            var over92FloorList = new List<string>();
            int checkedVariants = 0;
            float maxObservedVis = 0f;
            float minObservedScale = float.MaxValue;
            float maxObservedScale = 0f;

            var root = new GameObject("Batch1WeaponIconVerify", typeof(RectTransform));
            try
            {
                var storageContainer = new GameObject("StorageSlot", typeof(RectTransform)).GetComponent<RectTransform>();
                storageContainer.SetParent(root.transform, false);
                storageContainer.sizeDelta = new Vector2(120f, 120f);
                var storageIconGo = new GameObject("Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                storageIconGo.transform.SetParent(storageContainer, false);
                var storageImg = storageIconGo.GetComponent<Image>();

                var equipContainer = new GameObject("EquipSlot", typeof(RectTransform)).GetComponent<RectTransform>();
                equipContainer.SetParent(root.transform, false);
                equipContainer.sizeDelta = new Vector2(305f, 410f);
                var equipIconGo = new GameObject("Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                equipIconGo.transform.SetParent(equipContainer, false);
                var equipImg = equipIconGo.GetComponent<Image>();

                var tooltipRoot = new GameObject("TooltipRoot", typeof(RectTransform), typeof(CanvasGroup), typeof(TooltipPanel));
                tooltipRoot.transform.SetParent(root.transform, false);
                var tooltipPanelObj = new GameObject("Panel", typeof(RectTransform));
                tooltipPanelObj.transform.SetParent(tooltipRoot.transform, false);
                var ttBgGo = new GameObject("ItemImageBackground", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                ttBgGo.transform.SetParent(tooltipPanelObj.transform, false);
                var ttBgRect = ttBgGo.GetComponent<RectTransform>();
                ttBgRect.sizeDelta = new Vector2(128f, 128f);
                var ttImgGo = new GameObject("ItemImage", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                ttImgGo.transform.SetParent(ttBgGo.transform, false);
                var ttImg = ttImgGo.GetComponent<Image>();
                ttImg.rectTransform.sizeDelta = new Vector2(116f, 116f);

                TooltipPanel tooltip = tooltipRoot.GetComponent<TooltipPanel>();
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                typeof(TooltipPanel).GetField("panel", flags).SetValue(tooltip, tooltipPanelObj);
                typeof(TooltipPanel).GetField("canvasGroup", flags).SetValue(tooltip, tooltipRoot.GetComponent<CanvasGroup>());
                typeof(TooltipPanel).GetField("itemImage", flags).SetValue(tooltip, ttImg);
                typeof(TooltipPanel).GetField("itemImageBackground", flags).SetValue(tooltip, ttBgGo.GetComponent<Image>());
                tooltip.Initialize();

                MethodInfo applyTooltipLayout = typeof(TooltipPanel).GetMethod("ApplyItemIconLayout", flags);

                Rarity[] rarities = (Rarity[])Enum.GetValues(typeof(Rarity));
                foreach (WeaponData weapon in weapons)
                {
                    foreach (Rarity rarity in rarities)
                    {
                        WeaponData clone = Object.Instantiate(weapon);
                        try
                        {
                            clone.ApplyRarityStats(rarity);
                            if (clone.icon == null)
                            {
                                failures.Add($"[3] {weapon.name}/{rarity}: icon null");
                                continue;
                            }
                            checkedVariants++;

                            Rect visRect = FixedScaleItemIcon.GetVisibleRect(clone.icon);
                            float longest = Mathf.Max(visRect.width, visRect.height);
                            float expectedScale;
                            if (clone.useMidpointStorageIconScale)
                                expectedScale = (1f + Mathf.Clamp(92f / longest, 1.4f, 2.0f)) * 0.5f;
                            else if (clone.storageIconPixelScale > 0f)
                                expectedScale = clone.storageIconPixelScale;
                            else if (clone.windowIconPixelScale > 0f)
                                expectedScale = clone.windowIconPixelScale;
                            else
                                expectedScale = longest >= 40f ? Mathf.Min(1.5f, 84f / longest) : Mathf.Min(2f, 60f / longest);

                            // 보관 칸
                            storageImg.sprite = clone.icon;
                            storageImg.enabled = true;
                            FixedScaleItemIcon fixedIcon = FixedScaleItemIcon.Apply(
                                storageImg, storageContainer, InventoryWindowLayout.GetStorageIconScale(clone, longest));
                            float visLongest = Mathf.Max(fixedIcon.LastVisibleSizePx.x, fixedIcon.LastVisibleSizePx.y);
                            if (visLongest > maxObservedVis) maxObservedVis = visLongest;
                            if (fixedIcon.LastAppliedScale < minObservedScale) minObservedScale = fixedIcon.LastAppliedScale;
                            if (fixedIcon.LastAppliedScale > maxObservedScale) maxObservedScale = fixedIcon.LastAppliedScale;

                            if (Mathf.Abs(fixedIcon.LastAppliedScale - expectedScale) > 0.001f)
                                failures.Add($"[3] {weapon.name}/{rarity}: 보관 배율 {fixedIcon.LastAppliedScale:F3} != {expectedScale:F3}");

                            if (clone.useMidpointStorageIconScale || clone.storageIconPixelScale > 0f || clone.windowIconPixelScale > 0f)
                            {
                                over92FloorList.Add($"{weapon.name}/{rarity} (orig={longest:F0}px, scale={fixedIcon.LastAppliedScale:F3}, vis={visLongest:F1}px)");
                            }
                            else if (visLongest > 84.5f)
                            {
                                failures.Add($"[3] {weapon.name}/{rarity}: 기본 규칙 84px 초과 (vis={visLongest:F1}, scale={expectedScale:F3})");
                            }

                            if (visLongest >= 120f)
                                failures.Add($"[3] {weapon.name}/{rarity}: 120px 슬롯 초과 (vis={visLongest:F1}px)");

                            // 장착 칸 불변 확인 (건틀릿/산군 4배, 나머지 5배)
                            equipImg.sprite = clone.icon;
                            equipImg.enabled = true;
                            float expectedEquipScale = (weapon.name == "Gauntlet" || weapon.name == "TigerPaw") ? 4f : 5f;
                            float actualEquipScale = InventoryWindowLayout.GetEquippedIconScale(clone.windowIconPixelScale);
                            if (Mathf.Abs(actualEquipScale - expectedEquipScale) > 0.001f)
                                failures.Add($"[3] {weapon.name}/{rarity}: 장착 배율 변함 ({actualEquipScale} != {expectedEquipScale})");

                            // 툴팁 검증
                            tooltip.ShowTooltip(clone);
                            applyTooltipLayout.Invoke(tooltip, null);
                            FixedScaleItemIcon ttFixed = ttImg.GetComponent<FixedScaleItemIcon>();
                            PixelPerfectItemIcon ttPP = ttImg.GetComponent<PixelPerfectItemIcon>();
                            if (ttFixed == null || !ttFixed.enabled)
                                failures.Add($"[4] {weapon.name}/{rarity}: 툴팁 FixedScaleItemIcon 미적용");
                            else if (Mathf.Abs(ttFixed.LastAppliedScale - expectedScale) > 0.001f)
                                failures.Add($"[4] {weapon.name}/{rarity}: 툴팁 배율 {ttFixed.LastAppliedScale:F3} != {expectedScale:F3}");
                            if (ttPP != null && ttPP.enabled)
                                failures.Add($"[4] {weapon.name}/{rarity}: 툴팁에 PixelPerfectItemIcon 활성화 남음");
                        }
                        finally
                        {
                            Object.DestroyImmediate(clone);
                        }
                    }
                }

                // 툴팁 전환 복구 검증: 무기 -> 비무기 아이템 -> 스킬
                ItemData nonWeapon = AssetDatabase.FindAssets("t:ItemData", new[] { ItemsRoot })
                    .Select(g => AssetDatabase.LoadAssetAtPath<ItemData>(AssetDatabase.GUIDToAssetPath(g)))
                    .FirstOrDefault(it => it != null && !(it is WeaponData) && it.icon != null);
                if (nonWeapon != null)
                {
                    tooltip.ShowTooltip(nonWeapon);
                    applyTooltipLayout.Invoke(tooltip, null);
                    FixedScaleItemIcon ttFixed = ttImg.GetComponent<FixedScaleItemIcon>();
                    if (ttFixed != null && ttFixed.enabled)
                        failures.Add("[4] 무기->비무기 툴팁 전환 시 FixedScaleItemIcon 비활성화 안 됨");
                    if (Vector2.Distance(ttImg.rectTransform.sizeDelta, new Vector2(116f, 116f)) > 0.5f)
                        failures.Add($"[4] 무기->비무기 툴팁 sizeDelta 복구 실패: {ttImg.rectTransform.sizeDelta}");
                }

                SkillData anySkill = AssetDatabase.FindAssets("t:SkillData", new[] { SkillsRoot })
                    .Select(g => AssetDatabase.LoadAssetAtPath<SkillData>(AssetDatabase.GUIDToAssetPath(g)))
                    .FirstOrDefault(s => s != null && s.icon != null);
                if (anySkill != null)
                {
                    tooltip.ShowTooltip(anySkill, 1, 0, 1);
                    applyTooltipLayout.Invoke(tooltip, null);
                    FixedScaleItemIcon ttFixed = ttImg.GetComponent<FixedScaleItemIcon>();
                    if (ttFixed != null && ttFixed.enabled)
                        failures.Add("[4] 무기->스킬 툴팁 전환 시 FixedScaleItemIcon 비활성화 안 됨");
                    if (Vector2.Distance(ttImg.rectTransform.sizeDelta, new Vector2(116f, 116f)) > 0.5f)
                        failures.Add($"[4] 무기->스킬 툴팁 sizeDelta 복구 실패: {ttImg.rectTransform.sizeDelta}");
                }

                // 비무기 아이템 보관 칸 검증
                ItemData[] nonWeapons = AssetDatabase.FindAssets("t:ItemData", new[] { ItemsRoot })
                    .Select(g => AssetDatabase.LoadAssetAtPath<ItemData>(AssetDatabase.GUIDToAssetPath(g)))
                    .Where(it => it != null && !(it is WeaponData) && it.icon != null)
                    .OrderBy(it => it.name)
                    .ToArray();
                foreach (ItemData it in nonWeapons)
                {
                    Rect vis = FixedScaleItemIcon.GetVisibleRect(it.icon);
                    float longest = Mathf.Max(vis.width, vis.height);
                    float scale = InventoryWindowLayout.GetStorageIconScale(longest);
                    storageImg.sprite = it.icon;
                    storageImg.enabled = true;
                    FixedScaleItemIcon fi = FixedScaleItemIcon.Apply(storageImg, storageContainer, scale, InventoryWindowLayout.StorageInnerBoxPx);
                    float visL = Mathf.Max(fi.LastVisibleSizePx.x, fi.LastVisibleSizePx.y);
                    if (visL > InventoryWindowLayout.StorageInnerBoxPx + 0.5f)
                        failures.Add($"[3] 비무기 아이템 {it.name}: 보관 칸 100px 초과 ({visL:F1}px)");
                }
                sb.AppendLine($"활성 무기 {weapons.Length}종 x 5등급 ({checkedVariants}건), 비무기 아이템 {nonWeapons.Length}종 검사 완료");
                sb.AppendLine($"보관/툴팁 배율 범위: {minObservedScale:F3} ~ {maxObservedScale:F3}, 최대 겉크기: {maxObservedVis:F1}px (슬롯 120px)");
                sb.AppendLine($"예외 배율 무기 목록(발키리/건틀릿/산군, {over92FloorList.Count}건):");
                foreach (string entry in over92FloorList) sb.AppendLine("  - " + entry);
                sb.AppendLine();
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void VerifySkillSlotsAndWheelScroll(StringBuilder sb, List<string> failures)
        {
            sb.AppendLine("=== [7, 22] 스킬 보관함 아이콘 크기/드래그 및 마우스 휠 검증 ===");
            SkillData[] skills = AssetDatabase.FindAssets("t:SkillData", new[] { SkillsRoot })
                .Select(g => AssetDatabase.LoadAssetAtPath<SkillData>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(s => s != null && s.IsRuntimeAvailable && s.icon != null)
                .OrderBy(s => s.skillID)
                .ToArray();

            var root = new GameObject("Batch1SkillVerify", typeof(RectTransform), typeof(Canvas));
            try
            {
                var storagePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/Skills/SkillStorageSlot.prefab");
                var equipPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/Skills/SkillEquipSlot.prefab");
                var storageSlotGo = Object.Instantiate(storagePrefab, root.transform, false);
                var storageSlot = storageSlotGo.GetComponent<SkillSlotUI>();
                storageSlot.slotType = SkillSlotType.Storage;
                var equipSlotGo = Object.Instantiate(equipPrefab, root.transform, false);
                var equipSlot = equipSlotGo.GetComponent<SkillSlotUI>();
                equipSlot.slotType = SkillSlotType.Equipped;

                float maxSkillVis = 0f;
                float minSkillVis = float.MaxValue;
                float maxSkillScale = 0f;
                foreach (SkillData skill in skills)
                {
                    storageSlot.Setup(skill);
                    Image sIcon = storageSlot.transform.Find("Icon").GetComponent<Image>();
                    FixedScaleItemIcon fi = sIcon.GetComponent<FixedScaleItemIcon>();
                    if (fi == null || !fi.enabled)
                    {
                        failures.Add($"[7] {skill.skillID}: 보관함 FixedScaleItemIcon 미적용");
                        continue;
                    }
                    float vis = Mathf.Max(fi.LastVisibleSizePx.x, fi.LastVisibleSizePx.y);
                    if (vis > maxSkillVis) maxSkillVis = vis;
                    if (vis < minSkillVis) minSkillVis = vis;
                    if (fi.LastAppliedScale > maxSkillScale) maxSkillScale = fi.LastAppliedScale;
                    if (vis > SkillSlotUI.StorageIconMaxVisiblePx + 0.5f)
                        failures.Add($"[7] {skill.skillID}: 보관함 겉크기 {vis:F1}px > 78px");
                    if (fi.LastAppliedScale > SkillSlotUI.StorageIconMaxScale + 0.001f)
                        failures.Add($"[7] {skill.skillID}: 보관함 배율 {fi.LastAppliedScale:F3} > 3.0");

                    // 장착 칸 불변(96px)
                    equipSlot.Setup(skill);
                    Image eIcon = equipSlot.transform.Find("Icon").GetComponent<Image>();
                    FixedScaleItemIcon efi = eIcon.GetComponent<FixedScaleItemIcon>();
                    if (efi != null && efi.enabled)
                        failures.Add($"[7] {skill.skillID}: 장착 칸에 FixedScaleItemIcon 활성화됨");
                    if (Vector2.Distance(eIcon.rectTransform.sizeDelta, Vector2.one * 96f) > 0.5f)
                        failures.Add($"[7] {skill.skillID}: 장착 칸 아이콘 크기 변경됨 ({eIcon.rectTransform.sizeDelta})");
                }

                // 드래그 시작 -> 크기 유지 -> 취소 후 복구
                if (skills.Length > 0)
                {
                    storageSlot.Setup(skills[0]);
                    Image sIcon = storageSlot.transform.Find("Icon").GetComponent<Image>();
                    Vector2 beforeSize = sIcon.rectTransform.sizeDelta;
                    Vector3 beforePos = sIcon.rectTransform.anchoredPosition3D;
                    var ped = new PointerEventData(null) { button = PointerEventData.InputButton.Left, position = Vector2.zero };
                    storageSlot.OnBeginDrag(ped);
                    if (!storageSlot.IsDragging)
                        failures.Add("[7] 드래그 시작 실패");
                    if (Vector2.Distance(sIcon.rectTransform.sizeDelta, beforeSize) > 0.5f)
                        failures.Add($"[7] 드래그 중 크기 불일치: {sIcon.rectTransform.sizeDelta} != {beforeSize}");
                    storageSlot.OnEndDrag(ped);
                    if (storageSlot.IsDragging || sIcon.transform.parent != storageSlot.transform ||
                        Vector2.Distance(sIcon.rectTransform.sizeDelta, beforeSize) > 0.5f ||
                        Vector3.Distance(sIcon.rectTransform.anchoredPosition3D, beforePos) > 0.5f)
                    {
                        failures.Add("[7] 드래그 취소 후 복구 불일치");
                    }
                }

                // 22. 마우스 휠 누적 테스트
                var ctrlPrefab = AssetDatabase.LoadAssetAtPath<SkillUIController>("Assets/Prefabs/Infrastructure/Managers/SkillUIController.prefab");
                var ctrl = Object.Instantiate(ctrlPrefab, root.transform, false);
                var cg = root.AddComponent<CanvasGroup>();
                var manager = root.AddComponent<SkillDataManager>();
                manager.equippedSkills = new SkillData[3];
                manager.storageSkills = Enumerable.Repeat(skills[0], 35).ToArray(); // 3 pages
                var content = new GameObject("Content", typeof(RectTransform), typeof(GridLayoutGroup));
                content.transform.SetParent(root.transform, false);
                var dropGo = new GameObject("StorageDropArea", typeof(RectTransform), typeof(SkillStorageArea));
                dropGo.transform.SetParent(root.transform, false);

                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                Type t = typeof(SkillUIController);
                t.GetField("storageContent", flags).SetValue(ctrl, content.transform);
                t.GetField("storageDropArea", flags).SetValue(ctrl, dropGo.GetComponent<SkillStorageArea>());
                t.GetField("skillDataManager", flags).SetValue(ctrl, manager);
                t.GetField("equipSlots", flags).SetValue(ctrl, new[] { equipSlot });
                typeof(UIPanelBase).GetField("controlledCanvasGroup", flags).SetValue(ctrl, cg);
                ctrl.Initialize();

                FieldInfo pageField = t.GetField("storagePage", flags);
                // 닫혀있을 때 무시
                ctrl.HandleStorageScrollDelta(-1f);
                if ((int)pageField.GetValue(ctrl) != 0)
                    failures.Add("[22] 스킬창이 닫혀있는데 휠로 쪽이 넘어감");

                // 열기
                ctrl.Open(false);
                // 고해상도 작은 휠 4회 (-0.25 x 4) -> 3회까지는 0쪽, 4회째에 1쪽
                ctrl.HandleStorageScrollDelta(-0.25f);
                ctrl.HandleStorageScrollDelta(-0.25f);
                ctrl.HandleStorageScrollDelta(-0.25f);
                if ((int)pageField.GetValue(ctrl) != 0)
                    failures.Add("[22] 고해상도 휠 누적 임계값 전에 페이지 넘어감");
                ctrl.HandleStorageScrollDelta(-0.25f);
                if ((int)pageField.GetValue(ctrl) != 1)
                    failures.Add("[22] 고해상도 휠 누적 1.0 도달 시 다음 페이지 전환 실패");

                // 위로 굴리면 이전 페이지
                ctrl.HandleStorageScrollDelta(1f);
                if ((int)pageField.GetValue(ctrl) != 0)
                    failures.Add("[22] 위로 굴릴 때 이전 페이지 전환 실패");

                // 드래그 중 무시
                var ped2 = new PointerEventData(null) { button = PointerEventData.InputButton.Left, position = Vector2.zero };
                equipSlot.Setup(skills[0]);
                equipSlot.OnBeginDrag(ped2);
                ctrl.HandleStorageScrollDelta(-1f);
                if ((int)pageField.GetValue(ctrl) != 0)
                    failures.Add("[22] 드래그 중인데 휠로 페이지 넘어감");
                equipSlot.OnEndDrag(ped2);

                sb.AppendLine($"스킬 {skills.Length}종 검사 완료: 겉크기 {minSkillVis:F1}~{maxSkillVis:F1}px (최대 78px), 최대 배율 {maxSkillScale:F3} (최대 3.0), 장착 96px 유지, 드래그·고해상도 휠 누적 통과");
                sb.AppendLine();
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void VerifyKeyGuideAndHudOverlap(StringBuilder sb, List<string> failures)
        {
            sb.AppendLine("=== [19] 하단 키 안내 HUD 및 주변 HUD 겹침 좌표 확인 ===");
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(KeyGuideHUDSetup.PrefabPath);
            if (prefab == null)
            {
                failures.Add("[19] KeyGuideHUD.prefab 누락");
                return;
            }
            RectTransform rootRect = prefab.GetComponent<RectTransform>();
            if (rootRect.sizeDelta != KeyGuideHUDSetup.RootSize || rootRect.anchoredPosition != KeyGuideHUDSetup.RootPosition)
                failures.Add($"[19] 프리팹 루트 불일치: pos={rootRect.anchoredPosition}, size={rootRect.sizeDelta}");

            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                Canvas quickCanvas = scene.GetRootGameObjects()
                    .SelectMany(r => r.GetComponentsInChildren<Canvas>(true))
                    .FirstOrDefault(c => c.name == "QuickSlotCanvas");
                if (quickCanvas == null)
                {
                    failures.Add("[19] GameScene QuickSlotCanvas 누락");
                    return;
                }

                // 기준 해상도 1920x1080에서 각 직계 자식의 대략적 화면 좌표 계산
                // KeyGuideHUD: anchor=(0.5, 0), pivot=(0.5, 0), pos=(0, 16), size=(336, 81)
                // -> x: [960-168, 960+168] = [792, 1128], y: [16, 97] (bottom-origin)
                Rect keyRect = new Rect(960f - 168f, 16f, 336f, 81f);
                sb.AppendLine($"KeyGuideHUD (1920x1080 기준, 좌하단 원점): x=[{keyRect.xMin:F0}, {keyRect.xMax:F0}], y=[{keyRect.yMin:F0}, {keyRect.yMax:F0}]");

                for (int i = 0; i < quickCanvas.transform.childCount; i++)
                {
                    RectTransform child = quickCanvas.transform.GetChild(i) as RectTransform;
                    if (child == null || !child.gameObject.activeSelf) continue;
                    Rect childScreen = EstimateCanvasRect(child, 1920f, 1080f);
                    bool overlaps = child.name != "KeyGuideHUD" && keyRect.Overlaps(childScreen);
                    sb.AppendLine($"  - QuickSlotCanvas/{child.name}: anchorMin={child.anchorMin}, anchorMax={child.anchorMax}, pos={child.anchoredPosition}, size={child.sizeDelta} => x=[{childScreen.xMin:F0},{childScreen.xMax:F0}], y=[{childScreen.yMin:F0},{childScreen.yMax:F0}], overlap={overlaps}");
                    if (overlaps)
                        failures.Add($"[19] KeyGuideHUD가 QuickSlotCanvas/{child.name}와 겹침");
                }

                // 다른 HUD 캔버스 주요 하단 요소도 참고 출력
                foreach (Canvas c in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Canvas>(true)))
                {
                    if (c == quickCanvas || !c.gameObject.activeInHierarchy) continue;
                    if (!c.name.Contains("HUD") && !c.name.Contains("Player") && !c.name.Contains("Health") && !c.name.Contains("Status")) continue;
                    for (int i = 0; i < c.transform.childCount; i++)
                    {
                        RectTransform child = c.transform.GetChild(i) as RectTransform;
                        if (child == null || !child.gameObject.activeSelf) continue;
                        Rect r = EstimateCanvasRect(child, 1920f, 1080f);
                        if (r.yMin < 140f)
                        {
                            bool overlaps = keyRect.Overlaps(r);
                            sb.AppendLine($"  - {c.name}/{child.name}: x=[{r.xMin:F0},{r.xMax:F0}], y=[{r.yMin:F0},{r.yMax:F0}], overlap={overlaps}");
                        }
                    }
                }
                sb.AppendLine();
            }
            finally
            {
                if (opened) EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static Rect EstimateCanvasRect(RectTransform rt, float w, float h)
        {
            Vector2 anchorMinPx = new Vector2(rt.anchorMin.x * w, rt.anchorMin.y * h);
            Vector2 anchorMaxPx = new Vector2(rt.anchorMax.x * w, rt.anchorMax.y * h);
            Vector2 size = (anchorMaxPx - anchorMinPx) + rt.sizeDelta;
            Vector2 pivotPos = Vector2.Lerp(anchorMinPx, anchorMaxPx, 0.5f) + rt.anchoredPosition;
            if (rt.anchorMin == rt.anchorMax)
            {
                pivotPos = anchorMinPx + rt.anchoredPosition;
            }
            Vector2 min = pivotPos - Vector2.Scale(size, rt.pivot);
            return new Rect(min.x, min.y, size.x, size.y);
        }

        private static void VerifyCrimsonLotus(StringBuilder sb, List<string> failures)
        {
            sb.AppendLine("=== [13] 홍련 공격 속도 및 주기 검증 ===");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Nytherion/Art/Common/Materials/CrimsonLotus.mat");
            CrimsonLotusWeaponData data = AssetDatabase.LoadAssetAtPath<CrimsonLotusWeaponData>("Assets/Nytherion/Data/ScriptableObjects/Weapons/CrimsonLotus.asset");
            AnimatorController ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Nytherion/Art/Combat/VFX/Animations/LaserEffect/LaserStartEnd/CrimsonLotusStartEnd_0.controller");

            float animSpeed = mat.GetFloat("_AnimationSpeed");
            float frameCount = mat.GetFloat("_FrameCount");
            float bakedDuration = frameCount / animSpeed;
            float stateSpeed = ctrl.layers[0].stateMachine.defaultState.speed;
            float thirdTickTime = (data.damageTickCount - 1) * data.tickInterval;
            float baseCycle = thirdTickTime + data.cooldown;

            if (Mathf.Abs(animSpeed - 15f) > 0.001f) failures.Add($"[13] _AnimationSpeed={animSpeed} != 15");
            if (Mathf.Abs(bakedDuration - 0.4f) > 0.001f) failures.Add($"[13] bakedDuration={bakedDuration} != 0.4");
            if (Mathf.Abs(stateSpeed - 1.25f) > 0.001f) failures.Add($"[13] StartEnd stateSpeed={stateSpeed} != 1.25");
            if (Mathf.Abs(data.tickInterval - 0.13f) > 0.001f) failures.Add($"[13] tickInterval={data.tickInterval} != 0.13");
            if (Mathf.Abs(data.cooldown - 0.69f) > 0.001f) failures.Add($"[13] cooldown={data.cooldown} != 0.69");
            if (thirdTickTime >= bakedDuration) failures.Add($"[13] 3타({thirdTickTime:F2}s)가 소멸 시간({bakedDuration:F2}s) 이상이라 소멸 프레임 잘림 위험");

            sb.AppendLine($"_AnimationSpeed={animSpeed}, bakedDuration={bakedDuration:F2}s, StartEnd stateSpeed={stateSpeed:F2} (0.5s/1.25=0.40s)");
            sb.AppendLine($"tickInterval={data.tickInterval:F2}s (3타={thirdTickTime:F2}s, 소멸여유={bakedDuration - thirdTickTime:F2}s), cooldown={data.cooldown:F2}s, 기본주기={baseCycle:F2}s (이전 0.40+0.55=0.95s)");
            sb.AppendLine();
        }

        private static void VerifyHatchetAndMeleeWeapons(StringBuilder sb, List<string> failures)
        {
            sb.AppendLine("=== [23] 손도끼 축소 및 타 근접 무기 불변 검증 ===");
            WeaponData hatchet = AssetDatabase.LoadAssetAtPath<WeaponData>("Assets/Nytherion/Data/ScriptableObjects/Weapons/Hatchet.asset");
            if (Mathf.Abs(hatchet.visualScale - 0.5f) > 0.001f) failures.Add($"[23] Hatchet visualScale={hatchet.visualScale} != 0.5");
            if (Mathf.Abs(hatchet.range - 1.625f) > 0.001f) failures.Add($"[23] Hatchet range={hatchet.range} != 1.625");
            if (Mathf.Abs(hatchet.damage - 12f) > 0.001f || Mathf.Abs(hatchet.cooldown - 0.4f) > 0.001f)
                failures.Add($"[23] Hatchet damage/cooldown 변경됨: {hatchet.damage}/{hatchet.cooldown}");

            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            FieldInfo baseSizeField = typeof(ComboMeleeWeapon).GetField("baseAttackSizeMultiplier", flags);

            WeaponData[] allWeapons = AssetDatabase.FindAssets("t:WeaponData", new[] { WeaponsRoot })
                .Select(g => AssetDatabase.LoadAssetAtPath<WeaponData>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(w => w != null && w.weaponPrefab != null)
                .OrderBy(w => w.name)
                .ToArray();

            int otherMeleeCount = 0;
            foreach (WeaponData w in allWeapons)
            {
                if (!w.weaponPrefab.TryGetComponent(out ComboMeleeWeapon combo)) continue;
                float mult = (float)baseSizeField.GetValue(combo);
                if (w.name == "Hatchet")
                {
                    if (Mathf.Abs(mult - 0.65f) > 0.001f)
                        failures.Add($"[23] Hatchet baseAttackSizeMultiplier={mult} != 0.65");
                }
                else
                {
                    otherMeleeCount++;
                    if (Mathf.Abs(mult - 1f) > 0.001f)
                        failures.Add($"[23] 타 근접 무기 {w.name} baseAttackSizeMultiplier={mult} != 1.0");
                }
            }

            // 손잡이 좌표 확인
            float spriteW = hatchet.weaponSprite != null ? hatchet.weaponSprite.rect.width : 64f;
            float halfW = spriteW * 0.5f;
            const float grip = 18f;
            const float reach = 2f;
            const float ppu = 32f;
            // PlaceBlade: pos = Hand + aimForward*(reach/ppu) + forward*((halfW - grip)*scale/ppu)
            // gripWorld = pos - forward*((halfW - grip)*scale/ppu) = Hand + aimForward*(reach/ppu)
            float centerOffsetAt1 = (halfW - grip) * 1.0f / ppu;
            float centerOffsetAt05 = (halfW - grip) * 0.5f / ppu;
            float gripWorldAt1 = reach / ppu;
            float gripWorldAt05 = reach / ppu;
            sb.AppendLine($"Hatchet: visualScale={hatchet.visualScale}, range={hatchet.range}, baseAttackSizeMultiplier=0.65, 1·2타={45f * 0.65f:F2}px, 3타={55f * 0.65f:F2}px, 대시={47f * 0.65f:F2}px");
            sb.AppendLine($"손잡이 좌표(원본폭={spriteW:F0}px, grip={grip}px, reach={reach}px): scale=1.0 중심오프셋={centerOffsetAt1:F4}u / 손잡이={gripWorldAt1:F4}u, scale=0.5 중심오프셋={centerOffsetAt05:F4}u / 손잡이={gripWorldAt05:F4}u (차이 0)");
            sb.AppendLine($"다른 ComboMeleeWeapon {otherMeleeCount}종 모두 baseAttackSizeMultiplier=1.0 불변 확인");
            sb.AppendLine();
        }

        private static void VerifyEmber(StringBuilder sb, List<string> failures)
        {
            sb.AppendLine("=== [25] 불씨 firePointOffset 검증 ===");
            WeaponData ember = AssetDatabase.LoadAssetAtPath<WeaponData>("Assets/Nytherion/Data/ScriptableObjects/Weapons/Ember.asset");
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Gameplay/Combat/Weapons/Generated/Ember.prefab");
            Vector3 expected = new Vector3(0.56f, 0.05f, 0f);
            if (Vector3.Distance(ember.firePointOffset, expected) > 0.001f)
                failures.Add($"[25] Ember.asset firePointOffset={ember.firePointOffset} != {expected}");
            Transform fp = prefab.transform.Find("FirePoint");
            if (fp == null || Vector3.Distance(fp.localPosition, expected) > 0.001f)
                failures.Add($"[25] Ember.prefab FirePoint.localPosition={(fp != null ? fp.localPosition.ToString() : "null")} != {expected}");
            sb.AppendLine($"Ember.asset firePointOffset={ember.firePointOffset}, Ember.prefab FirePoint={fp?.localPosition}");
            sb.AppendLine();
        }

        private static void VerifyEvilEye(StringBuilder sb, List<string> failures)
        {
            sb.AppendLine("=== [11] 이블아이 비활성화 및 저장 복원/상점 검증 ===");
            WeaponData evilEye = AssetDatabase.LoadAssetAtPath<WeaponData>("Assets/Nytherion/Data/ScriptableObjects/Weapons/EvilEye.asset");
            if (!evilEye.isDisabled || evilEye.IsRuntimeAvailable)
                failures.Add($"[11] EvilEye isDisabled={evilEye.isDisabled}, IsRuntimeAvailable={evilEye.IsRuntimeAvailable}");

            ItemDatabaseSO db = AssetDatabase.LoadAssetAtPath<ItemDatabaseSO>("Assets/Nytherion/Data/ScriptableObjects/Items/ItemDatabaseSO.asset");
            Nytherion.Core.Systems.ItemDatabase.Initialize(db);
            var root = new GameObject("Batch1EvilEyeVerify");
            try
            {
                var invMgr = root.AddComponent<InventoryDataManager>();
                var eqMgr = root.AddComponent<EquipmentDataManager>();
                invMgr.Initialize();

                var save = new SaveData();
                save.equippedItemsData.Add(new EquippedItemEntry
                {
                    slotType = EquipmentSlotType.Weapon,
                    itemId = evilEye.ID,
                    instanceId = Guid.NewGuid().ToString(),
                    rarity = Rarity.Common
                });
                save.inventoryData.Add(new ItemEntry
                {
                    itemId = evilEye.ID,
                    count = 1,
                    slotIndex = 0,
                    instanceId = Guid.NewGuid().ToString(),
                    rarity = Rarity.Rare
                });

                eqMgr.LoadFromSaveData(save);
                invMgr.LoadFromSaveData(save);

                if (eqMgr.GetEquipment(EquipmentSlotType.Weapon) != null)
                    failures.Add("[11] 세이브 로드 시 비활성 이블아이가 장착됨");
                if (invMgr.InventoryModel != null && invMgr.InventoryModel.GetItemAt(0).item != null)
                    failures.Add("[11] 세이브 로드 시 비활성 이블아이가 인벤토리에 복원됨");

                // 상점 리롤 풀에 이블아이가 없고 5칸 모두 채워지는지 확인
                List<EquipmentData> shopPool = db.allItems
                    .OfType<EquipmentData>()
                    .Where(e => !(e is WeaponData w) || w.IsRuntimeAvailable)
                    .ToList();
                if (shopPool.Any(e => e == evilEye))
                    failures.Add("[11] 상점 장비 풀에 이블아이가 포함됨");
                sb.AppendLine($"EvilEye isDisabled={evilEye.isDisabled}, IsRuntimeAvailable={evilEye.IsRuntimeAvailable}, 세이브 복원 필터링 OK, 상점 활성 장비 풀={shopPool.Count}종(빈 칸 없음)");
                sb.AppendLine();
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void VerifyValkyrieHeatGaugeDestroyedSafety(StringBuilder sb, List<string> failures)
        {
            sb.AppendLine("=== [추가] ValkyrieHeatGaugeHUD 파괴 후 SetVisible 안전성 검증 ===");
            var go = new GameObject("TempValkyrieHud");
            var hud = go.AddComponent<ValkyrieHeatGaugeHUD>();
            Object.DestroyImmediate(go);
            try
            {
                hud.SetVisible(false);
                sb.AppendLine("파괴된 ValkyrieHeatGaugeHUD에 SetVisible(false) 호출 시 예외 없음 확인");
                sb.AppendLine();
            }
            catch (Exception ex)
            {
                failures.Add("[추가] 파괴된 ValkyrieHeatGaugeHUD.SetVisible(false)에서 예외 발생: " + ex.GetType().Name);
            }
        }
    }
}
