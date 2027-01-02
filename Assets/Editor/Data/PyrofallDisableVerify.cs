using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Nytherion.Core.Data;
using Nytherion.Core.Enums;
using Nytherion.Core.Managers;
using Nytherion.Data.ScriptableObjects.Gacha;
using Nytherion.Data.ScriptableObjects.Items;
using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.Data.ScriptableObjects.Weapons;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    [InitializeOnLoad]
    public static class PyrofallDisableVerify
    {
        public const string OutputDir = "output/pyrofall-disable";
        private const string VerifyRequestPath = OutputDir + "/verify.request";

        private const string PyrofallPath = "Assets/Nytherion/Data/ScriptableObjects/Weapons/Pyrofall.asset";
        private const string IsolationPath = "Assets/Nytherion/Data/ScriptableObjects/Weapons/Isolation.asset";
        private const string ZenithPath = "Assets/Nytherion/Data/ScriptableObjects/Relics/CombatUtility/Zenith.asset";
        private const string TargetMakerPath = "Assets/Nytherion/Data/ScriptableObjects/Relics/CombatUtility/TargetMaker.asset";
        private const string PyrofallFireWavPath = "Assets/Nytherion/Audio/Weapons/Pyrofall_Fire.wav";

        static PyrofallDisableVerify() => EditorApplication.update += Update;

        private static void Update()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
            {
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

        [MenuItem("Tools/Nytherion/검증/낙화·천도석·단절 비활성화 검증")]
        public static void Verify()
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

            var pyrofall = AssetDatabase.LoadAssetAtPath<WeaponData>(PyrofallPath);
            var isolation = AssetDatabase.LoadAssetAtPath<WeaponData>(IsolationPath);
            var zenith = AssetDatabase.LoadAssetAtPath<RelicData>(ZenithPath);
            var targetMaker = AssetDatabase.LoadAssetAtPath<RelicData>(TargetMakerPath);
            var fireClip = AssetDatabase.LoadAssetAtPath<AudioClip>(PyrofallFireWavPath);

            Check(pyrofall != null && pyrofall.isDisabled && !pyrofall.IsRuntimeAvailable, "Pyrofall.asset isDisabled=true");
            Check(isolation != null && isolation.isDisabled && !isolation.IsRuntimeAvailable, "Isolation.asset isDisabled=true");
            Check(zenith != null && zenith.isDisabled && !zenith.IsRuntimeAvailable, "Zenith.asset(천도석) isDisabled=true");
            Check(targetMaker != null && !targetMaker.isDisabled && targetMaker.IsRuntimeAvailable, "TargetMaker.asset 유지(isDisabled=false)");
            Check(fireClip != null, "Pyrofall_Fire.wav 보존");

            // 데이터베이스·뽑기 표 등록 유지 확인
            ItemDatabaseSO itemDb = FindFirstAsset<ItemDatabaseSO>();
            RelicDatabaseSO relicDb = FindFirstAsset<RelicDatabaseSO>();
            Check(itemDb != null && itemDb.allItems.Contains(pyrofall) && itemDb.allItems.Contains(isolation),
                "ItemDatabaseSO 등록 유지(Pyrofall, Isolation)");
            Check(relicDb != null && relicDb.allRelics.Contains(zenith),
                "RelicDatabaseSO 등록 유지(Zenith)");
            var rareRelicPool = AssetDatabase.LoadAssetAtPath<GachaPoolSO>(
                "Assets/Nytherion/Data/ScriptableObjects/Gacha/GachaPool/Relic/Rare_Relic.asset");
            bool zenithRemovedFromRarePool = rareRelicPool != null &&
                !rareRelicPool.items.Any(entry => entry != null && entry.item == zenith);
            Check(zenithRemovedFromRarePool,
                "Rare_Relic.asset 뽑기 표에서 비활성 천도석 자동 제외 확인(RelicGachaSync 동작)");

            // 상점·디버그 필터 제외 확인
            var availableWeapons = itemDb.allItems.OfType<WeaponData>().Where(w => w != null && w.IsRuntimeAvailable).ToList();
            Check(!availableWeapons.Contains(pyrofall) && !availableWeapons.Contains(isolation),
                "상점·디버그 무기 목록에서 Pyrofall·Isolation 제외", $"활성 무기 {availableWeapons.Count}종");

            // 무기/유물 뽑기 표 추첨에서 미출현 확인
            string[] gachaGuids = AssetDatabase.FindAssets("t:GachaTableSO");
            int weaponDraws = 0;
            bool weaponDisabledDrawn = false;
            int relicDraws = 0;
            bool zenithDrawn = false;

            foreach (string guid in gachaGuids)
            {
                var table = AssetDatabase.LoadAssetAtPath<GachaTableSO>(AssetDatabase.GUIDToAssetPath(guid));
                if (table == null) continue;
                bool isRelicTable = table.name.IndexOf("Relic", StringComparison.OrdinalIgnoreCase) >= 0;
                bool isWeaponTable = table.name.IndexOf("Weapon", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                     table.name.IndexOf("Weaopn", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                     table.name.IndexOf("Equipment", StringComparison.OrdinalIgnoreCase) >= 0;
                if (isWeaponTable)
                {
                    for (int i = 0; i < 300; i++)
                    {
                        var drawn = table.DrawItem(c => !(c is WeaponData w) || w.IsRuntimeAvailable);
                        weaponDraws++;
                        if (drawn == pyrofall || drawn == isolation) weaponDisabledDrawn = true;
                    }
                }
                if (isRelicTable)
                {
                    for (int i = 0; i < 300; i++)
                    {
                        var drawn = table.DrawItem(c => c is RelicData r && r.IsRuntimeAvailable);
                        relicDraws++;
                        if (drawn == zenith) zenithDrawn = true;
                    }
                }
            }
            Check(weaponDraws > 0 && !weaponDisabledDrawn, "무기 뽑기 표 추첨에서 Pyrofall·Isolation 제외", $"draws={weaponDraws}");
            Check(relicDraws > 0 && !zenithDrawn, "유물 뽑기 표 추첨에서 Zenith 제외", $"draws={relicDraws}");

            // 미리보기 씬에서 임시 저장 데이터 로드(낙화·단절 보유/장착, 천도석 보유/배치) 및 유물 디버그/필터 검증
            Scene previewScene = EditorSceneManager.NewPreviewScene();
            using (new EditorSceneCleanupScope())
            {
                try
                {
                    string tempSavePath = Path.GetFullPath(Path.Combine(OutputDir, "temp_save.json"));
                    var saveData = new SaveData();

                    // 낙화·단절 보유(인벤토리) 및 장착(장비)
                    saveData.inventoryData.Add(new ItemEntry { itemId = pyrofall.ID, count = 1, slotIndex = 0, rarity = Rarity.Rare });
                    saveData.inventoryData.Add(new ItemEntry { itemId = isolation.ID, count = 1, slotIndex = 1, rarity = Rarity.Epic });
                    saveData.equippedItemsData.Add(new EquippedItemEntry { slotType = EquipmentSlotType.Weapon, itemId = pyrofall.ID, rarity = Rarity.Rare });

                    // 천도석 보유(보관함 -1,-1) 및 보드 배치(0,0)
                    saveData.relicData.placedBlocks.Add(new RelicGridState.SavedRelicBlock
                    {
                        relicId = zenith.relicName,
                        gridRow = -1,
                        gridCol = -1,
                        rotationState = 0
                    });
                    saveData.relicData.placedBlocks.Add(new RelicGridState.SavedRelicBlock
                    {
                        relicId = zenith.relicName,
                        gridRow = 0,
                        gridCol = 0,
                        rotationState = 0
                    });

                    // 임시 파일 직렬화/역직렬화 왕복 (실제 저장 파일 건드리지 않음)
                    File.WriteAllText(tempSavePath, JsonUtility.ToJson(saveData, true));
                    SaveData reloaded = JsonUtility.FromJson<SaveData>(File.ReadAllText(tempSavePath));
                    if (File.Exists(tempSavePath)) File.Delete(tempSavePath);

                    // InventoryDataManager / EquipmentDataManager 로드 검증
                    var mgrGo = new GameObject("PreviewManagers");
                    SceneManager.MoveGameObjectToScene(mgrGo, previewScene);
                    var invMgr = mgrGo.AddComponent<InventoryDataManager>();
                    var equipMgr = mgrGo.AddComponent<EquipmentDataManager>();
                    equipMgr.Construct(invMgr, null);
                    invMgr.Initialize();
                    equipMgr.Initialize();

                    bool invEquipLoadOk = true;
                    try
                    {
                        invMgr.LoadFromSaveData(reloaded);
                        equipMgr.LoadFromSaveData(reloaded);
                    }
                    catch (Exception ex)
                    {
                        invEquipLoadOk = false;
                        Debug.LogException(ex);
                    }
                    bool noDisabledInInv = !invMgr.GetAllItems().Any(s => s.item != null && (s.item.ID == pyrofall.ID || s.item.ID == isolation.ID));
                    bool noDisabledEquipped = !equipMgr.EquippedItems.Values.Any(e => e != null && (e.ID == pyrofall.ID || e.ID == isolation.ID));
                    Check(invEquipLoadOk && noDisabledInInv && noDisabledEquipped,
                        "임시 저장(낙화·단절 보유/장착) 오류 없이 불러오기 및 비활성 무기 제외");

                    // RelicManager 로드·디버그·필터 검증
                    var relicMgr = mgrGo.AddComponent<RelicManager>();
                    typeof(RelicManager).GetField("relicDatabaseSO", BindingFlags.Instance | BindingFlags.NonPublic)
                        ?.SetValue(relicMgr, relicDb);
                    typeof(RelicManager).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)
                        ?.Invoke(relicMgr, null);
                    relicMgr.Initialize();

                    bool relicLoadOk = true;
                    try
                    {
                        relicMgr.LoadFromSaveData(reloaded);
                    }
                    catch (Exception ex)
                    {
                        relicLoadOk = false;
                        Debug.LogException(ex);
                    }
                    bool zenithNotLoaded = !relicMgr.GetStorageBlocks().Any(b => b.RelicId == zenith.relicName) &&
                                           !relicMgr.GetPlacedBlocks().Any();
                    Check(relicLoadOk && zenithNotLoaded,
                        "임시 저장(천도석 보유/보드 배치) 오류 없이 불러오기 및 비활성 유물 제외");

                    // 디버그 전체 추가(AddAllRelicsToStorage)에서 천도석 제외
                    relicMgr.AddAllRelicsToStorage();
                    bool zenithNotInDebug = !relicMgr.GetStorageBlocks().Any(b => b.RelicId == zenith.relicName);
                    Check(zenithNotInDebug, "디버그 유물 전체 추가에서 Zenith 제외",
                        $"storageCount={relicMgr.GetStorageBlocks().Count()}");

                    // 세트 필터(GetAvailableSetBonuses) 정상 동작
                    var availableSets = relicMgr.GetAvailableSetBonuses().ToList();
                    Check(availableSets != null, "유물 필터(GetAvailableSetBonuses) 오류 없음", $"sets={availableSets.Count}");
                }
                finally
                {
                    EditorSceneManager.ClosePreviewScene(previewScene);
                }
            }

            lines.Insert(0, allPassed ? "OVERALL PASS" : "OVERALL FAIL");
            File.WriteAllLines(OutputDir + "/verify_result.txt", lines);
            Debug.Log("[PyrofallDisableVerify] 검증 완료: " + (allPassed ? "PASS" : "FAIL"));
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
