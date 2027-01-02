using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Nytherion.Core.Enums;
using Nytherion.GamePlay.Combat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    [InitializeOnLoad]
    public static class SpiritsGuidanceLeafTrailSetup
    {
        public const string OutputDir = "output/spirits-guidance-tail";
        private const string ApplyRequestPath = OutputDir + "/apply.request";
        private const string VerifyRequestPath = OutputDir + "/verify.request";

        private const string SpriteFolder = "Assets/Nytherion/Art/Combat/VFX/Sprites/Weapons/SpiritsGuidance/TailLeaf";
        private const string ProjPrefabPath = "Assets/Prefabs/Gameplay/Combat/Proj/Spirits'GuidanceProj.prefab";

        private static readonly string[] TierNames = { "Common", "Uncommon", "Rare", "Epic", "Legendary" };
        private static readonly string[] ColorNames = { "Green", "Violet", "Amber" };
        private static readonly Vector2Int CellSize = new Vector2Int(14, 14);
        private static readonly Vector2 CenterPivot = new Vector2(0.5f, 0.5f);
        private const int FrameCount = 6;
        private const float PixelsPerUnit = 32f;

        static SpiritsGuidanceLeafTrailSetup() => EditorApplication.update += Update;

        private static void Update()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            if (File.Exists(ApplyRequestPath))
            {
                File.Delete(ApplyRequestPath);
                try
                {
                    Apply();
                }
                catch (Exception ex)
                {
                    Directory.CreateDirectory(OutputDir);
                    File.WriteAllText(OutputDir + "/apply_result.txt", "FAIL\n" + ex);
                    Debug.LogException(ex);
                }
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

        [MenuItem("Tools/Nytherion/발사 연출/24번 정령의 인도 잎 꼬리 적용")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");
            }

            Directory.CreateDirectory(OutputDir);
            var log = new List<string>();
            var framesTable = new Sprite[TierNames.Length, ColorNames.Length][];

            for (int t = 0; t < TierNames.Length; t++)
            {
                for (int c = 0; c < ColorNames.Length; c++)
                {
                    string path = $"{SpriteFolder}/SpiritsGuidanceTailLeaf_{TierNames[t]}_{ColorNames[c]}.png";
                    IgnitionMuzzleSetup.SliceSheet(path, CellSize, FrameCount, CenterPivot, PixelsPerUnit);
                    Sprite[] frames = IgnitionMuzzleSetup.LoadFrames(path);
                    if (frames.Length != FrameCount)
                    {
                        throw new InvalidOperationException($"{path} 프레임 수 불일치: {frames.Length}");
                    }
                    framesTable[t, c] = frames;
                }
            }
            log.Add("PASS 15장 시트 슬라이스 완료 (84x14, 14x14 x 6, 32PPU, Point, 무압축, 가운데 피벗)");

            GameObject root = PrefabUtility.LoadPrefabContents(ProjPrefabPath);
            try
            {
                SpiritsGuidanceTrail oldTrail = root.GetComponent<SpiritsGuidanceTrail>();
                if (oldTrail != null)
                {
                    Object.DestroyImmediate(oldTrail, true);
                    log.Add("PASS Spirits'GuidanceProj.prefab에서 기존 SpiritsGuidanceTrail 제거");
                }

                SpiritsGuidanceLeafTrail leafTrail = root.GetComponent<SpiritsGuidanceLeafTrail>()
                    ?? root.AddComponent<SpiritsGuidanceLeafTrail>();

                var so = new SerializedObject(leafTrail);
                SerializedProperty setsProp = so.FindProperty("tierLeafSets");
                setsProp.arraySize = TierNames.Length;

                for (int t = 0; t < TierNames.Length; t++)
                {
                    SerializedProperty setProp = setsProp.GetArrayElementAtIndex(t);
                    AssignSpriteArray(setProp.FindPropertyRelative("greenFrames"), framesTable[t, 0]);
                    AssignSpriteArray(setProp.FindPropertyRelative("violetFrames"), framesTable[t, 1]);
                    AssignSpriteArray(setProp.FindPropertyRelative("amberFrames"), framesTable[t, 2]);
                }

                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, ProjPrefabPath);
                log.Add("PASS Spirits'GuidanceProj.prefab SpiritsGuidanceLeafTrail 15종(5등급x3색x6프레임) 연결 완료");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.SaveAssets();
            File.WriteAllLines(OutputDir + "/apply_result.txt", log);
            Debug.Log("[SpiritsGuidanceLeafTrailSetup] 24번 정령의 인도 투사체 꼬리 적용 완료");
        }

        [MenuItem("Tools/Nytherion/발사 연출/24번 정령의 인도 잎 꼬리 검증")]
        public static void Verify()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");
            }

            Directory.CreateDirectory(OutputDir);
            var lines = new List<string>();
            bool allPassed = true;

            void Check(bool condition, string label, string detail = "")
            {
                if (!condition) allPassed = false;
                string suffix = string.IsNullOrEmpty(detail) ? string.Empty : " | " + detail;
                lines.Add((condition ? "PASS " : "FAIL ") + label + suffix);
            }

            // 1. 15장 임포트·슬라이스 검증
            bool allSheetsOk = true;
            for (int t = 0; t < TierNames.Length; t++)
            {
                for (int c = 0; c < ColorNames.Length; c++)
                {
                    string path = $"{SpriteFolder}/SpiritsGuidanceTailLeaf_{TierNames[t]}_{ColorNames[c]}.png";
                    var imp = AssetImporter.GetAtPath(path) as TextureImporter;
                    var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                    Sprite[] frames = IgnitionMuzzleSetup.LoadFrames(path);
                    bool ok = imp != null && tex != null &&
                              tex.width == 84 && tex.height == 14 &&
                              Mathf.Approximately(imp.spritePixelsPerUnit, PixelsPerUnit) &&
                              imp.filterMode == FilterMode.Point &&
                              imp.textureCompression == TextureImporterCompression.Uncompressed &&
                              frames.Length == FrameCount &&
                              frames.All(f => Mathf.Approximately(f.rect.width, 14f) &&
                                              Mathf.Approximately(f.rect.height, 14f) &&
                                              Mathf.Abs(f.pivot.x / f.rect.width - 0.5f) <= 0.001f &&
                                              Mathf.Abs(f.pivot.y / f.rect.height - 0.5f) <= 0.001f);
                    if (!ok) allSheetsOk = false;
                }
            }
            Check(allSheetsOk, "15장 시트 임포트·슬라이스(84x14, 14x14x6, 32PPU, Point, 무압축, 가운데 피벗)");

            // 2. 프리팹 검증: Spirits'GuidanceProj에만 새 꼬리, 다크볼트/라이트볼트/매직미사일 불변
            GameObject projPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ProjPrefabPath);
            Check(projPrefab != null &&
                  projPrefab.GetComponent<SpiritsGuidanceTrail>() == null &&
                  projPrefab.GetComponent<SpiritsGuidanceLeafTrail>() != null,
                "Spirits'GuidanceProj.prefab 새 꼬리 교체 및 구 SpiritsGuidanceTrail 제거");

            CheckOtherProjUnchanged("Darkbolt", true, Check);
            CheckOtherProjUnchanged("Lightbolt", true, Check);
            CheckOtherProjUnchanged("MagicMissile", false, Check);

            // 3. 미리보기 씬 동작 검증
            Scene previewScene = EditorSceneManager.NewPreviewScene();
            using (new EditorSceneCleanupScope())
            {
                try
                {
                    GameObject projGo = (GameObject)PrefabUtility.InstantiatePrefab(projPrefab, previewScene);
                    var sr = projGo.GetComponent<SpriteRenderer>();
                    sr.sortingOrder = 10;
                    var leafTrail = projGo.GetComponent<SpiritsGuidanceLeafTrail>();

                    // 등급 5 x 색 3 선택 검증
                    bool allMatrixOk = true;
                    Rarity[] rarities = { Rarity.Common, Rarity.Uncommon, Rarity.Rare, Rarity.Epic, Rarity.Legendary };
                    for (int t = 0; t < rarities.Length; t++)
                    {
                        for (int c = 0; c < 3; c++)
                        {
                            leafTrail.SetVariant(c, rarities[t]);
                            Sprite[] f = leafTrail.ActiveFrames;
                            string expectedPrefix = $"SpiritsGuidanceTailLeaf_{TierNames[t]}_{ColorNames[c]}";
                            if (f == null || f.Length != 6 || !f[0].name.StartsWith(expectedPrefix))
                            {
                                allMatrixOk = false;
                            }
                        }
                    }
                    Check(allMatrixOk, "등급 5 x 색 3 스프라이트 선택 정확성");

                    // 생성 간격·크기(0.8)·정렬(-1)·90도 회전·유도 곡선·도탄·빠른 탄속·명중 뒤 잔여 재생·풀 재사용 검증
                    PixelTrailPieces pool = PixelTrailPieces.GetSharedSpriteHost(previewScene);
                    pool.Clear();

                    leafTrail.SetVariant(0, Rarity.Legendary);
                    projGo.transform.position = Vector3.zero;
                    leafTrail.Step(Vector3.zero); // 첫 프레임 위치 기록

                    // 유도 곡선 + 도탄 경로 시뮬레이션 (고속 25u/s 포함)
                    int totalSpawned = 0;
                    Vector3 pos = Vector3.zero;
                    for (int i = 1; i <= 25; i++)
                    {
                        float angle = i <= 15 ? i * 5f : (180f - (i - 15) * 8f); // 15 이후 도탄 반전
                        Vector3 dir = new Vector3(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad), 0f);
                        pos += dir * 0.42f; // 0.42u/step (~25u/s @60fps)
                        projGo.transform.position = pos;
                        totalSpawned += leafTrail.Step(pos);
                        pool.Tick(0.016f);
                    }

                    var pieceRenderers = pool.GetComponentsInChildren<SpriteRenderer>(true)
                        .Where(r => r != null && r.enabled).ToArray();
                    bool scaleOk = pieceRenderers.Length > 0 && pieceRenderers.All(r => Mathf.Abs(r.transform.localScale.x - 0.8f) <= 0.001f);
                    bool orderOk = pieceRenderers.Length > 0 && pieceRenderers.All(r => r.sortingOrder == sr.sortingOrder - 1);
                    bool rot90Ok = pieceRenderers.Length > 0 && pieceRenderers.All(r =>
                    {
                        float z = Mathf.Repeat(r.transform.eulerAngles.z, 360f);
                        return Mathf.Abs(z % 90f) <= 0.01f || Mathf.Abs((z % 90f) - 90f) <= 0.01f;
                    });
                    Check(totalSpawned >= 20 && scaleOk && orderOk && rot90Ok,
                        "고속·곡선·도탄 생성 간격·크기(0.8)·정렬(-1)·90도 회전 검증",
                        $"spawned={totalSpawned}, active={pieceRenderers.Length}, scale={scaleOk}, order={orderOk}, rot90={rot90Ok}");

                    // 명중 뒤 투사체 비활성화 후에도 잔여 잎 재생 및 수명 종료 소멸
                    int activeBeforeDisable = pool.ActiveCount;
                    projGo.SetActive(false);
                    pool.Tick(0.10f);
                    int activeMid = pool.ActiveCount;
                    pool.Tick(0.50f);
                    int activeAfterExpire = pool.ActiveCount;
                    Check(activeBeforeDisable > 0 && activeMid > 0 && activeAfterExpire == 0,
                        "명중(반환) 뒤 잔여 잎 재생 후 수명(0.30~0.46s) 내 완전 소멸",
                        $"before={activeBeforeDisable}, mid={activeMid}, after={activeAfterExpire}");

                    // 풀 재사용 시 이전 위치와 이어지지 않음
                    projGo.transform.position = new Vector3(100f, 50f, 0f);
                    projGo.SetActive(true);
                    leafTrail.SetVariant(1, Rarity.Common);
                    int firstFrameSpawn = leafTrail.Step(projGo.transform.position);
                    int afterSmallMove = leafTrail.Step(projGo.transform.position + new Vector3(0.05f, 0f, 0f));
                    Check(firstFrameSpawn == 0 && afterSmallMove == 0,
                        "풀 재사용 시 이전 위치와 이어지지 않음(0.15u 전 미생성)");

                    // 빈 스프라이트 방어 (오류 없이 무시)
                    var emptyGo = new GameObject("EmptyLeafTrail");
                    SceneManager.MoveGameObjectToScene(emptyGo, previewScene);
                    emptyGo.AddComponent<SpriteRenderer>();
                    var emptyTrail = emptyGo.AddComponent<SpiritsGuidanceLeafTrail>();
                    emptyTrail.SetVariant(0, Rarity.Common);
                    int emptySpawn = emptyTrail.Step(Vector3.zero) + emptyTrail.Step(new Vector3(1f, 0f, 0f));
                    Check(emptySpawn == 0, "빈 스프라이트 시 오류 없이 통과");

                    // 5등급 시안 비교용 캡처
                    CaptureTiers(previewScene, projGo, leafTrail, pool);
                }
                finally
                {
                    EditorSceneManager.ClosePreviewScene(previewScene);
                }
            }

            lines.Insert(0, allPassed ? "OVERALL PASS" : "OVERALL FAIL");
            File.WriteAllLines(OutputDir + "/verify_result.txt", lines);
            Debug.Log("[SpiritsGuidanceLeafTrailSetup] 24번 검증 완료: " + (allPassed ? "PASS" : "FAIL"));
        }

        private static void CheckOtherProjUnchanged(string nameHint, bool expectOldTrail, Action<bool, string, string> check)
        {
            string[] guids = AssetDatabase.FindAssets(nameHint + " t:Prefab", new[] { "Assets/Prefabs" });
            bool foundAny = false;
            bool allOk = true;
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.IndexOf("Proj", StringComparison.OrdinalIgnoreCase) < 0) continue;
                GameObject go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (go == null) continue;
                foundAny = true;
                bool hasLeaf = go.GetComponent<SpiritsGuidanceLeafTrail>() != null;
                bool hasOld = go.GetComponent<SpiritsGuidanceTrail>() != null;
                if (hasLeaf || (expectOldTrail && !hasOld)) allOk = false;
            }
            check(foundAny && allOk, $"{nameHint} 투사체 프리팹 불변 확인", $"found={foundAny}");
        }

        private static void CaptureTiers(Scene previewScene, GameObject projGo, SpiritsGuidanceLeafTrail leafTrail, PixelTrailPieces pool)
        {
            string capDir = OutputDir + "/captures";
            Directory.CreateDirectory(capDir);

            var camGo = new GameObject("LeafTrailCam");
            SceneManager.MoveGameObjectToScene(camGo, previewScene);
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 1.2f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.24f, 0.26f, 0.28f, 1f);
            cam.transform.position = new Vector3(1.8f, 0f, -10f);
            cam.scene = previewScene;

            var rt = new RenderTexture(480, 180, 24, RenderTextureFormat.ARGB32);
            rt.filterMode = FilterMode.Point;
            cam.targetTexture = rt;
            var tex = new Texture2D(480, 180, TextureFormat.RGBA32, false);

            Rarity[] rarities = { Rarity.Common, Rarity.Uncommon, Rarity.Rare, Rarity.Epic, Rarity.Legendary };
            try
            {
                for (int t = 0; t < rarities.Length; t++)
                {
                    pool.Clear();
                    projGo.SetActive(true);
                    projGo.transform.position = Vector3.zero;
                    leafTrail.SetVariant(t % 3, rarities[t]);
                    leafTrail.Step(Vector3.zero);
                    for (int s = 1; s <= 24; s++)
                    {
                        float x = s * 0.14f;
                        float y = Mathf.Sin(s * 0.2f) * 0.18f;
                        projGo.transform.position = new Vector3(x, y, 0f);
                        leafTrail.Step(projGo.transform.position);
                        pool.Tick(0.0175f);
                    }
                    cam.Render();
                    RenderTexture prev = RenderTexture.active;
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                    tex.Apply();
                    RenderTexture.active = prev;
                    File.WriteAllBytes(Path.Combine(capDir, $"tier_{TierNames[t]}.png"), tex.EncodeToPNG());
                }
            }
            finally
            {
                pool.Clear();
                cam.targetTexture = null;
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(tex);
                Object.DestroyImmediate(camGo);
            }
        }

        private static void AssignSpriteArray(SerializedProperty prop, Sprite[] sprites)
        {
            prop.arraySize = sprites.Length;
            for (int i = 0; i < sprites.Length; i++)
            {
                prop.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
            }
        }
    }
}
