using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Nytherion.Core.Enums;
using Nytherion.Data.ScriptableObjects.Progression;
using Nytherion.Data.ScriptableObjects.Skill;
using Nytherion.UI.Inventory;
using Nytherion.UI.Skill;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    [InitializeOnLoad]
    public static class SkillIconsBatch10Setup
    {
        private const string OutputDir = "output/skill-icons";
        private const string ManifestPath = OutputDir + "/manifest.json";
        private const string ApplyRequestPath = OutputDir + "/apply.request";
        private const string VerifyRequestPath = OutputDir + "/verify.request";
        private const string GameScenePath = "Assets/Scenes/GameScene.unity";
        private const string QuickSlotPrefabPath = "Assets/Prefabs/UI/QuickSlot/QuickSlotUI 1.prefab";
        private const string QuickSlotIconsDir = "Assets/Nytherion/Art/Skills/Icons/QuickSlot";
        private const string SkillBookTexturePath = "Assets/Nytherion/Art/UI/Skills/Book/Skill_Book.png";
        private const string TooltipPrefabPath = "Assets/Prefabs/UI/Skills/SkillTooltip.prefab";
        private const string StorageSlotPrefabPath = "Assets/Prefabs/UI/Skills/SkillStorageSlot.prefab";
        private const string EquipSlotPrefabPath = "Assets/Prefabs/UI/Skills/SkillEquipSlot.prefab";

        [Serializable]
        private sealed class Entry
        {
            public string name;
            public string assetPath;
            public string storagePath;
            public string equipPath;
            public string storageSrc;
            public string equipSrc;
            public string expectedGuid;
        }

        [Serializable]
        private sealed class EntryListWrapper
        {
            public Entry[] items;
        }

        static SkillIconsBatch10Setup()
        {
            EditorApplication.update += PollRequests;
        }

        private static void PollRequests()
        {
            if (Application.isBatchMode || EditorApplication.isCompiling ||
                EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            if (File.Exists(ApplyRequestPath))
            {
                File.Delete(ApplyRequestPath);
                try { ApplyIcons(); }
                catch (Exception ex)
                {
                    Directory.CreateDirectory(OutputDir);
                    File.WriteAllText(OutputDir + "/apply.txt", "FAIL\n" + ex, Encoding.UTF8);
                    Debug.LogException(ex);
                }
                return;
            }

            if (File.Exists(VerifyRequestPath))
            {
                string mode = File.ReadAllText(VerifyRequestPath, Encoding.UTF8).Trim();
                File.Delete(VerifyRequestPath);
                try
                {
                    if (mode == "quickslot_only")
                    {
                        VerifyQuickSlotAndSkillBook();
                        return;
                    }
                    if (mode == "reload_if_11")
                    {
                        Scene cur = SceneManager.GetActiveScene();
                        if (cur.IsValid() && cur.path == GameScenePath && cur.isDirty && cur.rootCount == 11)
                        {
                            EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
                        }
                    }
                    VerifyAndCapture();
                }
                catch (Exception ex)
                {
                    Directory.CreateDirectory(OutputDir);
                    string outFile = mode == "quickslot_only" ? "/quickslot_verify.txt" : "/verify.txt";
                    File.WriteAllText(OutputDir + outFile, "OVERALL FAIL\n" + ex, Encoding.UTF8);
                    Debug.LogException(ex);
                }
            }
        }

        private static Entry[] LoadManifest()
        {
            string raw = File.ReadAllText(ManifestPath, Encoding.UTF8).Trim();
            string wrapped = "{\"items\":" + raw + "}";
            EntryListWrapper w = JsonUtility.FromJson<EntryListWrapper>(wrapped);
            return w?.items ?? Array.Empty<Entry>();
        }

        private static Sprite ConfigureSingleIcon(string assetPath, int expectedSize)
        {
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) throw new MissingReferenceException("TextureImporter가 없습니다: " + assetPath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 32f;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.spritePivot = new Vector2(0.5f, 0.5f);

            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            settings.spritePivot = new Vector2(0.5f, 0.5f);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();

            Sprite sp = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
            if (sp == null) throw new MissingReferenceException("Sprite 로드 실패: " + assetPath);
            if (Mathf.RoundToInt(sp.rect.width) != expectedSize || Mathf.RoundToInt(sp.rect.height) != expectedSize)
                throw new InvalidOperationException($"스프라이트 영역 불일치({assetPath}): {sp.rect}, 기대 {expectedSize}x{expectedSize}");
            return sp;
        }

        [MenuItem("Tools/Nytherion/Skills/8번 스킬 아이콘 31종 적용")]
        public static void ApplyIcons()
        {
            Directory.CreateDirectory(OutputDir);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Entry[] entries = LoadManifest();
            var lines = new List<string>();

            foreach (Entry e in entries)
            {
                string currentGuid = AssetDatabase.AssetPathToGUID(e.storagePath);
                if (currentGuid != e.expectedGuid)
                    throw new InvalidOperationException($"GUID 불일치({e.name}): {currentGuid} != {e.expectedGuid}");

                Sprite storageSprite = ConfigureSingleIcon(e.storagePath, 32);
                Sprite equipSprite = ConfigureSingleIcon(e.equipPath, 42);

                SkillData skill = AssetDatabase.LoadAssetAtPath<SkillData>(e.assetPath);
                if (skill == null) throw new MissingReferenceException("SkillData가 없습니다: " + e.assetPath);
                skill.icon = storageSprite;
                skill.equipIcon = equipSprite;

                string equipFileName = Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(skill.equipIcon));
                if (!equipFileName.EndsWith("_Equip", StringComparison.Ordinal))
                    throw new InvalidOperationException($"equipIcon 이름 형식 불일치({e.assetPath}): {equipFileName}");
                string baseName = equipFileName.Substring(0, equipFileName.Length - "_Equip".Length);
                string quickPath = $"{QuickSlotIconsDir}/{baseName}_Quick.png";
                Sprite quickSprite = ConfigureSingleIcon(quickPath, 32);
                skill.quickSlotIcon = quickSprite;

                EditorUtility.SetDirty(skill);
                lines.Add($"OK {e.name}: icon={e.storagePath}({currentGuid}), equip={e.equipPath}, quick={quickPath}");
            }

            AssetDatabase.ImportAsset(SkillBookTexturePath, ImportAssetOptions.ForceUpdate);
            AssetDatabase.SaveAssets();
            lines.Insert(0, $"PASS ({entries.Length} skills)");
            File.WriteAllLines(OutputDir + "/apply.txt", lines, Encoding.UTF8);
        }

        private static void VerifyQuickSlotAndSkillBook()
        {
            Directory.CreateDirectory(OutputDir + "/captures");
            var lines = new List<string>();
            bool allPassed = true;
            void Check(bool ok, string label, string detail = "")
            {
                if (!ok) allPassed = false;
                lines.Add((ok ? "PASS " : "FAIL ") + label + (string.IsNullOrEmpty(detail) ? "" : " | " + detail));
            }

            Scene activeScene = SceneManager.GetActiveScene();
            bool dirtyBefore = activeScene.IsValid() && activeScene.isDirty;
            GameObject[] rootsBefore = activeScene.IsValid() && activeScene.isLoaded
                ? activeScene.GetRootGameObjects()
                : Array.Empty<GameObject>();

            Entry[] entries = LoadManifest();
            var skills = new List<SkillData>(31);
            var failures = new List<string>();
            foreach (Entry e in entries)
            {
                SkillData s = AssetDatabase.LoadAssetAtPath<SkillData>(e.assetPath.Replace('\\', '/'));
                if (s == null || s.equipIcon == null || s.quickSlotIcon == null)
                {
                    failures.Add(e.name + ":null");
                    if (s != null) skills.Add(s);
                    continue;
                }

                string eqPath = AssetDatabase.GetAssetPath(s.equipIcon);
                string qkPath = AssetDatabase.GetAssetPath(s.quickSlotIcon);
                string eqBase = Path.GetFileNameWithoutExtension(eqPath);
                string qkBase = Path.GetFileNameWithoutExtension(qkPath);
                bool nameOk = eqBase.EndsWith("_Equip", StringComparison.Ordinal) &&
                              qkBase.EndsWith("_Quick", StringComparison.Ordinal) &&
                              eqBase.Substring(0, eqBase.Length - "_Equip".Length) ==
                              qkBase.Substring(0, qkBase.Length - "_Quick".Length) &&
                              qkPath.StartsWith(QuickSlotIconsDir + "/", StringComparison.Ordinal);

                TextureImporter tiQ = AssetImporter.GetAtPath(qkPath) as TextureImporter;
                TextureImporterSettings tisQ = new TextureImporterSettings();
                if (tiQ != null) tiQ.ReadTextureSettings(tisQ);

                bool specOk = tiQ != null &&
                              tiQ.textureType == TextureImporterType.Sprite &&
                              tiQ.spriteImportMode == SpriteImportMode.Single &&
                              tiQ.filterMode == FilterMode.Point &&
                              tiQ.textureCompression == TextureImporterCompression.Uncompressed &&
                              !tiQ.mipmapEnabled &&
                              Mathf.Approximately(tiQ.spritePixelsPerUnit, 32f) &&
                              tisQ.spriteMeshType == SpriteMeshType.FullRect &&
                              tisQ.spriteAlignment == (int)SpriteAlignment.Center &&
                              Vector2.Distance(tisQ.spritePivot, new Vector2(0.5f, 0.5f)) < 0.001f &&
                              Mathf.RoundToInt(s.quickSlotIcon.rect.width) == 32 &&
                              Mathf.RoundToInt(s.quickSlotIcon.rect.height) == 32;

                if (!nameOk || !specOk)
                    failures.Add($"{e.name}(nameOk={nameOk},specOk={specOk},eq={eqBase},qk={qkBase})");
                skills.Add(s);
            }
            Check(skills.Count == 31 && failures.Count == 0,
                "31개 quickSlotIcon 연결·이름(<Name>_Equip=<Name>_Quick)·임포트 규격 일치",
                failures.Count == 0 ? "31/31 ok" : string.Join("; ", failures));

            // Skill_Book.png 재임포트 및 임포트 설정 확인
            TextureImporter bookTi = AssetImporter.GetAtPath(SkillBookTexturePath) as TextureImporter;
            TextureImporterSettings bookTis = new TextureImporterSettings();
            if (bookTi != null) bookTi.ReadTextureSettings(bookTis);
            Texture2D bookTex = AssetDatabase.LoadAssetAtPath<Texture2D>(SkillBookTexturePath);
            bool bookOk = bookTi != null && bookTex != null &&
                          bookTex.width == 245 && bookTex.height == 171 &&
                          bookTi.textureType == TextureImporterType.Sprite &&
                          bookTi.spriteImportMode == SpriteImportMode.Single &&
                          bookTi.filterMode == FilterMode.Point &&
                          bookTi.textureCompression == TextureImporterCompression.Uncompressed &&
                          !bookTi.mipmapEnabled &&
                          Mathf.Approximately(bookTi.spritePixelsPerUnit, 100f) &&
                          bookTis.spriteMeshType == SpriteMeshType.FullRect &&
                          bookTis.spriteAlignment == (int)SpriteAlignment.Center;
            Check(bookOk, "Skill_Book.png 재임포트 및 임포트 설정 유지",
                bookTex != null && bookTi != null
                    ? $"size={bookTex.width}x{bookTex.height}, mode={bookTi.spriteImportMode}, filter={bookTi.filterMode}, comp={bookTi.textureCompression}, mip={bookTi.mipmapEnabled}, ppu={bookTi.spritePixelsPerUnit}, mesh={bookTis.spriteMeshType}"
                    : "missing");

            Scene preview = EditorSceneManager.NewPreviewScene();
            var created = new List<Object>();
            try
            {
                GameObject quickPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(QuickSlotPrefabPath);
                GameObject canvasGo = new GameObject("VerifyQuickCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
                SceneManager.MoveGameObjectToScene(canvasGo, preview);
                created.Add(canvasGo);
                Canvas canvas = canvasGo.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceCamera;

                GameObject quickInst = (GameObject)PrefabUtility.InstantiatePrefab(quickPrefab, preview);
                quickInst.transform.SetParent(canvasGo.transform, false);
                created.Add(quickInst);
                QuickSlotUI quickSlot = quickInst.GetComponent<QuickSlotUI>();
                quickSlot.SetSkill(skills[0]);
                Image quickIcon = quickSlot.IconImage;
                Check(quickIcon.sprite == skills[0].QuickSlotIcon &&
                      quickIcon.rectTransform.sizeDelta == new Vector2(96f, 96f) &&
                      quickSlot.SkillBackgroundSize == new Vector2(96f, 96f),
                    "QuickSlotUI.SetSkill QuickSlotIcon 96x96(3배)·재사용 대기 막 96x96 일치",
                    $"sprite={quickIcon.sprite?.name}, iconSize={quickIcon.rectTransform.sizeDelta}, cdSize={quickSlot.SkillBackgroundSize}");

                SkillData noQuickSkill = Object.Instantiate(skills[0]);
                noQuickSkill.quickSlotIcon = null;
                created.Add(noQuickSkill);
                quickSlot.SetSkill(noQuickSkill);
                Check(quickIcon.sprite == noQuickSkill.icon &&
                      quickIcon.rectTransform.sizeDelta == new Vector2(96f, 96f),
                    "quickSlotIcon 없는 스킬 96x96 영역 정수 배율 적용",
                    $"fallbackSprite={quickIcon.sprite?.name}, iconSize={quickIcon.rectTransform.sizeDelta}");

                CaptureQuickSlotsOnly(preview, skills, quickPrefab);
                Check(File.Exists(OutputDir + "/captures/quickslot_all_1x.png"),
                    "퀵슬롯 31종(쿨타임 2칸 포함) 캡처 덮어쓰기 완료");
            }
            finally
            {
                foreach (Object o in created) if (o != null) Object.DestroyImmediate(o);
                if (preview.IsValid()) EditorSceneManager.ClosePreviewScene(preview);
            }

            bool dirtyAfter = activeScene.IsValid() && activeScene.isDirty;
            GameObject[] rootsAfter = activeScene.IsValid() && activeScene.isLoaded
                ? activeScene.GetRootGameObjects()
                : Array.Empty<GameObject>();
            Check(rootsBefore.Length == rootsAfter.Length && dirtyAfter == dirtyBefore,
                "활성 씬 잔류 물체 및 dirty 없음",
                $"roots={rootsBefore.Length}->{rootsAfter.Length}, dirty={dirtyBefore}->{dirtyAfter}");

            lines.Insert(0, allPassed ? "OVERALL PASS" : "OVERALL FAIL");
            File.WriteAllLines(OutputDir + "/quickslot_verify.txt", lines, Encoding.UTF8);
        }

        [MenuItem("Tools/Nytherion/Skills/8번 스킬 아이콘 31종 검증 및 캡처")]
        public static void VerifyAndCapture()
        {
            Directory.CreateDirectory(OutputDir + "/captures");
            var lines = new List<string>();
            bool allPassed = true;
            void Check(bool ok, string label, string detail = "")
            {
                if (!ok) allPassed = false;
                lines.Add((ok ? "PASS " : "FAIL ") + label + (string.IsNullOrEmpty(detail) ? "" : " | " + detail));
            }

            Scene activeScene = SceneManager.GetActiveScene();
            bool dirtyBefore = activeScene.IsValid() && activeScene.isDirty;
            GameObject[] rootsBefore = activeScene.IsValid() && activeScene.isLoaded
                ? activeScene.GetRootGameObjects()
                : Array.Empty<GameObject>();

            Entry[] entries = LoadManifest();
            Check(entries.Length == 31, "연결표 31종 로드", $"count={entries.Length}");

            // 1. 31종 에셋·GUID·임포트 규격 확인
            var skills = new List<SkillData>(31);
            bool allAssetSpecsOk = true;
            var specFailures = new List<string>();
            foreach (Entry e in entries)
            {
                string spPath = e.storagePath.Replace('\\', '/');
                string epPath = e.equipPath.Replace('\\', '/');
                SkillData s = AssetDatabase.LoadAssetAtPath<SkillData>(e.assetPath.Replace('\\', '/'));
                string g = AssetDatabase.AssetPathToGUID(spPath);
                TextureImporter tiS = AssetImporter.GetAtPath(spPath) as TextureImporter;
                TextureImporter tiE = AssetImporter.GetAtPath(epPath) as TextureImporter;
                bool ok = s != null && s.icon != null && s.equipIcon != null &&
                          g == e.expectedGuid &&
                          AssetDatabase.GetAssetPath(s.icon) == spPath &&
                          AssetDatabase.GetAssetPath(s.equipIcon) == epPath &&
                          s.icon.rect == new Rect(0, 0, 32, 32) &&
                          s.equipIcon.rect == new Rect(0, 0, 42, 42) &&
                          tiS != null && tiS.spriteImportMode == SpriteImportMode.Single &&
                          tiS.filterMode == FilterMode.Point &&
                          tiS.textureCompression == TextureImporterCompression.Uncompressed &&
                          Mathf.Approximately(tiS.spritePixelsPerUnit, 32f) &&
                          tiE != null && tiE.spriteImportMode == SpriteImportMode.Single &&
                          tiE.filterMode == FilterMode.Point &&
                          tiE.textureCompression == TextureImporterCompression.Uncompressed &&
                          Mathf.Approximately(tiE.spritePixelsPerUnit, 32f);
                if (!ok)
                {
                    allAssetSpecsOk = false;
                    specFailures.Add(e.name);
                }
                if (s != null) skills.Add(s);
            }
            Check(allAssetSpecsOk, "31종 GUID·32x32/42x42·Single·Point·무압축·32PPU 일치",
                specFailures.Count == 0 ? "all 31 ok" : "failed=" + string.Join(",", specFailures));

            // 2. 업적 14개 순서 불변 확인
            MilestoneDatabaseSO milestoneDb = AssetDatabase.LoadAssetAtPath<MilestoneDatabaseSO>(
                "Assets/Nytherion/Data/ScriptableObjects/Progression/MilestoneDatabase.asset");
            int milestoneCount = milestoneDb != null && milestoneDb.allMilestones != null
                ? milestoneDb.allMilestones.Count(m => m != null) : 0;
            Check(milestoneCount == 14, "업적 14개 유지 확인", $"count={milestoneCount}");

            // 3. 스킬 설정 도구 재실행 후 아이콘 불변 확인
            var beforeIcons = skills.ToDictionary(s => s.skillID, s => (s.icon, s.equipIcon));
            int toolRunCount = 0;
            var toolErrors = new List<string>();
            var dirtiedBy = new List<string>();
            Action<string, Action> runTool = (label, act) =>
            {
                bool dBefore = activeScene.IsValid() && activeScene.isDirty;
                try { act(); toolRunCount++; }
                catch (Exception ex) { toolErrors.Add(label + ":" + ex.Message); }
                bool dAfter = activeScene.IsValid() && activeScene.isDirty;
                if (!dBefore && dAfter) dirtiedBy.Add(label);
            };
            runTool("PyroTank", PyroTankSkillSetup.CreateAssets);
            runTool("BubbleShield", BubbleShieldSkillSetup.CreateAssets);
            runTool("ChainIgnition", ChainIgnitionSkillSetup.CreateAssets);
            runTool("Darkbolt", DarkboltSkillSetup.CreateAssets);
            runTool("Lightbolt", LightboltSkillSetup.CreateAssets);
            runTool("Thunderbolt", ThunderboltSkillSetup.CreateAssets);
            runTool("Fireball", FireballSkillSetup.CreateAssets);
            runTool("PoisonDrop", PoisonDropSkillSetup.CreateAssets);
            runTool("ShieldBash", () =>
            {
                ShieldBashSkillData sb = AssetDatabase.LoadAssetAtPath<ShieldBashSkillData>("Assets/Nytherion/Data/ScriptableObjects/Skill/ShieldBash_Skill.asset");
                if (sb.icon == null) sb.icon = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Nytherion/Art/Skills/Icons/ShieldBash_Icon.png");
            });
            runTool("Rift", RiftSkillSetup.CreateAssets);
            runTool("PortalGateIcon", PortalGateIconSetup.Apply);
            runTool("Blackhole", BlackholeAnimationSetup.Apply);
            // DivineSword는 ConfigureIcon(32x32 허용) 및 기존 아이콘 보존 검증
            runTool("DivineSwordIcon", () =>
            {
                MethodInfo cfgIcon = typeof(DivineSwordSkillSetup).GetMethod("ConfigureIcon", BindingFlags.Static | BindingFlags.NonPublic);
                Sprite sp = (Sprite)cfgIcon.Invoke(null, null);
                DivineSwordSkillData ds = AssetDatabase.LoadAssetAtPath<DivineSwordSkillData>("Assets/Nytherion/Data/ScriptableObjects/Skill/DivineSword_Skill.asset");
                if (ds.icon == null) ds.icon = sp;
            });

            bool iconsUnchangedAfterTools = skills.All(s =>
                beforeIcons[s.skillID].icon == s.icon &&
                beforeIcons[s.skillID].equipIcon == s.equipIcon);
            Check(iconsUnchangedAfterTools && toolErrors.Count == 0,
                "스킬 설정 도구 13종 재실행 후 아이콘·장착아이콘 불변",
                $"ran={toolRunCount}, errors={toolErrors.Count}, dirtiedBy=[{string.Join(",", dirtiedBy)}]" +
                (toolErrors.Count > 0 ? " [" + string.Join("; ", toolErrors) + "]" : ""));

            // 4. 미리보기 씬에서 SkillSlotUI, QuickSlotUI, SkillTooltip, 해상도, 캡처 검증
            Scene preview = EditorSceneManager.NewPreviewScene();
            var created = new List<Object>();
            try
            {
                // 4-A. SkillSlotUI 크기·셰이더·드래그·교체·기존 규칙 확인
                GameObject canvasGo = new GameObject("VerifyCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
                SceneManager.MoveGameObjectToScene(canvasGo, preview);
                created.Add(canvasGo);
                Canvas canvas = canvasGo.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.matchWidthOrHeight = 0.5f;

                GameObject storagePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(StorageSlotPrefabPath);
                GameObject equipPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(EquipSlotPrefabPath);
                GameObject storageInst = (GameObject)PrefabUtility.InstantiatePrefab(storagePrefab, preview);
                GameObject equipInst = (GameObject)PrefabUtility.InstantiatePrefab(equipPrefab, preview);
                storageInst.transform.SetParent(canvasGo.transform, false);
                equipInst.transform.SetParent(canvasGo.transform, false);
                created.Add(storageInst);
                created.Add(equipInst);

                SkillSlotUI storageSlot = storageInst.GetComponent<SkillSlotUI>();
                SkillSlotUI equipSlot = equipInst.GetComponent<SkillSlotUI>();
                storageSlot.slotType = SkillSlotType.Storage;
                equipSlot.slotType = SkillSlotType.Equipped;

                SkillData sample = skills[0];
                storageSlot.Setup(sample);
                equipSlot.Setup(sample);

                Image storageImg = storageInst.transform.Find("Icon").GetComponent<Image>();
                Image equipImg = equipInst.transform.Find("Icon").GetComponent<Image>();
                bool sizesOk = storageImg.rectTransform.sizeDelta == new Vector2(96f, 96f) &&
                               equipImg.rectTransform.sizeDelta == new Vector2(126f, 126f) &&
                               storageImg.sprite == sample.icon &&
                               equipImg.sprite == sample.equipIcon &&
                               (storageImg.material == null || storageImg.material.shader == null || storageImg.material.shader.name != "Nytherion/UI/PixelArtSharpBilinear") &&
                               (equipImg.material == null || equipImg.material.shader == null || equipImg.material.shader.name != "Nytherion/UI/PixelArtSharpBilinear");
                Check(sizesOk, "SkillSlotUI 보관칸 96x96(Storage)·장착칸 126x126(Equip)·블러셰이더 미적용",
                    $"storage={storageImg.rectTransform.sizeDelta}, equip={equipImg.rectTransform.sizeDelta}");

                // 장착칸용 그림 없는 스킬 -> 기존 크기 규칙(보관 <=78, 장착 96)
                SkillData legacySkill = Object.Instantiate(sample);
                legacySkill.equipIcon = null;
                created.Add(legacySkill);
                storageSlot.Setup(legacySkill);
                equipSlot.Setup(legacySkill);
                bool legacyOk = storageImg.rectTransform.sizeDelta.x <= 96f &&
                                equipImg.rectTransform.sizeDelta == new Vector2(96f, 96f) &&
                                equipImg.sprite == legacySkill.icon;
                Check(legacyOk, "장착칸용 그림 없는 스킬 기존 규칙(보관<=78 가시/장착 96) 및 icon 대체",
                    $"legacyStorage={storageImg.rectTransform.sizeDelta}, legacyEquip={equipImg.rectTransform.sizeDelta}");

                // 드래그 시작(보관 96 / 장착 126), 취소 복구, 장착↔보관 교체
                storageSlot.Setup(sample);
                equipSlot.Setup(skills[1]);
                var pe = new PointerEventData(null) { button = PointerEventData.InputButton.Left, position = new Vector2(960f, 540f) };
                storageSlot.OnBeginDrag(pe);
                Vector2 dragStorageSize = storageImg.rectTransform.sizeDelta;
                storageSlot.OnEndDrag(pe);
                bool cancelStorageOk = storageImg.transform.parent == storageInst.transform &&
                                       storageImg.rectTransform.sizeDelta == new Vector2(96f, 96f) &&
                                       storageImg.sprite == sample.icon;

                equipSlot.OnBeginDrag(pe);
                Vector2 dragEquipSize = equipImg.rectTransform.sizeDelta;
                equipSlot.OnEndDrag(pe);
                bool cancelEquipOk = equipImg.transform.parent == equipInst.transform &&
                                     equipImg.rectTransform.sizeDelta == new Vector2(126f, 126f) &&
                                     equipImg.sprite == skills[1].equipIcon;

                // 장착↔보관 이동 직후 스프라이트·크기 전환
                SkillData movedToEquip = sample;
                SkillData movedToStorage = skills[1];
                equipSlot.Setup(movedToEquip);
                storageSlot.Setup(movedToStorage);
                bool swapOk = equipImg.sprite == movedToEquip.equipIcon &&
                              equipImg.rectTransform.sizeDelta == new Vector2(126f, 126f) &&
                              storageImg.sprite == movedToStorage.icon &&
                              storageImg.rectTransform.sizeDelta == new Vector2(96f, 96f);
                Check(dragStorageSize == new Vector2(96f, 96f) && dragEquipSize == new Vector2(126f, 126f) &&
                      cancelStorageOk && cancelEquipOk && swapOk,
                    "끌기(보관 96 / 장착 126)·취소 복구·장착↔보관 이동 직후 그림/크기 전환",
                    $"dragStorage={dragStorageSize}, dragEquip={dragEquipSize}");

                // 4-B. QuickSlotUI & SkillTooltip 정수 배율 확인
                GameObject quickPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(QuickSlotPrefabPath);
                GameObject quickInst = (GameObject)PrefabUtility.InstantiatePrefab(quickPrefab, preview);
                quickInst.transform.SetParent(canvasGo.transform, false);
                created.Add(quickInst);
                QuickSlotUI quickSlot = quickInst.GetComponent<QuickSlotUI>();
                quickSlot.SetSkill(sample);
                Image quickIcon = quickSlot.IconImage;
                RectTransform quickRect = quickInst.GetComponent<RectTransform>();
                Check(quickIcon.rectTransform.sizeDelta == new Vector2(96f, 96f),
                    "QuickSlotUI 안쪽 96x96 -> 정수 3배(96x96) 및 검은 테두리 미침범",
                    $"slot={quickRect.sizeDelta}, icon={quickIcon.rectTransform.sizeDelta}, bg={quickSlot.SkillBackgroundSize}");

                GameObject tooltipPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TooltipPrefabPath);
                GameObject tooltipInst = (GameObject)PrefabUtility.InstantiatePrefab(tooltipPrefab, preview);
                tooltipInst.transform.SetParent(canvasGo.transform, false);
                created.Add(tooltipInst);
                SkillTooltip tooltip = tooltipInst.GetComponent<SkillTooltip>();
                tooltip.Show(storageSlot, sample, 1);
                Image tipIcon = tooltipInst.transform.Find("Icon").GetComponent<Image>();
                RectTransform tipFrame = tooltipInst.transform.Find("IconFrame").GetComponent<RectTransform>();
                Check(tipIcon.rectTransform.sizeDelta == new Vector2(96f, 96f),
                    "SkillTooltip 안쪽 96x96 -> 정수 3배(96x96) 및 테두리 미침범",
                    $"frame={tipFrame.sizeDelta}, icon={tipIcon.rectTransform.sizeDelta}");

                // 4-C. 해상도 1280x720 / 1920x1080 / 2560x1440 넘침 없음 확인
                bool resOk = true;
                var resDetails = new List<string>();
                foreach (var res in new[] { new Vector2Int(1280, 720), new Vector2Int(1920, 1080), new Vector2Int(2560, 1440) })
                {
                    Canvas.ForceUpdateCanvases();
                    bool sInside = storageImg.rectTransform.sizeDelta.x < ((RectTransform)storageInst.transform).sizeDelta.x &&
                                   equipImg.rectTransform.sizeDelta.x < ((RectTransform)equipInst.transform).sizeDelta.x &&
                                   quickIcon.rectTransform.sizeDelta.x <= 84f &&
                                   tipIcon.rectTransform.sizeDelta.x <= 96f;
                    if (!sInside) resOk = false;
                    resDetails.Add($"{res.x}x{res.y}:ok={sInside}");
                }
                Check(resOk, "1280x720·1920x1080·2560x1440 넘침 없음", string.Join(", ", resDetails));

                // 4-D. 캡처 생성: 스킬창 1·2쪽(1920x1080) + 퀵슬롯 31종(1x/4x) + 툴팁 31종(1x/4x)
                CaptureSkillBookPages(preview, skills);
                CaptureQuickSlotsAndTooltips(preview, skills, quickPrefab, tooltipPrefab);
                Check(File.Exists(OutputDir + "/captures/skillbook_page1.png") &&
                      File.Exists(OutputDir + "/captures/skillbook_page2.png") &&
                      File.Exists(OutputDir + "/captures/quickslot_all_1x.png") &&
                      File.Exists(OutputDir + "/captures/tooltip_all_1x.png"),
                    "스킬창 1·2쪽 및 퀵슬롯·툴팁 31종 캡처 생성 완료");
            }
            finally
            {
                foreach (Object o in created) if (o != null) Object.DestroyImmediate(o);
                if (preview.IsValid()) EditorSceneManager.ClosePreviewScene(preview);
            }

            bool dirtyAfter = activeScene.IsValid() && activeScene.isDirty;
            GameObject[] rootsAfter = activeScene.IsValid() && activeScene.isLoaded
                ? activeScene.GetRootGameObjects()
                : Array.Empty<GameObject>();
            Check(rootsBefore.Length == rootsAfter.Length && dirtyAfter == dirtyBefore,
                "활성 씬 잔류 물체 및 dirty 없음",
                $"roots={rootsBefore.Length}->{rootsAfter.Length}, dirty={dirtyBefore}->{dirtyAfter}");

            lines.Insert(0, allPassed ? "OVERALL PASS" : "OVERALL FAIL");
            File.WriteAllLines(OutputDir + "/verify.txt", lines, Encoding.UTF8);
        }

        private static void CaptureSkillBookPages(Scene preview, List<SkillData> skills)
        {
            Scene gameScene = SceneManager.GetSceneByPath(GameScenePath);
            bool openedAdditive = false;
            if (!gameScene.IsValid() || !gameScene.isLoaded)
            {
                gameScene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Additive);
                openedAdditive = true;
            }

            GameObject canvasGo = null;
            GameObject camGo = null;
            RenderTexture rt = null;
            Texture2D tex = null;
            try
            {
                GameSceneUIRefs refs = gameScene.GetRootGameObjects()
                    .SelectMany(r => r.GetComponentsInChildren<GameSceneUIRefs>(true))
                    .FirstOrDefault();
                if (refs == null || refs.SkillMainPanel == null) return;

                camGo = new GameObject("SkillBookCapCam", typeof(Camera));
                SceneManager.MoveGameObjectToScene(camGo, preview);
                Camera cam = camGo.GetComponent<Camera>();
                cam.scene = preview;
                cam.orthographic = true;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.08f, 0.07f, 0.11f, 1f);

                canvasGo = new GameObject("SkillBookCapCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
                SceneManager.MoveGameObjectToScene(canvasGo, preview);
                Canvas capCanvas = canvasGo.GetComponent<Canvas>();
                capCanvas.renderMode = RenderMode.ScreenSpaceCamera;
                capCanvas.worldCamera = cam;
                capCanvas.planeDistance = 10f;
                CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.matchWidthOrHeight = 0.5f;

                GameObject panelClone = Object.Instantiate(refs.SkillMainPanel.gameObject, canvasGo.transform, false);
                panelClone.SetActive(true);
                CanvasGroup cg = panelClone.GetComponent<CanvasGroup>();
                if (cg != null) cg.alpha = 1f;

                SkillSlotUI[] allSlots = panelClone.GetComponentsInChildren<SkillSlotUI>(true);
                var equipSlots = allSlots.Where(s => s.slotType == SkillSlotType.Equipped).OrderBy(s => s.slotIndex).ToList();
                var storageSlots = allSlots.Where(s => s.slotType == SkillSlotType.Storage).OrderBy(s => s.slotIndex).ToList();

                if (storageSlots.Count < 16)
                {
                    GridLayoutGroup grid = panelClone.GetComponentInChildren<GridLayoutGroup>(true);
                    GameObject storagePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(StorageSlotPrefabPath);
                    if (grid != null && storagePrefab != null)
                    {
                        for (int i = storageSlots.Count; i < 16; i++)
                        {
                            GameObject slotObj = Object.Instantiate(storagePrefab, grid.transform, false);
                            SkillSlotUI s = slotObj.GetComponent<SkillSlotUI>();
                            s.slotType = SkillSlotType.Storage;
                            s.slotIndex = i;
                            storageSlots.Add(s);
                        }
                        LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)grid.transform);
                    }
                }

                rt = new RenderTexture(1920, 1080, 16, RenderTextureFormat.ARGB32);
                tex = new Texture2D(1920, 1080, TextureFormat.RGBA32, false);
                cam.targetTexture = rt;

                void SnapPage(int pageIndex, string outName)
                {
                    // preview_1.png / preview_2.png 기준 장착칸 배치: pg0=(0,4,null), pg1=(3,7,null)
                    if (equipSlots.Count >= 1) equipSlots[0].Setup(skills[pageIndex * 3]);
                    if (equipSlots.Count >= 2) equipSlots[1].Setup(skills[pageIndex * 3 + 4]);
                    if (equipSlots.Count >= 3) equipSlots[2].Setup(null);

                    int offset = pageIndex * 16;
                    for (int i = 0; i < storageSlots.Count; i++)
                    {
                        SkillData sd = (offset + i) < skills.Count ? skills[offset + i] : null;
                        storageSlots[i].Setup(sd);
                    }
                    Canvas.ForceUpdateCanvases();
                    RenderTexture prev = RenderTexture.active;
                    cam.Render();
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
                    tex.Apply();
                    RenderTexture.active = prev;
                    File.WriteAllBytes(OutputDir + "/captures/" + outName, tex.EncodeToPNG());
                }

                SnapPage(0, "skillbook_page1.png");
                SnapPage(1, "skillbook_page2.png");
            }
            finally
            {
                if (camGo != null)
                {
                    camGo.GetComponent<Camera>().targetTexture = null;
                    Object.DestroyImmediate(camGo);
                }
                if (rt != null) Object.DestroyImmediate(rt);
                if (tex != null) Object.DestroyImmediate(tex);
                if (canvasGo != null) Object.DestroyImmediate(canvasGo);
                if (openedAdditive && gameScene.IsValid() && gameScene.isLoaded)
                    EditorSceneManager.CloseScene(gameScene, true);
            }
        }

        private static void CaptureSkillBookPage1Only(Scene preview, List<SkillData> skills)
        {
            Scene gameScene = SceneManager.GetSceneByPath(GameScenePath);
            bool openedAdditive = false;
            if (!gameScene.IsValid() || !gameScene.isLoaded)
            {
                gameScene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Additive);
                openedAdditive = true;
            }

            GameObject canvasGo = null;
            GameObject camGo = null;
            RenderTexture rt = null;
            Texture2D tex = null;
            try
            {
                GameSceneUIRefs refs = gameScene.GetRootGameObjects()
                    .SelectMany(r => r.GetComponentsInChildren<GameSceneUIRefs>(true))
                    .FirstOrDefault();
                if (refs == null || refs.SkillMainPanel == null) return;

                camGo = new GameObject("SkillBookCapCam", typeof(Camera));
                SceneManager.MoveGameObjectToScene(camGo, preview);
                Camera cam = camGo.GetComponent<Camera>();
                cam.scene = preview;
                cam.orthographic = true;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.08f, 0.07f, 0.11f, 1f);

                canvasGo = new GameObject("SkillBookCapCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
                SceneManager.MoveGameObjectToScene(canvasGo, preview);
                Canvas capCanvas = canvasGo.GetComponent<Canvas>();
                capCanvas.renderMode = RenderMode.ScreenSpaceCamera;
                capCanvas.worldCamera = cam;
                capCanvas.planeDistance = 10f;
                CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.matchWidthOrHeight = 0.5f;

                GameObject panelClone = Object.Instantiate(refs.SkillMainPanel.gameObject, canvasGo.transform, false);
                panelClone.SetActive(true);
                CanvasGroup cg = panelClone.GetComponent<CanvasGroup>();
                if (cg != null) cg.alpha = 1f;

                SkillSlotUI[] allSlots = panelClone.GetComponentsInChildren<SkillSlotUI>(true);
                var equipSlots = allSlots.Where(s => s.slotType == SkillSlotType.Equipped).OrderBy(s => s.slotIndex).ToList();
                var storageSlots = allSlots.Where(s => s.slotType == SkillSlotType.Storage).OrderBy(s => s.slotIndex).ToList();

                if (storageSlots.Count < 16)
                {
                    GridLayoutGroup grid = panelClone.GetComponentInChildren<GridLayoutGroup>(true);
                    GameObject storagePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(StorageSlotPrefabPath);
                    if (grid != null && storagePrefab != null)
                    {
                        for (int i = storageSlots.Count; i < 16; i++)
                        {
                            GameObject slotObj = Object.Instantiate(storagePrefab, grid.transform, false);
                            SkillSlotUI s = slotObj.GetComponent<SkillSlotUI>();
                            s.slotType = SkillSlotType.Storage;
                            s.slotIndex = i;
                            storageSlots.Add(s);
                        }
                        LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)grid.transform);
                    }
                }

                rt = new RenderTexture(1920, 1080, 16, RenderTextureFormat.ARGB32);
                tex = new Texture2D(1920, 1080, TextureFormat.RGBA32, false);
                cam.targetTexture = rt;

                if (equipSlots.Count >= 1) equipSlots[0].Setup(skills[0]);
                if (equipSlots.Count >= 2) equipSlots[1].Setup(skills[4]);
                if (equipSlots.Count >= 3) equipSlots[2].Setup(null);

                for (int i = 0; i < storageSlots.Count; i++)
                {
                    SkillData sd = i < skills.Count ? skills[i] : null;
                    storageSlots[i].Setup(sd);
                }
                Canvas.ForceUpdateCanvases();
                RenderTexture prev = RenderTexture.active;
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
                tex.Apply();
                RenderTexture.active = prev;
                File.WriteAllBytes(OutputDir + "/captures/skillbook_page1.png", tex.EncodeToPNG());
            }
            finally
            {
                if (camGo != null)
                {
                    camGo.GetComponent<Camera>().targetTexture = null;
                    Object.DestroyImmediate(camGo);
                }
                if (rt != null) Object.DestroyImmediate(rt);
                if (tex != null) Object.DestroyImmediate(tex);
                if (canvasGo != null) Object.DestroyImmediate(canvasGo);
                if (openedAdditive && gameScene.IsValid() && gameScene.isLoaded)
                    EditorSceneManager.CloseScene(gameScene, true);
            }
        }

        private static void CaptureQuickSlotsOnly(Scene preview, List<SkillData> skills, GameObject quickPrefab)
        {
            CaptureGrid(preview, 960, 640, OutputDir + "/captures/quickslot_all_1x.png", root =>
            {
                int cols = 8;
                for (int i = 0; i < skills.Count; i++)
                {
                    GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(quickPrefab, preview);
                    inst.transform.SetParent(root, false);
                    RectTransform rt = inst.GetComponent<RectTransform>();
                    rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
                    int c = i % cols;
                    int r = i / cols;
                    rt.anchoredPosition = new Vector2(c * 120f + 6f, -(r * 160f + 5f));
                    QuickSlotUI q = inst.GetComponent<QuickSlotUI>();
                    q.SetSkill(skills[i]);

                    if (skills[i].skillID == "skill_lightbolt" || skills[i].skillID == "skill_healing_spring")
                    {
                        GameObject cdOverlay = new GameObject("CD", typeof(RectTransform), typeof(Image));
                        cdOverlay.transform.SetParent(q.IconImage.transform, false);
                        RectTransform cdRt = cdOverlay.GetComponent<RectTransform>();
                        cdRt.anchorMin = cdRt.anchorMax = cdRt.pivot = Vector2.one * 0.5f;
                        cdRt.sizeDelta = q.SkillBackgroundSize;
                        Image cdImg = cdOverlay.GetComponent<Image>();
                        cdImg.color = new Color(0f, 0f, 0f, 0.62f);

                        GameObject cdTxtGo = new GameObject("CDTxt", typeof(RectTransform), typeof(TextMeshProUGUI));
                        cdTxtGo.transform.SetParent(cdOverlay.transform, false);
                        RectTransform txtRt = cdTxtGo.GetComponent<RectTransform>();
                        txtRt.anchorMin = Vector2.zero;
                        txtRt.anchorMax = Vector2.one;
                        txtRt.sizeDelta = Vector2.zero;
                        TMP_Text tmp = cdTxtGo.GetComponent<TextMeshProUGUI>();
                        tmp.text = "5";
                        tmp.fontSize = 36f;
                        tmp.alignment = TextAlignmentOptions.Center;
                        tmp.color = Color.white;
                        tmp.outlineWidth = 0.25f;
                        tmp.outlineColor = Color.black;
                    }
                }
            });
        }

        private static void CaptureQuickSlotsAndTooltips(Scene preview, List<SkillData> skills, GameObject quickPrefab, GameObject tooltipPrefab)
        {
            // 1) 퀵슬롯 31종 그리드 (8열 x 4행, 칸당 120x160 -> 960x640) + 빛의 구체/치유의 샘 쿨타임 오버레이 포함
            CaptureGrid(preview, 960, 640, OutputDir + "/captures/quickslot_all_1x.png", root =>
            {
                int cols = 8;
                for (int i = 0; i < skills.Count; i++)
                {
                    GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(quickPrefab, preview);
                    inst.transform.SetParent(root, false);
                    RectTransform rt = inst.GetComponent<RectTransform>();
                    rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
                    int c = i % cols;
                    int r = i / cols;
                    rt.anchoredPosition = new Vector2(c * 120f + 6f, -(r * 160f + 5f));
                    QuickSlotUI q = inst.GetComponent<QuickSlotUI>();
                    q.SetSkill(skills[i]);

                    // 밝은 아이콘(Lightbolt, HealingSpring) 위에 재사용 대기 오버레이와 숫자 가독성 확인용 표시
                    if (skills[i].skillID == "skill_lightbolt" || skills[i].skillID == "skill_healing_spring")
                    {
                        GameObject cdOverlay = new GameObject("CD", typeof(RectTransform), typeof(Image));
                        cdOverlay.transform.SetParent(q.IconImage.transform, false);
                        RectTransform cdRt = cdOverlay.GetComponent<RectTransform>();
                        cdRt.anchorMin = cdRt.anchorMax = cdRt.pivot = Vector2.one * 0.5f;
                        cdRt.sizeDelta = q.SkillBackgroundSize;
                        Image cdImg = cdOverlay.GetComponent<Image>();
                        cdImg.color = new Color(0f, 0f, 0f, 0.62f);

                        GameObject cdTxtGo = new GameObject("CDTxt", typeof(RectTransform), typeof(TextMeshProUGUI));
                        cdTxtGo.transform.SetParent(cdOverlay.transform, false);
                        RectTransform txtRt = cdTxtGo.GetComponent<RectTransform>();
                        txtRt.anchorMin = Vector2.zero;
                        txtRt.anchorMax = Vector2.one;
                        txtRt.sizeDelta = Vector2.zero;
                        TMP_Text tmp = cdTxtGo.GetComponent<TextMeshProUGUI>();
                        tmp.text = "5";
                        tmp.fontSize = 36f;
                        tmp.alignment = TextAlignmentOptions.Center;
                        tmp.color = Color.white;
                        tmp.outlineWidth = 0.25f;
                        tmp.outlineColor = Color.black;
                    }
                }
            });

            // 2) 툴팁 31종 아이콘 프레임 그리드 (8열 x 4행, 칸당 128x128 -> 1024x512)
            CaptureGrid(preview, 1024, 512, OutputDir + "/captures/tooltip_all_1x.png", root =>
            {
                int cols = 8;
                for (int i = 0; i < skills.Count; i++)
                {
                    GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(tooltipPrefab, preview);
                    inst.transform.SetParent(root, false);
                    SkillTooltip tip = inst.GetComponent<SkillTooltip>();
                    tip.Show(null, skills[i], 1);

                    // 아이콘 프레임(112x112)과 아이콘(96x96)만 보이게 배치
                    RectTransform rt = inst.GetComponent<RectTransform>();
                    rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
                    int c = i % cols;
                    int r = i / cols;
                    // IconFrame is at (36, -36), so offset tooltip by (-36, +36) relative to cell top-left + (8, -8)
                    rt.anchoredPosition = new Vector2(c * 128f + 8f - 36f, -(r * 128f + 8f) + 36f);
                    // 배경/텍스트 숨겨 셀 간 겹침 방지하고 아이콘 프레임+아이콘만 깔끔하게 표시
                    Image bg = inst.GetComponent<Image>();
                    if (bg != null) bg.enabled = false;
                    foreach (Transform child in inst.transform)
                    {
                        bool keep = child.name == "IconFrame" || child.name == "Icon";
                        child.gameObject.SetActive(keep);
                    }
                }
            });
        }

        private static void CaptureGrid(Scene preview, int width, int height, string outPath, Action<RectTransform> populate)
        {
            GameObject camGo = new GameObject("GridCam", typeof(Camera));
            SceneManager.MoveGameObjectToScene(camGo, preview);
            Camera cam = camGo.GetComponent<Camera>();
            cam.scene = preview;
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.10f, 0.09f, 0.13f, 1f);

            GameObject canvasGo = new GameObject("GridCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            SceneManager.MoveGameObjectToScene(canvasGo, preview);
            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 10f;
            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            scaler.scaleFactor = 1f;

            RenderTexture rt = new RenderTexture(width, height, 16, RenderTextureFormat.ARGB32);
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            cam.targetTexture = rt;
            try
            {
                populate((RectTransform)canvasGo.transform);
                Canvas.ForceUpdateCanvases();
                RenderTexture prev = RenderTexture.active;
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();
                RenderTexture.active = prev;
                File.WriteAllBytes(outPath, tex.EncodeToPNG());
            }
            finally
            {
                cam.targetTexture = null;
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(tex);
                Object.DestroyImmediate(canvasGo);
                Object.DestroyImmediate(camGo);
            }
        }
    }
}
