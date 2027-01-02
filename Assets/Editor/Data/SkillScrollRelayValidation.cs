using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Nytherion.Core.Managers;
using Nytherion.Data.ScriptableObjects.Skill;
using Nytherion.UI.Skill;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    /// <summary>
    /// SkillUIController.BindStorageScrollRelays의 TryGetComponent 부착 및
    /// 보관함 칸 위 / 빈 배경에서의 ExecuteEvents.ExecuteHierarchy(OnScroll) 쪽 넘김을 검증한다.
    /// </summary>
    [InitializeOnLoad]
    public static class SkillScrollRelayValidation
    {
        public const string OutputDir = "output/skill-scroll-fix";
        public const string RequestPath = OutputDir + "/validate.request";
        public const string ResultPath = OutputDir + "/result.txt";

        private const string SkillsRoot = "Assets/Nytherion/Data/ScriptableObjects/Skill";

        static SkillScrollRelayValidation() => EditorApplication.update += Update;

        private static void Update()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            if (!File.Exists(RequestPath)) return;
            File.Delete(RequestPath);

            try
            {
                Run();
            }
            catch (Exception ex)
            {
                Directory.CreateDirectory(OutputDir);
                File.WriteAllText(ResultPath, "RESULT: FAIL\nEXCEPTION: " + ex, Encoding.UTF8);
                Debug.LogException(ex);
            }
        }

        [MenuItem("Tools/Nytherion/Validation/Skill Scroll Relay Validation")]
        public static void Run()
        {
            Directory.CreateDirectory(OutputDir);
            var sb = new StringBuilder();
            var failures = new List<string>();

            SkillData anySkill = AssetDatabase.FindAssets("t:SkillData", new[] { SkillsRoot })
                .Select(g => AssetDatabase.LoadAssetAtPath<SkillData>(AssetDatabase.GUIDToAssetPath(g)))
                .FirstOrDefault(s => s != null && s.IsRuntimeAvailable && s.icon != null);

            if (anySkill == null)
            {
                failures.Add("테스트용 활성 SkillData를 찾지 못했습니다.");
            }
            else
            {
                var root = new GameObject("SkillScrollRelayVerifyRoot", typeof(RectTransform), typeof(Canvas));
                try
                {
                    var ctrlPrefab = AssetDatabase.LoadAssetAtPath<SkillUIController>("Assets/Prefabs/Infrastructure/Managers/SkillUIController.prefab");
                    var equipPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/Skills/SkillEquipSlot.prefab");
                    var ctrl = Object.Instantiate(ctrlPrefab, root.transform, false);
                    var cg = root.AddComponent<CanvasGroup>();
                    var manager = root.AddComponent<SkillDataManager>();
                    manager.equippedSkills = new SkillData[3];
                    manager.storageSkills = Enumerable.Repeat(anySkill, 35).ToArray(); // 3 pages (16/page)

                    var dropGo = new GameObject("StorageDropArea", typeof(RectTransform), typeof(Image), typeof(SkillStorageArea));
                    dropGo.transform.SetParent(root.transform, false);

                    var contentGo = new GameObject("StorageContent", typeof(RectTransform), typeof(GridLayoutGroup));
                    contentGo.transform.SetParent(dropGo.transform, false);

                    var equipSlotGo = Object.Instantiate(equipPrefab, root.transform, false);
                    var equipSlot = equipSlotGo.GetComponent<SkillSlotUI>();
                    equipSlot.slotType = SkillSlotType.Equipped;

                    const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                    Type ctrlType = typeof(SkillUIController);
                    ctrlType.GetField("storageContent", flags).SetValue(ctrl, contentGo.transform);
                    ctrlType.GetField("storageDropArea", flags).SetValue(ctrl, dropGo.GetComponent<SkillStorageArea>());
                    ctrlType.GetField("skillDataManager", flags).SetValue(ctrl, manager);
                    ctrlType.GetField("equipSlots", flags).SetValue(ctrl, new[] { equipSlot });
                    typeof(UIPanelBase).GetField("controlledCanvasGroup", flags).SetValue(ctrl, cg);

                    ctrl.Initialize();

                    // 1) 컴포넌트가 실제로 부착되었는지 확인
                    bool hasAreaRelay = dropGo.TryGetComponent(out SkillStorageScrollRelay areaRelay) && areaRelay != null;
                    bool hasContentRelay = contentGo.TryGetComponent(out SkillStorageScrollRelay contentRelay) && contentRelay != null;
                    sb.AppendLine($"StorageDropArea relay attached: {hasAreaRelay}");
                    sb.AppendLine($"StorageContent relay attached: {hasContentRelay}");
                    if (!hasAreaRelay) failures.Add("StorageDropArea에 SkillStorageScrollRelay가 부착되지 않음");
                    if (!hasContentRelay) failures.Add("StorageContent에 SkillStorageScrollRelay가 부착되지 않음");

                    FieldInfo pageField = ctrlType.GetField("storagePage", flags);
                    FieldInfo slotsField = ctrlType.GetField("storageSlots", flags);
                    var storageSlots = (SkillSlotUI[])slotsField.GetValue(ctrl);
                    GameObject firstSlotIcon = storageSlots != null && storageSlots.Length > 0
                        ? (storageSlots[0].transform.Find("Icon")?.gameObject ?? storageSlots[0].gameObject)
                        : null;

                    if (firstSlotIcon == null)
                    {
                        failures.Add("생성된 보관함 첫 번째 슬롯을 찾지 못함");
                    }
                    else
                    {
                        ctrl.Open(false);
                        int page0 = (int)pageField.GetValue(ctrl);
                        sb.AppendLine($"Initial page: {page0}");

                        // 2) 보관함 칸(자식 Icon) 위에서 아래로 스크롤 -> 0 -> 1쪽
                        var downEvent = new PointerEventData(null) { scrollDelta = new Vector2(0f, -1f) };
                        GameObject handledSlotDown = ExecuteEvents.ExecuteHierarchy(firstSlotIcon, downEvent, ExecuteEvents.scrollHandler);
                        int pageAfterSlotDown = (int)pageField.GetValue(ctrl);
                        sb.AppendLine($"Slot scroll down (-1): handledBy={handledSlotDown?.name ?? "null"}, page={pageAfterSlotDown}");
                        if (handledSlotDown == null || pageAfterSlotDown != 1)
                            failures.Add($"보관함 칸 위 아래 스크롤 실패 (handledBy={handledSlotDown?.name ?? "null"}, page={pageAfterSlotDown}, expected=1)");

                        // 3) 보관함 빈 배경(StorageDropArea) 위에서 아래로 스크롤 -> 1 -> 2쪽
                        var bgDownEvent = new PointerEventData(null) { scrollDelta = new Vector2(0f, -1f) };
                        GameObject handledBgDown = ExecuteEvents.ExecuteHierarchy(dropGo, bgDownEvent, ExecuteEvents.scrollHandler);
                        int pageAfterBgDown = (int)pageField.GetValue(ctrl);
                        sb.AppendLine($"Background scroll down (-1): handledBy={handledBgDown?.name ?? "null"}, page={pageAfterBgDown}");
                        if (handledBgDown == null || pageAfterBgDown != 2)
                            failures.Add($"보관함 빈 배경 아래 스크롤 실패 (handledBy={handledBgDown?.name ?? "null"}, page={pageAfterBgDown}, expected=2)");

                        // 4) 보관함 칸 위에서 위로 스크롤 -> 2 -> 1쪽
                        var slotUpEvent = new PointerEventData(null) { scrollDelta = new Vector2(0f, 1f) };
                        GameObject handledSlotUp = ExecuteEvents.ExecuteHierarchy(firstSlotIcon, slotUpEvent, ExecuteEvents.scrollHandler);
                        int pageAfterSlotUp = (int)pageField.GetValue(ctrl);
                        sb.AppendLine($"Slot scroll up (+1): handledBy={handledSlotUp?.name ?? "null"}, page={pageAfterSlotUp}");
                        if (handledSlotUp == null || pageAfterSlotUp != 1)
                            failures.Add($"보관함 칸 위 위 스크롤 실패 (handledBy={handledSlotUp?.name ?? "null"}, page={pageAfterSlotUp}, expected=1)");

                        // 5) 보관함 빈 배경 위에서 위로 스크롤 -> 1 -> 0쪽
                        var bgUpEvent = new PointerEventData(null) { scrollDelta = new Vector2(0f, 1f) };
                        GameObject handledBgUp = ExecuteEvents.ExecuteHierarchy(dropGo, bgUpEvent, ExecuteEvents.scrollHandler);
                        int pageAfterBgUp = (int)pageField.GetValue(ctrl);
                        sb.AppendLine($"Background scroll up (+1): handledBy={handledBgUp?.name ?? "null"}, page={pageAfterBgUp}");
                        if (handledBgUp == null || pageAfterBgUp != 0)
                            failures.Add($"보관함 빈 배경 위 스크롤 실패 (handledBy={handledBgUp?.name ?? "null"}, page={pageAfterBgUp}, expected=0)");
                    }
                }
                finally
                {
                    Object.DestroyImmediate(root);
                }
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

            File.WriteAllText(ResultPath, header.ToString(), Encoding.UTF8);
            Debug.Log($"[SkillScrollRelayValidation] 완료: {(failures.Count == 0 ? "PASS" : "FAIL")} ({failures.Count} failures)");
        }
    }
}
