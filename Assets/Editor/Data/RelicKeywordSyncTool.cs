using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Nytherion.Core.Data;
using Nytherion.Core.Enums;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.GamePlay.Relics;
using Nytherion.UI.RelicBoard;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using VContainer;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    /// <summary>
    /// 확정 분류표(Assets/Editor/Data/RelicKeywordsTable.json)를 읽어 유물 에셋의 keywords 필드만 동기화하고 검증한다.
    /// </summary>
    public static class RelicKeywordSyncTool
    {
        public const string TableAssetPath = "Assets/Editor/Data/RelicKeywordsTable.json";
        private const string RelicsDataRoot = "Assets/Nytherion/Data/ScriptableObjects/Relics";

        [Serializable]
        private sealed class KeywordTableEntry
        {
            public string asset;
            public string name;
            public string[] keywords;
        }

        public static Dictionary<string, RelicKeyword> LoadKeywordTable()
        {
            if (!File.Exists(TableAssetPath))
            {
                throw new FileNotFoundException("유물 효과 분류표 JSON을 찾을 수 없습니다.", TableAssetPath);
            }

            string json = File.ReadAllText(TableAssetPath);
            List<KeywordTableEntry> entries = JsonConvert.DeserializeObject<List<KeywordTableEntry>>(json);
            if (entries == null || entries.Count == 0)
            {
                throw new InvalidOperationException("유물 효과 분류표가 비어 있습니다.");
            }

            var table = new Dictionary<string, RelicKeyword>(StringComparer.OrdinalIgnoreCase);
            foreach (KeywordTableEntry entry in entries)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.asset))
                {
                    throw new InvalidOperationException("유물 효과 분류표에 경로가 비어 있는 항목이 있습니다.");
                }

                string normalizedPath = NormalizePath(entry.asset);
                if (table.ContainsKey(normalizedPath))
                {
                    throw new InvalidOperationException($"유물 효과 분류표에 중복된 에셋 경로가 있습니다: {normalizedPath}");
                }

                RelicKeyword flags = RelicKeyword.None;
                if (entry.keywords != null)
                {
                    foreach (string keywordName in entry.keywords)
                    {
                        if (!Enum.TryParse(keywordName, false, out RelicKeyword parsed) || parsed == RelicKeyword.None)
                        {
                            throw new InvalidOperationException(
                                $"유물 '{normalizedPath}'에 알 수 없는 효과 키워드가 있습니다: '{keywordName}'");
                        }
                        flags |= parsed;
                    }
                }

                table.Add(normalizedPath, flags);
            }

            return table;
        }

        [MenuItem("Tools/Nytherion/유물/효과 분류 동기화")]
        public static void SyncKeywordsMenu()
        {
            int changed = SyncKeywordsFromTable(out int totalRelics, out int mappedCount);
            Debug.Log($"[RelicKeywordSync] 동기화 완료: 전체={totalRelics}, 표 매핑={mappedCount}, 변경={changed}");
        }

        /// <summary>
        /// 분류표 기준으로 모든 RelicData 에셋의 keywords 필드만 갱신한다.
        /// 표에 없는 유물(비활성 등)은 None으로 설정하며, 값이 이미 같으면 Dirty 처리하지 않는다.
        /// </summary>
        public static int SyncKeywordsFromTable(out int totalRelics, out int mappedCount)
        {
            Dictionary<string, RelicKeyword> table = LoadKeywordTable();
            string[] guids = AssetDatabase.FindAssets("t:RelicData", new[] { RelicsDataRoot });

            var foundPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int changed = 0;
            mappedCount = 0;
            totalRelics = 0;

            foreach (string guid in guids)
            {
                string path = NormalizePath(AssetDatabase.GUIDToAssetPath(guid));
                RelicData relic = AssetDatabase.LoadAssetAtPath<RelicData>(path);
                if (relic == null) continue;

                totalRelics++;
                foundPaths.Add(path);

                bool inTable = table.TryGetValue(path, out RelicKeyword target);
                if (inTable)
                {
                    mappedCount++;
                }
                else
                {
                    target = RelicKeyword.None;
                }

                if (relic.keywords != target)
                {
                    relic.keywords = target;
                    EditorUtility.SetDirty(relic);
                    changed++;
                }
            }

            List<string> missingInProject = table.Keys.Where(p => !foundPaths.Contains(p)).ToList();
            if (missingInProject.Count > 0)
            {
                throw new InvalidOperationException(
                    $"분류표에 있지만 프로젝트에 없는 유물 에셋({missingInProject.Count}): {string.Join(", ", missingInProject.Take(10))}");
            }

            if (changed > 0)
            {
                AssetDatabase.SaveAssets();
            }

            return changed;
        }

        [MenuItem("Tools/Nytherion/유물/효과 분류 검증")]
        public static void ValidateActiveRelicKeywordsMenu()
        {
            bool ok = ValidateKeywords(out List<string> warnings, out List<string> errors);
            foreach (string w in warnings)
            {
                Debug.LogWarning($"[RelicKeywordSync] {w}");
            }
            foreach (string e in errors)
            {
                Debug.LogError($"[RelicKeywordSync] {e}");
            }

            if (ok && warnings.Count == 0)
            {
                Debug.Log("[RelicKeywordSync] 검증 통과: 모든 활성 유물에 효과가 지정되어 있으며 분류표와 일치합니다.");
            }
            else
            {
                Debug.LogWarning($"[RelicKeywordSync] 검증 완료: 경고={warnings.Count}, 불일치={errors.Count}");
            }
        }

        /// <summary>
        /// 활성 유물 중 keywords가 None인 항목을 경고로 수집하고, 모든 에셋이 분류표와 일치하는지 검사한다.
        /// </summary>
        public static bool ValidateKeywords(out List<string> activeNoneWarnings, out List<string> tableMismatches)
        {
            activeNoneWarnings = new List<string>();
            tableMismatches = new List<string>();

            Dictionary<string, RelicKeyword> table = LoadKeywordTable();
            RelicDatabaseSO db = AssetDatabase.LoadAssetAtPath<RelicDatabaseSO>(RelicsDataRoot + "/RelicDatabase.asset");
            var activeDbPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (db != null && db.allRelics != null)
            {
                foreach (RelicData r in db.allRelics)
                {
                    if (r != null && r.IsRuntimeAvailable)
                    {
                        activeDbPaths.Add(NormalizePath(AssetDatabase.GetAssetPath(r)));
                    }
                }
            }

            string[] guids = AssetDatabase.FindAssets("t:RelicData", new[] { RelicsDataRoot });
            var foundPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (string guid in guids)
            {
                string path = NormalizePath(AssetDatabase.GUIDToAssetPath(guid));
                RelicData relic = AssetDatabase.LoadAssetAtPath<RelicData>(path);
                if (relic == null) continue;

                foundPaths.Add(path);

                bool isActiveInDb = db != null ? activeDbPaths.Contains(path) : relic.IsRuntimeAvailable;
                if (isActiveInDb && relic.keywords == RelicKeyword.None)
                {
                    activeNoneWarnings.Add($"활성 유물인데 keywords가 None입니다: {relic.koreanName} ({path})");
                }

                RelicKeyword expected = table.TryGetValue(path, out RelicKeyword mapped) ? mapped : RelicKeyword.None;
                if (relic.keywords != expected)
                {
                    tableMismatches.Add($"{path}: actual={relic.keywords}, expected={expected}");
                }
            }

            foreach (string tablePath in table.Keys)
            {
                if (!foundPaths.Contains(tablePath))
                {
                    tableMismatches.Add($"분류표 에셋 누락: {tablePath}");
                }
            }

            return activeNoneWarnings.Count == 0 && tableMismatches.Count == 0;
        }

        private static string NormalizePath(string path) => path.Replace('\\', '/');

        /// <summary>
        /// 배치모드에서 효과 동기화(2회 멱등성) -> 유물창 v2 적용·검증 -> 효과/세트 필터 전체 기능 검증 및 3장 캡처를 수행한다.
        /// </summary>
        public static void RunFullKeywordVerificationBatch()
        {
            const string outDir = "output/relic-keyword";
            Directory.CreateDirectory(outDir);
            var sb = new StringBuilder();
            bool allPass = true;

            try
            {
                // 1) 동기화 2회 실행 (멱등성 확인)
                int expectedTableCount = LoadKeywordTable().Count;
                int changed1 = SyncKeywordsFromTable(out int totalRelics, out int mappedCount);
                int changed2 = SyncKeywordsFromTable(out _, out _);
                bool syncOk = mappedCount == expectedTableCount && changed2 == 0;
                allPass &= syncOk;
                sb.AppendLine($"{(syncOk ? "PASS" : "FAIL")} [1-동기화] 전체={totalRelics}, 표 매핑={mappedCount}/{expectedTableCount}, 1차변경={changed1}, 2차변경={changed2}");

                // 2) 에셋 키워드 검증 (활성 유물 None 경고 0건 및 표 불일치 0건 필수)
                bool valOk = ValidateKeywords(out List<string> warnings, out List<string> mismatches);
                allPass &= valOk;
                sb.AppendLine($"{(valOk ? "PASS" : "FAIL")} [2-에셋검증] 활성None경고={warnings.Count}, 표불일치={mismatches.Count}");
                foreach (string w in warnings.Take(10)) sb.AppendLine("  WARN: " + w);
                foreach (string m in mismatches.Take(10)) sb.AppendLine("  MISMATCH: " + m);

                // 3) 유물창 확정 디자인 v2 적용 및 기존 검증
                RelicWindowSetup.ApplyAndVerify();
                string winVerPath = RelicWindowSetup.Output + "/verification.txt";
                string winVerText = File.Exists(winVerPath) ? File.ReadAllText(winVerPath) : "MISSING";
                bool winOk = winVerText.Contains("OVERALL: PASS");
                allPass &= winOk;
                sb.AppendLine($"{(winOk ? "PASS" : "FAIL")} [3-유물창기존검증] RelicWindowSetup OVERALL={(winOk ? "PASS" : "FAIL")}");
                if (!winOk)
                {
                    foreach (string line in winVerText.Split('\n').Where(l => l.TrimStart().StartsWith("FAIL")))
                        sb.AppendLine("  WIN_FAIL: " + line.Trim());
                }

                // 4) 실제 저장된 GameScene 복제본으로 필터 기능 전수 검증 + 3장 캡처
                bool runtimeOk = VerifyFilterRuntimeAndCapture(outDir, sb);
                allPass &= runtimeOk;
            }
            catch (Exception ex)
            {
                allPass = false;
                sb.AppendLine("FAIL [EXCEPTION] " + ex);
            }

            sb.AppendLine($"OVERALL: {(allPass ? "PASS" : "FAIL")}");
            File.WriteAllText(outDir + "/verification.txt", sb.ToString());
            Debug.Log("[RelicKeywordSync] Verification finished: " + (allPass ? "PASS" : "FAIL"));
        }

        private static bool VerifyFilterRuntimeAndCapture(string outDir, StringBuilder sb)
        {
            const string scenePath = "Assets/Scenes/GameScene.unity";
            Scene scene = SceneManager.GetSceneByPath(scenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);

            var tempObjects = new List<GameObject>();
            try
            {
                GameSceneUIRefs refs = scene.GetRootGameObjects()
                    .SelectMany(r => r.GetComponentsInChildren<GameSceneUIRefs>(true))
                    .FirstOrDefault();
                Transform srcWinRoot = refs?.RelicCanvasGroup?.transform.Find("RelicWindowRoot");
                if (srcWinRoot == null)
                {
                    sb.AppendLine("FAIL [4-필터런타임] RelicWindowRoot 누락");
                    return false;
                }

                RelicDatabaseSO db = AssetDatabase.LoadAssetAtPath<RelicDatabaseSO>(RelicsDataRoot + "/RelicDatabase.asset");
                RelicDismantleRewards rewards = AssetDatabase.LoadAssetAtPath<RelicDismantleRewards>(RelicsDataRoot + "/RelicDismantleRewards.asset");
                GameObject setEntryPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/Relic/Window/SetStatusEntry_Window.prefab");
                List<RelicData> allAvail = db.allRelics.Where(r => r != null && r.IsRuntimeAvailable).ToList();
                Dictionary<string, RelicKeyword> table = LoadKeywordTable();

                var camGo = new GameObject("TempKeywordVerifyCam", typeof(Camera));
                tempObjects.Add(camGo);
                Camera cam = camGo.GetComponent<Camera>();
                cam.orthographic = true;
                cam.orthographicSize = 540f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color32(42, 50, 54, 255);
                cam.cullingMask = 1 << LayerMask.NameToLayer("UI");
                cam.nearClipPlane = -100f;
                cam.farClipPlane = 100f;

                var canvasGo = new GameObject("TempKeywordVerifyCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                tempObjects.Add(canvasGo);
                canvasGo.layer = LayerMask.NameToLayer("UI");
                Canvas canvas = canvasGo.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = 10f;
                canvas.referencePixelsPerUnit = 32f;
                CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.matchWidthOrHeight = 0.5f;
                scaler.referencePixelsPerUnit = 32f;
                ((RectTransform)canvasGo.transform).sizeDelta = new Vector2(1920f, 1080f);

                GameObject cloneRoot = Object.Instantiate(srcWinRoot.gameObject, canvas.transform, false);
                RelicGridUI gridUI = cloneRoot.GetComponentInChildren<RelicGridUI>(true);
                RelicTooltip tooltip = cloneRoot.GetComponentInChildren<RelicTooltip>(true);
                RelicDismantlePanel dismantle = cloneRoot.GetComponentInChildren<RelicDismantlePanel>(true);
                RectTransform setContent = cloneRoot.transform.Find("SetPanel/Viewport/Content") as RectTransform;

                var host = new GameObject("TempKeywordManagersHost");
                tempObjects.Add(host);
                RelicManager rm = host.AddComponent<RelicManager>();
                SetField(rm, "relicDatabaseSO", db);
                SetField(rm, "dismantleRewards", rewards);
                InvokeMethod(rm, "Awake");
                rm.Initialize();

                CurrencyDataManager currency = host.AddComponent<CurrencyDataManager>();
                InvokeMethod(currency, "Awake");
                currency.Initialize();

                var dummyDeps = new GameObject("TempKeywordNullDeps");
                tempObjects.Add(dummyDeps);
                dummyDeps.SetActive(false);
                AudioManager dummyAudio = dummyDeps.AddComponent<AudioManager>();
                InputManager dummyInput = dummyDeps.AddComponent<InputManager>();

                var builder = new ContainerBuilder();
                builder.RegisterInstance(rm);
                builder.RegisterInstance(gridUI);
                builder.RegisterInstance(tooltip);
                builder.RegisterInstance(currency);
                builder.RegisterInstance(dummyAudio);
                builder.RegisterInstance(dummyInput);
                IObjectResolver resolver = builder.Build();

                try
                {
                    InvokeMethod(tooltip, "Awake");
                    gridUI.Construct(rm, resolver);
                    gridUI.BindDismantle(currency, null, tooltip);
                    SetField(gridUI, "rootCanvas", canvas);
                    var initEnum = gridUI.Initialize();
                    while (initEnum.MoveNext()) { }

                    RelicEffectStatusUI statusUI = host.AddComponent<RelicEffectStatusUI>();
                    statusUI.Initialize(rm, setContent, null, setEntryPrefab, null, tooltip);

                    var storageField = typeof(RelicManager).GetField("storageBlocks", BindingFlags.Instance | BindingFlags.NonPublic);
                    var storage = (List<RelicBlock>)storageField.GetValue(rm);
                    rm.LoadFromSaveData(new SaveData());

                    var pathByBlock = new Dictionary<RelicBlock, string>();
                    foreach (RelicData r in allAvail)
                    {
                        string assetPath = NormalizePath(AssetDatabase.GetAssetPath(r));
                        RelicBlock blk = new RelicBlock(Object.Instantiate(r));
                        storage.Add(blk);
                        pathByBlock[blk] = assetPath;
                    }
                    gridUI.RefreshAllUISync();

                    // [4-A] 18개 효과 각각 필터링 결과가 keywords.json 표와 정확히 일치하는지
                    var kwFailures = new List<string>();
                    foreach (RelicKeyword kw in RelicWindowTextUtility.OrderedFilterKeywords)
                    {
                        gridUI.SelectStorageFilterKeywordForTest(kw);
                        HashSet<string> actual = storage
                            .Where(gridUI.IsStorageVisible)
                            .Select(b => pathByBlock[b])
                            .ToHashSet(StringComparer.OrdinalIgnoreCase);
                        HashSet<string> expected = table
                            .Where(kv => (kv.Value & kw) != 0)
                            .Select(kv => kv.Key)
                            .ToHashSet(StringComparer.OrdinalIgnoreCase);
                        if (!actual.SetEquals(expected))
                        {
                            kwFailures.Add($"{kw}: actual={actual.Count}, expected={expected.Count}");
                        }
                    }
                    gridUI.SelectStorageFilterKeywordForTest(RelicKeyword.None);
                    bool kwMatchOk = kwFailures.Count == 0;
                    sb.AppendLine($"{(kwMatchOk ? "PASS" : "FAIL")} [4-효과18종필터] 18개 효과 결과 표 일치{(kwMatchOk ? " (18/18)" : ": " + string.Join("; ", kwFailures))}");

                    // [4-B] 세트 필터 기존 동작 유지
                    var setFailures = new List<string>();
                    List<RelicSetBonusData> sets = rm.GetAvailableSetBonuses().ToList();
                    foreach (RelicSetBonusData set in sets)
                    {
                        gridUI.SelectStorageFilterSetForTest(set);
                        int actualCount = storage.Count(gridUI.IsStorageVisible);
                        int expectedCount = allAvail.Count(r => r.synergySetBonusData == set);
                        if (actualCount != expectedCount || gridUI.SelectedStorageFilterKeyword != RelicKeyword.None)
                            setFailures.Add($"{set.name}: {actualCount}!={expectedCount}");
                    }
                    gridUI.SelectStorageFilterSetForTest(null);
                    bool setFilterOk = setFailures.Count == 0 && sets.Count > 0;
                    sb.AppendLine($"{(setFilterOk ? "PASS" : "FAIL")} [5-세트필터] 세트 필터 기존 동작 유지({sets.Count}개 세트{(setFilterOk ? "" : ", 실패: " + string.Join("; ", setFailures))})");

                    // [4-C] 탭 전환·선택 유지·재오픈 탭·전체 복귀·스크롤 끝·언어 전환·버튼 폭 160px 검사
                    var flowFailures = new List<string>();
                    LocalizationText.SetTemporaryLanguage(SupportedLanguage.Korean);
                    gridUI.HandleLanguageChanged();

                    Button setTabBtn = cloneRoot.transform.Find("FilterPanel/SetTab")?.GetComponent<Button>();
                    Button effectTabBtn = cloneRoot.transform.Find("FilterPanel/EffectTab")?.GetComponent<Button>();
                    TMP_Text setTabLbl = cloneRoot.transform.Find("FilterPanel/SetTab/Label")?.GetComponent<TMP_Text>();
                    TMP_Text effectTabLbl = cloneRoot.transform.Find("FilterPanel/EffectTab/Label")?.GetComponent<TMP_Text>();
                    TMP_Text btnLbl = cloneRoot.transform.Find("FilterButton/Label")?.GetComponent<TMP_Text>();
                    GameObject scrollHint = cloneRoot.transform.Find("FilterPanel/ScrollHint")?.gameObject;
                    Transform contentTr = cloneRoot.transform.Find("FilterPanel/Viewport/Content");

                    // 처음 열면 세트 탭
                    gridUI.ToggleStorageFilter();
                    if (!gridUI.IsStorageFilterOpen || gridUI.ActiveStorageFilterTab != RelicFilterTab.Set)
                        flowFailures.Add("초기오픈 세트탭 아님");

                    // 세트 탭 스크롤 끝 확인
                    int setMaxScroll = gridUI.StorageFilterMaxScrollRow;
                    if (setMaxScroll > 0)
                    {
                        if (scrollHint == null || !scrollHint.activeSelf) flowFailures.Add("세트탭 스크롤0 ScrollHint 미표시");
                        gridUI.ScrollStorageFilterForTest(setMaxScroll);
                        if (scrollHint == null || scrollHint.activeSelf) flowFailures.Add("세트탭 끝스크롤 ScrollHint 미숨김");
                    }

                    // 효과 탭 클릭: 창 유지, 선택 유지, 스크롤 0 리셋
                    effectTabBtn.onClick.Invoke();
                    if (!gridUI.IsStorageFilterOpen || gridUI.ActiveStorageFilterTab != RelicFilterTab.Effect || gridUI.StorageFilterScrollRow != 0)
                        flowFailures.Add("효과탭 전환 실패");

                    // 효과 탭 스크롤 끝 확인
                    int effMaxScroll = gridUI.StorageFilterMaxScrollRow;
                    if (effMaxScroll != 3) flowFailures.Add($"효과탭 maxScroll={effMaxScroll}!=3");
                    if (scrollHint == null || !scrollHint.activeSelf) flowFailures.Add("효과탭 스크롤0 ScrollHint 미표시");
                    gridUI.ScrollStorageFilterForTest(effMaxScroll);
                    if (scrollHint == null || scrollHint.activeSelf) flowFailures.Add("효과탭 끝스크롤 ScrollHint 미숨김");
                    gridUI.ScrollStorageFilterForTest(-1);
                    if (scrollHint == null || !scrollHint.activeSelf) flowFailures.Add("효과탭 위로스크롤 ScrollHint 미복구");

                    // 전체 상태에서 닫았다 다시 열면 마지막에 본 탭(효과)
                    gridUI.CloseStorageFilter();
                    gridUI.ToggleStorageFilter();
                    if (gridUI.ActiveStorageFilterTab != RelicFilterTab.Effect)
                        flowFailures.Add("전체상태 마지막탭(효과) 미복구");

                    // 세트 선택 -> 세트 탭으로 열리고, 효과 탭 눌러도 세트 선택 유지
                    RelicSetBonusData sampleSet = sets[0];
                    gridUI.SelectStorageFilterSetForTest(sampleSet);
                    gridUI.ToggleStorageFilter();
                    if (gridUI.ActiveStorageFilterTab != RelicFilterTab.Set) flowFailures.Add("세트선택후 세트탭 미오픈");
                    effectTabBtn.onClick.Invoke();
                    if (!gridUI.IsStorageFilterOpen || gridUI.SelectedStorageFilterSet != sampleSet || gridUI.SelectedStorageFilterKeyword != RelicKeyword.None)
                        flowFailures.Add("탭전환시 세트선택 미유지");

                    // 효과 탭에서 공격 속도(인덱스 2: 0=전체, 1=공격력, 2=공격 속도) 클릭 -> 창 닫힘, 세트 해제, 버튼 글자 갱신
                    Button attackSpeedBtn = contentTr.Find("FilterOption_2")?.GetComponent<Button>();
                    attackSpeedBtn.onClick.Invoke();
                    if (gridUI.IsStorageFilterOpen || gridUI.SelectedStorageFilterKeyword != RelicKeyword.AttackSpeed ||
                        gridUI.SelectedStorageFilterSet != null || btnLbl.text != "공격 속도")
                        flowFailures.Add($"공격속도 클릭 실패(open={gridUI.IsStorageFilterOpen},kw={gridUI.SelectedStorageFilterKeyword},btn={btnLbl.text})");

                    // 다시 열면 효과 탭으로 열림
                    gridUI.ToggleStorageFilter();
                    if (gridUI.ActiveStorageFilterTab != RelicFilterTab.Effect) flowFailures.Add("효과선택후 효과탭 미오픈");

                    // 언어 전환 (열린 상태에서 EN -> KR): 영어 버튼은 "Atk Speed", 목록은 "Attack Speed"
                    LocalizationText.SetTemporaryLanguage(SupportedLanguage.English);
                    gridUI.HandleLanguageChanged();
                    TMP_Text opt0Lbl = contentTr.Find("FilterOption_0/Label")?.GetComponent<TMP_Text>();
                    TMP_Text opt2Lbl = contentTr.Find("FilterOption_2/Label")?.GetComponent<TMP_Text>();
                    if (setTabLbl.text != "Set" || effectTabLbl.text != "Effect" || btnLbl.text != "Atk Speed" ||
                        opt0Lbl.text != "All" || opt2Lbl.text != "Attack Speed" || gridUI.ActiveStorageFilterTab != RelicFilterTab.Effect)
                        flowFailures.Add($"EN전환 실패(tab={setTabLbl.text}/{effectTabLbl.text},btn={btnLbl.text},opt0={opt0Lbl.text},opt2={opt2Lbl.text})");

                    LocalizationText.SetTemporaryLanguage(SupportedLanguage.Korean);
                    gridUI.HandleLanguageChanged();
                    if (setTabLbl.text != "세트" || effectTabLbl.text != "효과" || btnLbl.text != "공격 속도" ||
                        opt0Lbl.text != "전체" || opt2Lbl.text != "공격 속도")
                        flowFailures.Add($"KR복귀 실패(tab={setTabLbl.text}/{effectTabLbl.text},btn={btnLbl.text})");

                    // 전체 복귀 (row 0 클릭)
                    Button allBtn = contentTr.Find("FilterOption_0")?.GetComponent<Button>();
                    allBtn.onClick.Invoke();
                    if (gridUI.IsStorageFilterOpen || gridUI.SelectedStorageFilterKeyword != RelicKeyword.None ||
                        gridUI.SelectedStorageFilterSet != null || btnLbl.text != "전체")
                        flowFailures.Add("전체 복귀 실패");

                    // 18개 효과 버튼 폭(160px) 및 목록 폭(180px) 한/영 잘림 검사
                    var krButtonOver = new List<string>();
                    var enButtonOver = new List<string>();
                    var optionOver = new List<string>();
                    btnLbl.fontSize = RelicWindowTextUtility.SmallFontSize;
                    foreach (RelicKeyword kw in RelicWindowTextUtility.OrderedFilterKeywords)
                    {
                        LocalizationText.SetTemporaryLanguage(SupportedLanguage.Korean);
                        string krBtn = RelicWindowTextUtility.GetKeywordButtonDisplayName(kw);
                        string krOpt = RelicWindowTextUtility.GetKeywordDisplayName(kw);
                        LocalizationText.SetTemporaryLanguage(SupportedLanguage.English);
                        string enBtn = RelicWindowTextUtility.GetKeywordButtonDisplayName(kw);
                        string enOpt = RelicWindowTextUtility.GetKeywordDisplayName(kw);

                        float krBtnW = btnLbl.GetPreferredValues(krBtn).x;
                        float enBtnW = btnLbl.GetPreferredValues(enBtn).x;
                        float krOptW = btnLbl.GetPreferredValues(krOpt).x;
                        float enOptW = btnLbl.GetPreferredValues(enOpt).x;
                        if (krBtnW > RelicWindowLayout.FilterButtonLabelMaxWidthPx + 0.5f)
                            krButtonOver.Add($"KR:{krBtn}({krBtnW:F0}px)");
                        if (enBtnW > RelicWindowLayout.FilterButtonLabelMaxWidthPx + 0.5f)
                            enButtonOver.Add($"EN:{enBtn}({enBtnW:F0}px)");
                        if (krOptW > RelicWindowLayout.FilterOptionLabelMaxWidthPx + 0.5f)
                            optionOver.Add($"KR:{krOpt}({krOptW:F0}px)");
                        if (enOptW > RelicWindowLayout.FilterOptionLabelMaxWidthPx + 0.5f)
                            optionOver.Add($"EN:{enOpt}({enOptW:F0}px)");
                    }
                    LocalizationText.SetTemporaryLanguage(SupportedLanguage.Korean);

                    bool flowOk = flowFailures.Count == 0 && krButtonOver.Count == 0 && enButtonOver.Count == 0 && optionOver.Count == 0;
                    sb.AppendLine($"{(flowOk ? "PASS" : "FAIL")} [6-탭/선택/언어/스크롤/폭] 흐름오류={flowFailures.Count}, KR버튼160px초과={krButtonOver.Count}, EN버튼160px초과={enButtonOver.Count}, 목록180px초과={optionOver.Count}" +
                                  (flowFailures.Count > 0 ? " | " + string.Join("; ", flowFailures) : "") +
                                  (enButtonOver.Count > 0 ? " | EN버튼초과: " + string.Join(", ", enButtonOver) : ""));

                    // [4-D] 분해 창 필터 적용 확인
                    gridUI.SelectStorageFilterKeywordForTest(RelicKeyword.AttackSpeed);
                    int expectedAttackSpeedCount = table.Count(kv => (kv.Value & RelicKeyword.AttackSpeed) != 0);
                    dismantle.Toggle();
                    dismantle.MaxRarityDropdown.value = (int)Rarity.Legendary;
                    dismantle.StageByRarity();
                    var staged = rm.GetDismantleBlocks();
                    bool dismantleOk = staged.Count == expectedAttackSpeedCount &&
                                       staged.All(b => (b.SourceData.keywords & RelicKeyword.AttackSpeed) != 0);
                    dismantle.Close();
                    sb.AppendLine($"{(dismantleOk ? "PASS" : "FAIL")} [7-분해창필터] 공격속도 필터 일괄등록={staged.Count}/{expectedAttackSpeedCount}");

                    // [4-E] 캡처 3장 (효과 탭, 세트 탭, 공격 속도 선택 결과)
                    gridUI.SelectStorageFilterKeywordForTest(RelicKeyword.None);
                    LocalizationText.SetTemporaryLanguage(SupportedLanguage.Korean);
                    gridUI.HandleLanguageChanged();

                    // 보드에 일부 유물 장착 (보기 좋게)
                    Vector2Int[] boardPos =
                    {
                        new Vector2Int(0,0), new Vector2Int(1,0), new Vector2Int(2,0),
                        new Vector2Int(1,1), new Vector2Int(2,1), new Vector2Int(3,1), new Vector2Int(4,1),
                        new Vector2Int(0,2), new Vector2Int(2,2), new Vector2Int(3,2),
                        new Vector2Int(1,3), new Vector2Int(3,3)
                    };
                    for (int i = 0; i < boardPos.Length && storage.Count > 0; i++)
                    {
                        RelicBlock blk = storage[0];
                        rm.StartDraggingFromStorage(blk);
                        rm.EndDrag(boardPos[i]);
                    }
                    gridUI.SetStoragePage(0);
                    gridUI.RefreshAllUISync();
                    statusUI.Refresh();
                    tooltip.Hide();

                    // 1) 효과 탭 캡처
                    gridUI.ToggleStorageFilter();
                    gridUI.SwitchStorageFilterTabForTest(RelicFilterTab.Effect);
                    RenderCameraToPng(cam, outDir + "/effect_tab.png");

                    // 2) 세트 탭 캡처
                    gridUI.SwitchStorageFilterTabForTest(RelicFilterTab.Set);
                    RenderCameraToPng(cam, outDir + "/set_tab.png");

                    // 3) 공격 속도 선택 결과 캡처
                    gridUI.SelectStorageFilterKeywordForTest(RelicKeyword.AttackSpeed);
                    gridUI.RefreshAllUISync();
                    RenderCameraToPng(cam, outDir + "/attack_speed_selected.png");

                    sb.AppendLine("PASS [8-캡처] 3장 저장 완료 (effect_tab.png, set_tab.png, attack_speed_selected.png)");

                    return kwMatchOk && setFilterOk && flowOk && dismantleOk;
                }
                finally
                {
                    resolver.Dispose();
                    LocalizationText.SetTemporaryLanguage(SupportedLanguage.Korean);
                }
            }
            finally
            {
                foreach (GameObject go in tempObjects)
                {
                    if (go != null) Object.DestroyImmediate(go);
                }
                if (opened) EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static void RenderCameraToPng(Camera cam, string filePath)
        {
            Canvas.ForceUpdateCanvases();
            var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
            var prevActive = RenderTexture.active;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1920, 1080, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
            tex.Apply();
            File.WriteAllBytes(filePath, tex.EncodeToPNG());
            cam.targetTexture = null;
            RenderTexture.active = prevActive;
            Object.DestroyImmediate(tex);
            rt.Release();
            Object.DestroyImmediate(rt);
        }

        private static void SetField(object target, string fieldName, object value)
        {
            FieldInfo fi = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            fi?.SetValue(target, value);
        }

        private static void InvokeMethod(object target, string methodName)
        {
            MethodInfo mi = target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            mi?.Invoke(target, null);
        }

        /// <summary>
        /// 필터 검증(output/relic-keyword)과 툴팁 강조 검증(output/relic-keyword/tooltip)을 연속 실행한다.
        /// </summary>
        public static void RunAllVerificationBatch()
        {
            RunFullKeywordVerificationBatch();
            RunTooltipVerificationBatch();
        }

        /// <summary>
        /// 유물 툴팁 효과 단어 굵은 흰색 강조에 대한 전수 검증 및 캡처 4장을 output/relic-keyword/tooltip에 저장한다.
        /// </summary>
        public static void RunTooltipVerificationBatch()
        {
            const string outDir = "output/relic-keyword/tooltip";
            const string scenePath = "Assets/Scenes/GameScene.unity";
            const string boldFontPath = "Assets/Nytherion/Art/UI/Fonts/Galmuri/Galmuri11-Bold SDF.asset";
            Directory.CreateDirectory(outDir);

            var sb = new StringBuilder();
            bool allPass = true;

            Scene scene = SceneManager.GetSceneByPath(scenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);

            var tempObjects = new List<GameObject>();
            try
            {
                Dictionary<string, RelicKeyword> table = LoadKeywordTable();
                TMP_FontAsset boldFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(boldFontPath);
                if (boldFont == null) throw new FileNotFoundException("Galmuri11-Bold SDF 누락", boldFontPath);

                // 222개 표 대상 유물 로드
                var relics = new List<(string path, RelicData data)>();
                foreach (string path in table.Keys.OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
                {
                    RelicData data = AssetDatabase.LoadAssetAtPath<RelicData>(path);
                    if (data != null) relics.Add((path, data));
                }

                // [1] 태그 제거 텍스트 일치, 수치 색 일치, 태그 짝 검증, 굵은 폰트 글자 존재 검증
                var tagStripRegex = new Regex(@"<[^>]+>", RegexOptions.Compiled);
                var numColorRegex = new Regex(@"<color=(#7CE8A0|#FF7A7A)>(?:<b>)?([^<]+)(?:</b>)?</color>", RegexOptions.Compiled);

                var textMismatch = new List<string>();
                var numColorMismatch = new List<string>();
                var tagPairErrors = new List<string>();
                var highlightedCharSet = new HashSet<char>();
                var wordListSb = new StringBuilder();
                var krWordsByName = new Dictionary<string, List<string>>();

                foreach (var (path, data) in relics)
                {
                    var krWords = RelicDescriptionFormatter.ExtractHighlightedWords(data.description_KR, data.keywords);
                    var enWords = RelicDescriptionFormatter.ExtractHighlightedWords(data.description_EN, data.keywords);
                    krWordsByName[data.koreanName] = krWords;

                    wordListSb.Append(data.koreanName)
                              .Append(" (").Append(data.keywords).Append(") | KR: ")
                              .Append(krWords.Count > 0 ? string.Join(", ", krWords) : "없음")
                              .Append(" | EN: ")
                              .Append(enWords.Count > 0 ? string.Join(", ", enWords) : "none")
                              .AppendLine();

                    foreach (string w in krWords.Concat(enWords))
                    {
                        foreach (char ch in w)
                        {
                            if (!char.IsWhiteSpace(ch)) highlightedCharSet.Add(ch);
                        }
                    }

                    // [조건] 줄도 굵은 폰트를 쓰므로 헤더 글자도 누락 검사에 포함한다.
                    foreach (string raw in new[] { data.description_KR, data.description_EN })
                    {
                        if (string.IsNullOrWhiteSpace(raw)) continue;
                        foreach (string rawLine in raw.Replace("\r\n", "\n").Split('\n'))
                        {
                            string trimmed = rawLine.Trim();
                            if (trimmed.StartsWith("[") && trimmed.EndsWith("]"))
                            {
                                foreach (char ch in trimmed)
                                {
                                    if (!char.IsWhiteSpace(ch)) highlightedCharSet.Add(ch);
                                }
                            }
                        }
                    }

                    foreach (var (lang, raw) in new[] { ("KR", data.description_KR), ("EN", data.description_EN) })
                    {
                        foreach (bool winMode in new[] { true, false })
                        {
                            string baseFmt = winMode
                                ? RelicDescriptionFormatter.FormatForWindow(raw, RelicKeyword.None)
                                : RelicDescriptionFormatter.Format(raw, RelicKeyword.None);
                            string kwFmt = winMode
                                ? RelicDescriptionFormatter.FormatForWindow(raw, data.keywords)
                                : RelicDescriptionFormatter.Format(raw, data.keywords);

                            string basePlain = tagStripRegex.Replace(baseFmt, string.Empty);
                            string kwPlain = tagStripRegex.Replace(kwFmt, string.Empty);
                            if (basePlain != kwPlain)
                            {
                                textMismatch.Add($"{data.koreanName}[{lang}/{(winMode ? "win" : "leg")}]");
                            }

                            var baseNums = numColorRegex.Matches(baseFmt).Cast<Match>().Select(m => m.Groups[1].Value + ":" + m.Groups[2].Value).ToList();
                            var kwNums = numColorRegex.Matches(kwFmt).Cast<Match>().Select(m => m.Groups[1].Value + ":" + m.Groups[2].Value).ToList();
                            if (!baseNums.SequenceEqual(kwNums))
                            {
                                numColorMismatch.Add($"{data.koreanName}[{lang}/{(winMode ? "win" : "leg")}]");
                            }

                            if (!AreTagsBalanced(kwFmt))
                            {
                                tagPairErrors.Add($"{data.koreanName}[{lang}/{(winMode ? "win" : "leg")}]");
                            }
                        }
                    }
                }

                File.WriteAllText(outDir + "/highlighted_words.txt", wordListSb.ToString(), Encoding.UTF8);

                bool c1 = relics.Count == table.Count && textMismatch.Count == 0 && numColorMismatch.Count == 0 && tagPairErrors.Count == 0;
                allPass &= c1;
                sb.AppendLine($"{(c1 ? "PASS" : "FAIL")} [1-텍스트/수치색/태그짝] 대상={relics.Count}/{table.Count}, 원문불일치={textMismatch.Count}, 수치색불일치={numColorMismatch.Count}, 태그짝오류={tagPairErrors.Count}");

                // [2] 굵은 폰트 글자 누락 0개
                string allChars = new string(highlightedCharSet.OrderBy(c => c).ToArray());
                bool hasAll = boldFont.HasCharacters(allChars, out List<char> missingChars);
                bool c2 = hasAll && (missingChars == null || missingChars.Count == 0);
                allPass &= c2;
                sb.AppendLine($"{(c2 ? "PASS" : "FAIL")} [2-굵은폰트글자] 검사글자={allChars.Length}, 누락={(missingChars?.Count ?? 0)}{(missingChars != null && missingChars.Count > 0 ? " (" + string.Join(",", missingChars) + ")" : "")}");

                // [3] 지정 4개 유물 단정
                var assertFailures = new List<string>();
                void AssertWords(string relicKrName, params string[] expected)
                {
                    if (!krWordsByName.TryGetValue(relicKrName, out List<string> actual))
                    {
                        assertFailures.Add($"{relicKrName}: 미발견");
                        return;
                    }
                    if (!actual.SequenceEqual(expected))
                    {
                        assertFailures.Add($"{relicKrName}: actual=[{string.Join(",", actual)}] != expected=[{string.Join(",", expected)}]");
                    }
                }
                AssertWords("얼어붙은 심장", "공격력", "공격 속도");
                AssertWords("질풍의 고리", "대시 쿨타임", "이동 속도", "치명타 확률");
                AssertWords("큐브", "모든 능력치");
                AssertWords("다다미 묶음");

                bool c3 = assertFailures.Count == 0;
                allPass &= c3;
                sb.AppendLine($"{(c3 ? "PASS" : "FAIL")} [3-단정유물4종] {(c3 ? "얼어붙은 심장·질풍의 고리·큐브·다다미 묶음 전부 일치" : string.Join("; ", assertFailures))}");

                // [4] 실제 RelicTooltip 레이아웃·줄 수 증가·넘침 검증 + 4장 캡처
                GameSceneUIRefs refs = scene.GetRootGameObjects()
                    .SelectMany(r => r.GetComponentsInChildren<GameSceneUIRefs>(true))
                    .FirstOrDefault();
                Transform srcWinRoot = refs?.RelicCanvasGroup?.transform.Find("RelicWindowRoot");
                if (srcWinRoot == null) throw new InvalidOperationException("RelicWindowRoot 누락");

                var camGo = new GameObject("TempTipCam", typeof(Camera));
                tempObjects.Add(camGo);
                Camera cam = camGo.GetComponent<Camera>();
                cam.orthographic = true;
                cam.orthographicSize = 540f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color32(42, 50, 54, 255);
                cam.cullingMask = 1 << LayerMask.NameToLayer("UI");
                cam.nearClipPlane = -100f;
                cam.farClipPlane = 100f;

                var canvasGo = new GameObject("TempTipCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                tempObjects.Add(canvasGo);
                canvasGo.layer = LayerMask.NameToLayer("UI");
                Canvas canvas = canvasGo.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = 10f;
                canvas.referencePixelsPerUnit = 32f;
                CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.matchWidthOrHeight = 0.5f;
                scaler.referencePixelsPerUnit = 32f;
                ((RectTransform)canvasGo.transform).sizeDelta = new Vector2(1920f, 1080f);

                GameObject cloneRoot = Object.Instantiate(srcWinRoot.gameObject, canvas.transform, false);
                RelicTooltip tooltip = cloneRoot.GetComponentInChildren<RelicTooltip>(true);
                InvokeMethod(tooltip, "Awake");

                RectTransform descViewport = cloneRoot.transform.Find("DescArea/Content/DescViewport") as RectTransform;
                TextMeshProUGUI descText = cloneRoot.transform.Find("DescArea/Content/DescViewport/DescriptionText")?.GetComponent<TextMeshProUGUI>();
                RectTransform grid3 = cloneRoot.transform.Find("DescArea/Content/InfluenceSection/Grid3x3") as RectTransform;
                RectTransform grid5 = cloneRoot.transform.Find("DescArea/Content/InfluenceSection/Grid5x5") as RectTransform;
                RectTransform tipPanel = cloneRoot.transform.Find("DescArea/Content") as RectTransform;

                int overlapCount = 0;
                int krScrollCount = 0;
                int enScrollCount = 0;
                float maxTipH = 0f;
                var lineIncreased = new List<string>();
                var cornersA = new Vector3[4];
                var cornersB = new Vector3[4];

                RelicData longestRelic = null;
                float longestHeight = -1f;

                foreach (var (_, relic) in relics)
                {
                    RelicData inst = Object.Instantiate(relic);
                    RelicBlock block = new RelicBlock(inst);

                    foreach (SupportedLanguage lang in new[] { SupportedLanguage.Korean, SupportedLanguage.English })
                    {
                        LocalizationText.SetTemporaryLanguage(lang);
                        string raw = inst.Description;
                        string baseFmt = Regex.Replace(
                            RelicDescriptionFormatter.FormatForWindow(raw, RelicKeyword.None),
                            @"</?font(?:=[^>]*)?>",
                            string.Empty);
                        string kwFmt = RelicDescriptionFormatter.FormatForWindow(raw, inst.keywords);

                        descText.fontSize = RelicWindowTextUtility.SmallFontSize;
                        descText.lineSpacing = RelicWindowTextUtility.LineSpacing24To36;
                        float baseH = descText.GetPreferredValues(baseFmt, RelicWindowLayout.DescWidthPx, Mathf.Infinity).y;
                        float kwH = descText.GetPreferredValues(kwFmt, RelicWindowLayout.DescWidthPx, Mathf.Infinity).y;
                        int baseLines = Mathf.Max(1, Mathf.CeilToInt((baseH - 1f) / RelicWindowLayout.DescLineStepPx));
                        int kwLines = Mathf.Max(1, Mathf.CeilToInt((kwH - 1f) / RelicWindowLayout.DescLineStepPx));
                        if (kwLines > baseLines)
                        {
                            lineIncreased.Add($"{relic.koreanName}[{(lang == SupportedLanguage.Korean ? "KR" : "EN")}]: {baseLines}->{kwLines}줄");
                        }

                        tooltip.Show(block);
                        Canvas.ForceUpdateCanvases();
                        descText.ForceMeshUpdate(true, true);

                        maxTipH = Mathf.Max(maxTipH, tipPanel.sizeDelta.y);
                        if (lang == SupportedLanguage.Korean && tipPanel.sizeDelta.y > longestHeight)
                        {
                            longestHeight = tipPanel.sizeDelta.y;
                            longestRelic = relic;
                        }

                        RectTransform activeGrid = grid3.gameObject.activeInHierarchy ? grid3 : (grid5.gameObject.activeInHierarchy ? grid5 : null);
                        if (activeGrid != null)
                        {
                            descViewport.GetWorldCorners(cornersA);
                            activeGrid.GetWorldCorners(cornersB);
                            if (cornersA[0].y < cornersB[1].y - 1f) overlapCount++;
                        }

                        if (tooltip.MaxDescriptionScrollOffset > 0.5f)
                        {
                            if (lang == SupportedLanguage.Korean) krScrollCount++;
                            else enScrollCount++;
                        }
                    }
                    Object.DestroyImmediate(inst);
                }

                bool c4 = overlapCount == 0 && krScrollCount == 0 && maxTipH <= 208f * 5f;
                allPass &= c4;
                sb.AppendLine($"{(c4 ? "PASS" : "FAIL")} [4-레이아웃/넘침] 겹침={overlapCount}, KR스크롤={krScrollCount}, EN스크롤={enScrollCount}, 최대높이={maxTipH:F0}px, 줄수증가={lineIncreased.Count}");
                if (lineIncreased.Count > 0)
                {
                    sb.AppendLine("  줄수증가목록: " + string.Join(", ", lineIncreased));
                }

                // [5] 툴팁 캡처 4장 (화면 중앙에 배치해 선명하게 캡처)
                void CaptureTooltip(RelicData target, SupportedLanguage lang, string fileName)
                {
                    if (target == null) return;
                    LocalizationText.SetTemporaryLanguage(lang);
                    RelicData inst = Object.Instantiate(target);
                    RelicBlock blk = new RelicBlock(inst);
                    tooltip.Show(blk);
                    Canvas.ForceUpdateCanvases();
                    tipPanel.anchoredPosition = new Vector2((1920f - tipPanel.sizeDelta.x) * 0.5f, -(1080f - tipPanel.sizeDelta.y) * 0.5f);
                    RenderCameraToPng(cam, outDir + "/" + fileName);
                    Object.DestroyImmediate(inst);
                }

                RelicData frozenHeart = relics.FirstOrDefault(x => x.data.koreanName == "얼어붙은 심장").data;
                RelicData galeRing = relics.FirstOrDefault(x => x.data.koreanName == "질풍의 고리").data;
                RelicData weightRelic = relics.FirstOrDefault(x => x.data.koreanName == "무게추").data;
                CaptureTooltip(frozenHeart, SupportedLanguage.Korean, "frozen_heart.png");
                CaptureTooltip(galeRing, SupportedLanguage.Korean, "gale_ring.png");
                CaptureTooltip(weightRelic, SupportedLanguage.Korean, "weight.png");
                CaptureTooltip(longestRelic, SupportedLanguage.Korean, "longest_desc.png");
                CaptureTooltip(galeRing, SupportedLanguage.English, "sample_en.png");
                LocalizationText.SetTemporaryLanguage(SupportedLanguage.Korean);

                sb.AppendLine($"PASS [5-캡처] 5장 저장 완료 (frozen_heart.png, gale_ring.png, weight.png, longest_desc.png[{longestRelic?.koreanName}], sample_en.png)");
            }
            catch (Exception ex)
            {
                allPass = false;
                sb.AppendLine("FAIL [EXCEPTION] " + ex);
            }
            finally
            {
                LocalizationText.SetTemporaryLanguage(SupportedLanguage.Korean);
                foreach (GameObject go in tempObjects)
                {
                    if (go != null) Object.DestroyImmediate(go);
                }
                if (opened) EditorSceneManager.CloseScene(scene, true);
            }

            sb.AppendLine($"OVERALL: {(allPass ? "PASS" : "FAIL")}");
            File.WriteAllText(outDir + "/verification.txt", sb.ToString(), Encoding.UTF8);
            Debug.Log("[RelicTooltipVerify] Verification finished: " + (allPass ? "PASS" : "FAIL"));
        }

        private static bool AreTagsBalanced(string text)
        {
            var stack = new Stack<string>();
            var tagRegex = new Regex(@"<(/?)([a-zA-Z\-]+)(?:=[^>]*)?>");
            foreach (Match m in tagRegex.Matches(text))
            {
                bool isClose = m.Groups[1].Value == "/";
                string name = m.Groups[2].Value.ToLowerInvariant();
                if (name == "margin-left") name = "margin";
                if (!isClose)
                {
                    stack.Push(name);
                }
                else
                {
                    if (stack.Count == 0 || stack.Pop() != name) return false;
                }
            }
            return stack.Count == 0;
        }
    }
}
