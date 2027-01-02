using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Nytherion.Core.Enums;
using Nytherion.Core.Interfaces;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.GamePlay.Combat;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    /// <summary>잔향 표창의 휘두르기·비행 잔상·차징·발사 이펙트 그림·프리팹·데이터 연결과 검증을 수행합니다.</summary>
    [InitializeOnLoad]
    public static class AfterglowShurikenSetup
    {
        private const string LegacyOutput = "output/afterglow-shuriken";
        public const string FxOutput = "output/afterglow-fx";
        public const string FxApplyRequest = FxOutput + "/apply.request";
        public const string FxResultPath = FxOutput + "/result.txt";

        private const string SpriteFolder = "Assets/Nytherion/Art/Combat/Weapons/Sprites/Afterglow/";
        private const string VfxSpriteFolder = "Assets/Nytherion/Art/Combat/VFX/Sprites/Weapons/Afterglow/";
        private const string IconFolder = "Assets/Nytherion/Art/Combat/Weapons/Icons/Afterglow/";
        private const string TemplatePath = "Assets/Prefabs/Gameplay/Combat/Weapons/Templates/RangedWeapon_Template.prefab";
        private const string WeaponPath = "Assets/Prefabs/Gameplay/Combat/Weapons/Generated/Afterglow.prefab";
        private const string ProjectilePath = "Assets/Prefabs/Gameplay/Combat/Proj/AfterglowProj.prefab";
        private const string ChargePrefabPath = "Assets/Prefabs/Gameplay/Combat/VFX/AfterglowCharging.prefab";
        private const string ChargedFlashPrefabPath = "Assets/Prefabs/Gameplay/Combat/VFX/AfterglowChargedFlash.prefab";
        private const string ChargedFlashAnimFolder = "Assets/Nytherion/Art/Combat/VFX/Animations/Weapons/AfterglowChargedFlash";
        private const string DataPath = "Assets/Nytherion/Data/ScriptableObjects/Weapons/Afterglow.asset";

        private const float WeaponScale = 0.6f;
        private static readonly Vector2 CenterPivot = new Vector2(0.5f, 0.5f);
        private static readonly Vector2 TailPivot = new Vector2(0.8259f, 0.4896f);
        private static readonly Vector2 ReleasePivot = new Vector2(0.1667f, 0.5f);

        static AfterglowShurikenSetup() => EditorApplication.update += ProcessRequest;

        private static void ProcessRequest()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode) return;

            if (File.Exists(FxApplyRequest))
            {
                File.Delete(FxApplyRequest);
                try { Apply(FxResultPath); }
                catch (Exception error)
                {
                    Directory.CreateDirectory(FxOutput);
                    File.WriteAllText(FxResultPath, "RESULT: FAIL\nEXCEPTION: " + error, Encoding.UTF8);
                    Debug.LogException(error);
                }
                return;
            }

            if (File.Exists(LegacyOutput + "/setup.request"))
            {
                File.Delete(LegacyOutput + "/setup.request");
                try { Apply(LegacyOutput + "/verification.txt"); }
                catch (Exception error)
                {
                    Directory.CreateDirectory(LegacyOutput);
                    File.WriteAllText(LegacyOutput + "/verification.txt", "FAIL " + error, Encoding.UTF8);
                    Debug.LogException(error);
                }
            }
        }

        [MenuItem("Tools/Nytherion/Afterglow/표창 및 이펙트 적용 및 검증")]
        public static void Apply() => Apply(FxResultPath);

        public static void Apply(string reportPath)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");
            Directory.CreateDirectory(LegacyOutput);
            Directory.CreateDirectory(FxOutput);

            var tiers = new ShurikenWeapon.TierFrames[5];
            for (int i = 0; i < tiers.Length; i++)
            {
                string tier = ((Rarity)i).ToString();
                tiers[i] = new ShurikenWeapon.TierFrames
                {
                    spin = Slice(SpriteFolder + "Shuriken_" + tier + "_Spin.png", new Vector2Int(64, 64), CenterPivot, 8),
                    trail = Slice(SpriteFolder + "Shuriken_" + tier + "_Trail.png", new Vector2Int(64, 64), CenterPivot, 32),
                    glow = Slice(SpriteFolder + "Shuriken_" + tier + "_Glow.png", new Vector2Int(64, 64), CenterPivot, 32),
                    tail = Slice(SpriteFolder + "Shuriken_" + tier + "_Tail.png", new Vector2Int(112, 48), TailPivot, 12)
                };
            }

            Sprite[] swing = Slice(SpriteFolder + "AfterglowSwing.png", new Vector2Int(96, 96), CenterPivot, 10);
            Sprite[] chargeAll = Slice(VfxSpriteFolder + "AfterglowCharge.png", new Vector2Int(80, 80), CenterPivot, 48);
            Sprite[] chargeGather = chargeAll.Take(36).ToArray();
            Sprite[] chargeLoop = chargeAll.Skip(36).Take(12).ToArray();
            Sprite[] release = Slice(VfxSpriteFolder + "AfterglowRelease.png", new Vector2Int(96, 64), ReleasePivot, 5);

            WeaponData data = AssetDatabase.LoadAssetAtPath<WeaponData>(DataPath);
            Require(data != null, "잔향 데이터");

            ShurikenWeapon weapon = BuildWeapon(tiers, swing, data.tierVisuals[0].weaponSprite);
            AddProjectileVisual();
            ConfigureChargePrefab(chargeGather, chargeLoop);
            ConfigureChargedFlashPrefab(release);

            // 피해·사거리·재사용 시간·탄속·차징 시간은 바꾸지 않습니다.
            Undo.RecordObject(data, "잔향 표창 이펙트 적용");
            data.weaponPrefab = weapon;
            data.visualScale = WeaponScale;
            data.visualPositionOffset = Vector3.zero;
            data.firePointOffset = Vector3.zero;
            data.useStaffRecoil = false;
            data.chargeEffectPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ChargePrefabPath);
            data.chargedFireEffectPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ChargedFlashPrefabPath);
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();

            Verify(tiers, swing, chargeGather, chargeLoop, release, reportPath);
            Debug.Log("[AfterglowShurikenSetup] 잔향 표창 및 이펙트 적용 및 검증 완료");
        }

        private static Sprite[] Slice(string path, Vector2Int cell, Vector2 pivot, int expectedCount)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            Texture2D sheet = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            Require(sheet != null, path);
            if (sheet.width % cell.x != 0 || sheet.height % cell.y != 0)
                throw new InvalidOperationException($"{path} 크기({sheet.width}x{sheet.height})가 칸({cell.x}x{cell.y})으로 나누어지지 않습니다.");

            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            Require(importer != null, path + " TextureImporter");

            int columns = sheet.width / cell.x;
            int rows = sheet.height / cell.y;
            bool isCenter = Vector2.Distance(pivot, CenterPivot) < 0.0001f;
            SpriteAlignment alignment = isCenter ? SpriteAlignment.Center : SpriteAlignment.Custom;

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = 32f;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;

            var factory = new SpriteDataProviderFactories();
            factory.Init();
            var provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            SpriteRect[] previous = provider.GetSpriteRects();
            var rects = new SpriteRect[columns * rows];
            string prefix = Path.GetFileNameWithoutExtension(path);

            for (int i = 0; i < rects.Length; i++)
            {
                var rect = new Rect((i % columns) * cell.x, (rows - 1 - (i / columns)) * cell.y, cell.x, cell.y);
                SpriteRect existing = previous.FirstOrDefault(value => value.rect == rect);
                rects[i] = new SpriteRect
                {
                    name = existing != null ? existing.name : prefix + "_" + i,
                    rect = rect,
                    alignment = alignment,
                    pivot = pivot,
                    spriteID = existing != null ? existing.spriteID : GUID.Generate()
                };
            }

            provider.SetSpriteRects(rects);
            provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(
                rects.Select(rect => new SpriteNameFileIdPair(rect.name, rect.spriteID)));
            provider.Apply();
            importer.SaveAndReimport();

            // 위에서 아래, 왼쪽에서 오른쪽 순서로 정렬합니다.
            Sprite[] frames = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>()
                .OrderByDescending(sprite => sprite.rect.y).ThenBy(sprite => sprite.rect.x).ToArray();
            Require(frames.Length == expectedCount, $"{path} 프레임 {frames.Length} != {expectedCount}");
            return frames;
        }

        private static ShurikenWeapon BuildWeapon(ShurikenWeapon.TierFrames[] tiers, Sprite[] swing, Sprite sprite)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(WeaponPath) == null)
                Require(AssetDatabase.CopyAsset(TemplatePath, WeaponPath), "무기 프리팹 복사");

            GameObject root = PrefabUtility.LoadPrefabContents(WeaponPath);
            try
            {
                root.name = "Afterglow";
                ShurikenWeapon weapon = root.GetComponent<ShurikenWeapon>();
                if (weapon == null)
                {
                    GenericRangedWeapon generic = root.GetComponent<GenericRangedWeapon>();
                    Require(generic != null, "템플릿 무기 컴포넌트");
                    Transform firePoint = generic.firePoint;
                    string poolTag = generic.projectilePoolTag;
                    Object.DestroyImmediate(generic);
                    weapon = root.AddComponent<ShurikenWeapon>();
                    weapon.firePoint = firePoint;
                    weapon.projectilePoolTag = poolTag;
                }

                SpriteRenderer renderer = root.GetComponent<SpriteRenderer>();
                renderer.sprite = sprite;
                Transform swingTransform = root.transform.Find("SwingArc");
                if (swingTransform == null)
                {
                    swingTransform = new GameObject("SwingArc").transform;
                    swingTransform.SetParent(root.transform, false);
                }
                if (!swingTransform.TryGetComponent(out SpriteRenderer swingRenderer))
                    swingRenderer = swingTransform.gameObject.AddComponent<SpriteRenderer>();
                swingRenderer.gameObject.layer = root.layer;
                swingRenderer.sharedMaterial = renderer.sharedMaterial;
                swingRenderer.sortingLayerID = renderer.sortingLayerID;
                swingRenderer.sortingOrder = renderer.sortingOrder;
                swingRenderer.sprite = null;

                var serialized = new SerializedObject(weapon);
                SerializedProperty list = serialized.FindProperty("tierFrames");
                list.arraySize = tiers.Length;
                for (int i = 0; i < tiers.Length; i++)
                {
                    SerializedProperty element = list.GetArrayElementAtIndex(i);
                    SetSprites(element.FindPropertyRelative("spin"), tiers[i].spin);
                    SetSprites(element.FindPropertyRelative("trail"), tiers[i].trail);
                    SetSprites(element.FindPropertyRelative("glow"), tiers[i].glow);
                    SetSprites(element.FindPropertyRelative("tail"), tiers[i].tail);
                }
                SetSprites(serialized.FindProperty("swingFrames"), swing);
                serialized.FindProperty("swingRenderer").objectReferenceValue = swingRenderer;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, WeaponPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            return AssetDatabase.LoadAssetAtPath<GameObject>(WeaponPath).GetComponent<ShurikenWeapon>();
        }

        private static void ConfigureChargePrefab(Sprite[] gatherFrames, Sprite[] loopFrames)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(ChargePrefabPath);
            try
            {
                root.transform.localPosition = Vector3.zero;
                root.transform.localRotation = Quaternion.identity;
                root.transform.localScale = Vector3.one;

                Animator oldAnimator = root.GetComponent<Animator>();
                if (oldAnimator != null) Object.DestroyImmediate(oldAnimator);

                Transform visual = root.transform.Find("Visual");
                if (visual == null)
                {
                    visual = new GameObject("Visual").transform;
                    visual.SetParent(root.transform, false);
                }
                visual.localPosition = Vector3.zero;
                visual.localRotation = Quaternion.identity;
                visual.localScale = Vector3.one;

                SpriteRenderer sr = visual.GetComponent<SpriteRenderer>();
                if (sr == null) sr = visual.gameObject.AddComponent<SpriteRenderer>();
                sr.sprite = gatherFrames[0];
                sr.sortingOrder = 2;

                AfterglowChargeEffect effect = root.GetComponent<AfterglowChargeEffect>();
                if (effect == null) effect = root.AddComponent<AfterglowChargeEffect>();
                var so = new SerializedObject(effect);
                so.FindProperty("visualRenderer").objectReferenceValue = sr;
                SetSprites(so.FindProperty("gatherFrames"), gatherFrames);
                SetSprites(so.FindProperty("loopFrames"), loopFrames);
                so.FindProperty("fullLoopFps").floatValue = 36f;
                so.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, ChargePrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static void ConfigureChargedFlashPrefab(Sprite[] releaseFrames)
        {
            const float fps = 25f; // 0.04s per frame, 5 frames = 0.20s
            string clipPath = ChargedFlashAnimFolder + "/AfterglowChargedFlash.anim";
            string controllerPath = ChargedFlashAnimFolder + "/AfterglowChargedFlash.controller";

            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            if (clip == null)
            {
                clip = new AnimationClip();
                AssetDatabase.CreateAsset(clip, clipPath);
            }

            clip.frameRate = fps;
            clip.wrapMode = WrapMode.Once;
            var keys = new ObjectReferenceKeyframe[releaseFrames.Length];
            for (int i = 0; i < releaseFrames.Length; i++)
                keys[i] = new ObjectReferenceKeyframe { time = i / fps, value = releaseFrames[i] };

            AnimationUtility.SetObjectReferenceCurve(clip,
                EditorCurveBinding.PPtrCurve(string.Empty, typeof(SpriteRenderer), "m_Sprite"), keys);
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = false;
            settings.startTime = 0f;
            settings.stopTime = releaseFrames.Length / fps;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            AnimationUtility.SetAnimationEvents(clip, new[]
            {
                new AnimationEvent { time = releaseFrames.Length / fps, functionName = nameof(SpriteMuzzleFlashEffect.AnimationFinished) }
            });
            EditorUtility.SetDirty(clip);

            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
            if (controller != null && controller.layers.Length > 0)
            {
                AnimatorStateMachine sm = controller.layers[0].stateMachine;
                if (sm.defaultState != null) sm.defaultState.motion = clip;
                EditorUtility.SetDirty(controller);
            }

            GameObject root = PrefabUtility.LoadPrefabContents(ChargedFlashPrefabPath);
            try
            {
                root.transform.localPosition = Vector3.zero;
                root.transform.localRotation = Quaternion.identity;
                root.transform.localScale = new Vector3(WeaponScale, WeaponScale, WeaponScale);

                SpriteRenderer sr = root.GetComponent<SpriteRenderer>();
                if (sr != null) sr.sprite = releaseFrames[0];

                Animator anim = root.GetComponent<Animator>();
                if (anim != null)
                {
                    anim.enabled = false;
                    if (controller != null) anim.runtimeAnimatorController = controller;
                }

                SpriteMuzzleFlashEffect muzzle = root.GetComponent<SpriteMuzzleFlashEffect>();
                Require(muzzle != null, "AfterglowChargedFlash SpriteMuzzleFlashEffect");
                var so = new SerializedObject(muzzle);
                so.FindProperty("animationClip").objectReferenceValue = clip;
                so.FindProperty("muzzleOffset").vector3Value = Vector3.zero;
                so.FindProperty("inheritMuzzleTransform").boolValue = false;
                so.FindProperty("usePrefabPositionOffset").boolValue = false;
                so.FindProperty("preserveVerticalOrientation").boolValue = false;
                so.FindProperty("sortingOrderOffset").intValue = 2;
                so.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, ChargedFlashPrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static void SetSprites(SerializedProperty property, Sprite[] sprites)
        {
            property.arraySize = sprites.Length;
            for (int i = 0; i < sprites.Length; i++)
                property.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
        }

        private static void AddProjectileVisual()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(ProjectilePath);
            try
            {
                if (root.GetComponent<ShurikenProjectileVisual>() != null) return;
                root.AddComponent<ShurikenProjectileVisual>();
                PrefabUtility.SaveAsPrefabAsset(root, ProjectilePath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static void Verify(
            ShurikenWeapon.TierFrames[] tiers,
            Sprite[] swing,
            Sprite[] chargeGather,
            Sprite[] chargeLoop,
            Sprite[] release,
            string reportPath)
        {
            var report = new List<string>();
            WeaponData data = AssetDatabase.LoadAssetAtPath<WeaponData>(DataPath);
            Require(data.weaponPrefab is ShurikenWeapon, "무기 프리팹 연결");
            Require(Mathf.Approximately(data.damage, 12f) && Mathf.Approximately(data.range, 5f) &&
                Mathf.Approximately(data.cooldown, 0.65f) && Mathf.Approximately(data.projectileSpeed, 10f) &&
                Mathf.Approximately(data.maxChargeTime, 1f) && Mathf.Approximately(data.visualScale, WeaponScale), "전투 수치·크기 유지");
            Require(data.tierVisuals.Length == 5 && data.tierVisuals.All(v => v.weaponSprite != null && v.icon != null), "등급 그림 5종");

            // 피벗·프레임 수 검증
            Require(swing.Length == 10, "휘두르기 10장");
            Require(chargeGather.Length == 36 && chargeLoop.Length == 12, "차징 36+12장");
            Require(release.Length == 5, "발사 5장");
            Vector2 relPivotNorm = new Vector2(release[0].pivot.x / release[0].rect.width, release[0].pivot.y / release[0].rect.height);
            Require(Vector2.Distance(relPivotNorm, ReleasePivot) < 0.002f, "발사 피벗 (0.1667, 0.5)");

            for (int i = 0; i < 5; i++)
            {
                string tier = ((Rarity)i).ToString();
                Require(tiers[i].spin.Length == 8 && tiers[i].trail.Length == 32 &&
                    tiers[i].glow.Length == 32 && tiers[i].tail.Length == 12, tier + " 프레임 수");
                Vector2 tailPivotNorm = new Vector2(tiers[i].tail[0].pivot.x / tiers[i].tail[0].rect.width,
                    tiers[i].tail[0].pivot.y / tiers[i].tail[0].rect.height);
                Require(Vector2.Distance(tailPivotNorm, TailPivot) < 0.002f, tier + " 꼬리 피벗 (0.8259, 0.4896)");
                Require(AssetDatabase.GetAssetPath(data.tierVisuals[i].weaponSprite) == SpriteFolder + "Afterglow_" + tier + ".png" &&
                    AssetDatabase.GetAssetPath(data.tierVisuals[i].icon) == IconFolder + "Afterglow_" + tier + "_Icon.png", tier + " 그림 경로");
            }

            // 차징 프리팹 / 발사 프리팹 검증
            GameObject chargePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ChargePrefabPath);
            Require(chargePrefab != null && chargePrefab.transform.localPosition == Vector3.zero &&
                chargePrefab.transform.localScale == Vector3.one, "차징 프리팹 루트 위치 0·크기 1");
            Transform chargeVis = chargePrefab.transform.Find("Visual");
            Require(chargeVis != null && chargeVis.localPosition == Vector3.zero &&
                chargeVis.localScale == Vector3.one, "차징 프리팹 자식 위치 0·크기 1");
            AfterglowChargeEffect chargeComp = chargePrefab.GetComponent<AfterglowChargeEffect>();
            Require(chargeComp != null && chargeComp.GatherFrames.Length == 36 &&
                chargeComp.LoopFrames.Length == 12 && Mathf.Approximately(chargeComp.FullLoopFps, 36f), "차징 컴포넌트 36+12장 @ 36fps");

            GameObject flashPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ChargedFlashPrefabPath);
            SpriteMuzzleFlashEffect flashComp = flashPrefab.GetComponent<SpriteMuzzleFlashEffect>();
            Require(flashComp != null && Vector3.Distance(flashPrefab.transform.localScale, Vector3.one * WeaponScale) < 0.001f &&
                Mathf.Abs(flashComp.Duration - 0.2f) < 0.002f, "차징 발사 프리팹 0.6배·0.20초");

            GameObject template = AssetDatabase.LoadAssetAtPath<GameObject>(TemplatePath);
            Require(template.GetComponent<GenericRangedWeapon>() != null && template.transform.Find("SwingArc") == null, "공용 템플릿 보존");
            report.Add("PASS 임포트·프레임 수·피벗·5등급 연결 (회전 40 / 잔상 160 / 밝기 160 / 꼬리 60 / 휘두르기 10 / 차징 48 / 발사 5)");

            Scene preview = EditorSceneManager.NewPreviewScene();
            WeaponData legendary = Object.Instantiate(data);
            legendary.ApplyRarityStats(Rarity.Legendary);
            try
            {
                VerifyWeaponAndCharge(preview, legendary, tiers, swing, chargePrefab);
                report.Add("PASS 무기 동작(5장 휘두르기·고속 공속 겹침·차징 밝기/번쩍임/펄스·취소/교체 초기화·차징 프리팹 진행률 연동)");
                VerifyProjectile(preview, tiers[4]);
                report.Add("PASS 투사체(꼬리 시작/반복/마무리·왼쪽 조준 미반전·복제 Copy·다중 투사체·적중 은하 3개/숨김/복귀·풀 재사용 초기화)");
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(preview);
                Object.DestroyImmediate(legendary);
            }

            var output = new StringBuilder();
            output.AppendLine("RESULT: PASS");
            foreach (string line in report) output.AppendLine(line);
            File.WriteAllText(reportPath, output.ToString(), Encoding.UTF8);
            if (reportPath != LegacyOutput + "/verification.txt")
                File.WriteAllLines(LegacyOutput + "/verification.txt", report);
        }

        private static void VerifyWeaponAndCharge(
            Scene preview,
            WeaponData data,
            ShurikenWeapon.TierFrames[] tiers,
            Sprite[] swing,
            GameObject chargePrefab)
        {
            var playerRoot = new GameObject("PlayerRoot");
            SceneManager.MoveGameObjectToScene(playerRoot, preview);
            PlayerCombat combat = playerRoot.AddComponent<PlayerCombat>();
            var point = new GameObject("WeaponPoint");
            point.transform.SetParent(playerRoot.transform, false);

            var weapon = (ShurikenWeapon)PrefabUtility.InstantiatePrefab(data.weaponPrefab, preview);
            weapon.transform.SetParent(point.transform, false);
            weapon.transform.localScale = Vector3.one * WeaponScale;
            SpriteRenderer renderer = weapon.GetComponent<SpriteRenderer>();
            Set(weapon, "weaponRenderer", renderer);
            Set(weapon, "ownerCombat", combat);
            Set(combat, "currentWeapon", weapon);
            weapon.weaponData = data;
            Set(weapon, "lastAttackTime", -100f);
            Call(weapon, "ResetPose");
            Set(weapon, "releasedAt", Time.time - 10f);
            Call(weapon, "LateUpdate");
            Require(renderer.sprite == tiers[(int)data.rarity].spin[0], "대기 그림");
            Require(((Vector2)weapon.transform.localPosition - new Vector2(0.17f, -0.13f)).magnitude < 0.01f, "대기 손 위치");

            // 휘두르기 5장 검증 (0: 출시 0.03s전, 1~4: 출시 후 0.035s씩, 0.14s 이후 소멸)
            weapon.Attack(Vector2.right, Vector3.right);
            Require(weapon.IsThrowPending, "던지기 준비");
            float delay = (float)Get(weapon, "releaseDelay");
            SpriteRenderer arc = weapon.transform.Find("SwingArc").GetComponent<SpriteRenderer>();
            Set(weapon, "throwStartedAt", Time.time - delay + 0.02f);
            Call(weapon, "LateUpdate");
            Require(arc.sprite == swing[0], "휘두르기 0번(출시 0.03초 전)");
            Require((arc.transform.position - point.transform.position).magnitude < 0.001f, "자국 중심=몸 중심");

            Set(weapon, "isThrowPending", false);
            Set(weapon, "handEmpty", true);
            for (int f = 1; f <= 4; f++)
            {
                Set(weapon, "releasedAt", Time.time - ((f - 1) * 0.035f + 0.01f));
                Call(weapon, "LateUpdate");
                Require(renderer.sprite == null && arc.sprite == swing[f], $"휘두르기 {f}번");
            }
            Set(weapon, "releasedAt", Time.time - 0.15f);
            Call(weapon, "LateUpdate");
            Require(arc.sprite == null, "휘두르기 0.14초 후 소멸");

            // 고속 공격 속도 겹침: 이전 휘두르기가 남은 상태에서 새 던지기 0번 진입 시 새 종류가 우선
            Set(weapon, "releasedKind", 0);
            Set(weapon, "throwKind", 1);
            Set(weapon, "releasedAt", Time.time - 0.05f);
            Set(weapon, "isThrowPending", true);
            Set(weapon, "releaseDelay", 0.07f);
            Set(weapon, "throwStartedAt", Time.time - 0.05f);
            Call(weapon, "LateUpdate");
            Require(arc.sprite == swing[5], "고속 공속 겹침 시 새 휘두르기 우선");

            // 차징 손 표창 밝기·번쩍임·펄스 검증
            Set(weapon, "isThrowPending", false);
            Set(weapon, "handEmpty", false);
            Set(combat, "isGenericCharging", true);
            Set(combat, "genericChargeTime", 0.1f); // c = 0.1 < 0.15
            Call(weapon, "LateUpdate");
            Require(tiers[4].spin.Contains(renderer.sprite), "차징 c<0.15 일반 회전");

            Set(combat, "genericChargeTime", 0.5f); // c = 0.5 -> row 1
            Call(weapon, "LateUpdate");
            Require(tiers[4].glow.Skip(8).Take(8).Contains(renderer.sprite), "차징 c=0.5 밝기 2단계");

            Set(combat, "genericChargeTime", 1.0f); // c = 1.0 -> 0.06초 흰 번쩍임 1.3배
            Call(weapon, "LateUpdate");
            Require(renderer.sprite == tiers[4].trail[24], "가득 찬 순간 Trail 4행 첫 장 번쩍임");
            Require(Mathf.Abs(weapon.transform.localScale.x - WeaponScale * 1.3f) < 0.002f, "번쩍임 1.3배");

            Set(weapon, "chargeFullAt", Time.time - 0.08f); // 0.06초 이후 4행
            Call(weapon, "LateUpdate");
            Require(tiers[4].glow.Skip(24).Take(8).Contains(renderer.sprite), "가득 참 펄스 4행");
            Require(Mathf.Abs(weapon.transform.localScale.x - WeaponScale) < 0.002f, "번쩍임 종료 후 0.6배 복귀");

            Set(weapon, "chargeFullAt", Time.time - 0.20f); // +0.12초 -> 3행
            Call(weapon, "LateUpdate");
            Require(tiers[4].glow.Skip(16).Take(8).Contains(renderer.sprite), "가득 참 펄스 3행");

            // 차징 취소 / 무기 교체 초기화
            Set(combat, "isGenericCharging", false);
            Call(weapon, "OnDisable");
            Require(Mathf.Abs(weapon.transform.localScale.x - WeaponScale) < 0.002f && arc.sprite == null, "차징 취소·교체 초기화");

            // 차징 프리팹 진행률 연동 검증
            var chargeInstance = (GameObject)PrefabUtility.InstantiatePrefab(chargePrefab, preview);
            AfterglowChargeEffect chargeFx = chargeInstance.GetComponent<AfterglowChargeEffect>();
            chargeFx.ApplyCharge(0f, 0f);
            Require(chargeFx.VisualRenderer.sprite == chargeFx.GatherFrames[0], "차징 프리팹 0%");
            chargeFx.ApplyCharge(0.5f, 0.016f);
            Require(chargeFx.VisualRenderer.sprite == chargeFx.GatherFrames[18], "차징 프리팹 50%");
            chargeFx.ApplyCharge(1f, 0f);
            Require(chargeFx.VisualRenderer.sprite == chargeFx.LoopFrames[0], "차징 프리팹 100% 루프 진입");
            chargeFx.ApplyCharge(1f, 1f / 36f + 0.001f);
            Require(chargeFx.VisualRenderer.sprite == chargeFx.LoopFrames[1], "차징 프리팹 100% 루프 진행");
        }

        private static void VerifyProjectile(Scene preview, ShurikenWeapon.TierFrames frames)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ProjectilePath);
            string enemyPath = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .FirstOrDefault(path =>
                {
                    if (path.IndexOf("Enem", StringComparison.OrdinalIgnoreCase) < 0) return false;
                    GameObject candidate = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    return candidate != null && candidate.GetComponentsInChildren<Collider2D>(true)
                        .Any(c => c.CompareTag("Enemy") && c.GetComponentInParent<IDamageable>(true) != null);
                });
            Require(enemyPath != null, "검증용 적 프리팹");
            var enemy = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(enemyPath), preview);
            Collider2D hitbox = enemy.GetComponentsInChildren<Collider2D>(true)
                .First(c => c.CompareTag("Enemy") && c.GetComponentInParent<IDamageable>(true) != null);

            ShurikenProjectileVisual[] shots =
            {
                Spawn(prefab, preview),
                Spawn(prefab, preview),
                Spawn(prefab, preview),
                Spawn(prefab, preview)
            };

            // 1) 꼬리 시작/반복 + 왼쪽 조준 미반전 + 정렬 순서(표창 아래)
            shots[0].Launch(frames.glow, 24, frames.trail, frames.tail, Vector2.left, 0.17f, WeaponScale);
            SpriteRenderer tail0 = Child(shots[0], "ShurikenTail");
            SpriteRenderer shuriken0 = Child(shots[0], "Shuriken");
            Require(shots[0].IsFlying && tail0.enabled && tail0.sprite == frames.tail[0], "비행 시작부터 꼬리 0번 표시");
            Require(!tail0.flipY && Mathf.Abs(Mathf.DeltaAngle(tail0.transform.eulerAngles.z, 180f)) < 0.5f, "왼쪽 조준 꼬리 미반전·180도 회전");
            Require(tail0.sortingOrder == shuriken0.sortingOrder - 1, "꼬리 정렬 순서=표창 아래");
            Require(frames.glow.Skip(24).Take(8).Contains(shuriken0.sprite), "차징 투사체 glow 4행 사용");

            // 2) Copy(도탄·분열) 시 밝은 표창 + 꼬리 계승 검증
            ShurikenProjectileVisual copied = Spawn(prefab, preview);
            copied.transform.right = Vector2.right;
            ShurikenProjectileVisual.Copy(shots[0], copied.gameObject);
            Require(copied.IsFlying && Child(copied, "ShurikenTail").enabled &&
                frames.glow.Skip(24).Take(8).Contains(Child(copied, "Shuriken").sprite), "Copy 시 꼬리·밝은 표창 계승");
            Call(copied, "ResetVisual");

            // 꼬리 반복 프레임 확인 (0.09s -> index 3)
            Set(shots[0], "stateTime", 0.091f);
            Call(shots[0], "DrawFlight");
            Require(tail0.sprite == frames.tail[3], "꼬리 반복 구간 진입(3번)");

            for (int i = 1; i < 4; i++)
                shots[i].Launch(frames.spin, 0, frames.trail, frames.tail, Vector2.right, 0.17f, WeaponScale);

            // 3) 적중 시 꼬리 마무리(9->10->11) 후 소멸 + 은하 최근 3개 유지
            Require(!shots[0].OnHit(hitbox), "탄 생존 판정 불간섭");
            Require(tail0.enabled && tail0.sprite == frames.tail[9], "적중 직후 꼬리 마무리 9번");
            Require(shuriken0.enabled && !Child(shots[0], "GalaxyVisual").enabled, "1발 흰 표창 번쩍임");
            Set(shots[0], "stateTime", 0.065f);
            Call(shots[0], "DrawGalaxy");
            Require(tail0.enabled && tail0.sprite == frames.tail[11], "꼬리 마무리 11번");
            Set(shots[0], "stateTime", 0.1f);
            Call(shots[0], "DrawGalaxy");
            Require(!tail0.enabled && !shots[0].IsFlying && Child(shots[0], "GalaxyVisual").enabled && !shuriken0.enabled, "꼬리 소멸·은하 표시");

            Require(!shots[1].OnHit(hitbox), "2발 적중");
            Set(shots[1], "stateTime", 0.1f);
            Require(!shots[2].OnHit(hitbox), "3발 적중");
            Set(shots[2], "stateTime", 0.1f);
            for (int i = 0; i < 3; i++) Call(shots[i], "LateUpdate");
            for (int i = 0; i < 3; i++)
                Require(Child(shots[i], "GalaxyVisual").enabled && !Child(shots[i], "ShurikenTail").enabled, $"최근 3개 중 {i + 1}번째 은하 표시");

            Require(!shots[3].OnHit(hitbox), "4발 적중");
            Set(shots[3], "stateTime", 0.1f);
            for (int i = 0; i < 4; i++) Call(shots[i], "LateUpdate");
            Require(!Child(shots[0], "GalaxyVisual").enabled && Child(shots[1], "GalaxyVisual").enabled &&
                Child(shots[2], "GalaxyVisual").enabled && Child(shots[3], "GalaxyVisual").enabled, "4발 적중 시 가장 오래된 은하 숨김");

            Call(shots[3], "ResetVisual");
            for (int i = 0; i < 3; i++) Call(shots[i], "LateUpdate");
            Require(Child(shots[0], "GalaxyVisual").enabled, "최신 은하 소멸 시 숨긴 은하 복귀");

            for (int i = 0; i < 3; i++) Call(shots[i], "ResetVisual");
            var active = (System.Collections.IDictionary)typeof(ShurikenProjectileVisual)
                .GetField("ActiveByTarget", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
            var hitCounts = (System.Collections.IDictionary)typeof(ShurikenProjectileVisual)
                .GetField("HitCountByTarget", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
            Require(active.Count == 0 && hitCounts.Count == 0 && !Root(shots[0]).forceRenderingOff &&
                !Child(shots[0], "ShurikenTail").enabled && !Child(shots[0], "GalaxyVisual").enabled, "풀 재사용 초기화");
        }

        private static ShurikenProjectileVisual Spawn(GameObject prefab, Scene preview) =>
            ((GameObject)PrefabUtility.InstantiatePrefab(prefab, preview)).GetComponent<ShurikenProjectileVisual>();

        private static SpriteRenderer Root(Component visual) => visual.GetComponent<SpriteRenderer>();

        private static SpriteRenderer Child(Component visual, string name) =>
            visual.transform.Find(name).GetComponent<SpriteRenderer>();

        private static FieldInfo Field(object target, string name)
        {
            for (Type type = target.GetType(); type != null; type = type.BaseType)
            {
                FieldInfo field = type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (field != null) return field;
            }
            throw new MissingFieldException(target.GetType().Name, name);
        }

        private static object Get(object target, string name) => Field(target, name).GetValue(target);

        private static void Set(object target, string name, object value) => Field(target, name).SetValue(target, value);

        private static void Call(object target, string name) =>
            target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);

        private static void Require(bool condition, string label)
        {
            if (!condition) throw new InvalidOperationException("잔향 표창 검증 실패: " + label);
        }
    }
}
