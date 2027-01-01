using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Nytherion.Core.Enums;
using Nytherion.Core.Interfaces;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.GamePlay.Combat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Nytherion.Editor
{
    /// <summary>잔향을 던지는 표창으로 바꾸는 그림·프리팹·데이터 연결과 검증을 수행합니다.</summary>
    [InitializeOnLoad]
    public static class AfterglowShurikenSetup
    {
        private const string Output = "output/afterglow-shuriken";
        private const string SpriteFolder = "Assets/Nytherion/Art/Combat/Weapons/Sprites/Afterglow/";
        private const string IconFolder = "Assets/Nytherion/Art/Combat/Weapons/Icons/Afterglow/";
        private const string TemplatePath = "Assets/Prefabs/Gameplay/Combat/Weapons/Templates/RangedWeapon_Template.prefab";
        private const string WeaponPath = "Assets/Prefabs/Gameplay/Combat/Weapons/Generated/Afterglow.prefab";
        private const string ProjectilePath = "Assets/Prefabs/Gameplay/Combat/Proj/AfterglowProj.prefab";
        private const string DataPath = "Assets/Nytherion/Data/ScriptableObjects/Weapons/Afterglow.asset";
        private const float WeaponScale = 0.6f;

        static AfterglowShurikenSetup() => EditorApplication.update += ProcessRequest;

        private static void ProcessRequest()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists(Output + "/setup.request")) return;
            File.Delete(Output + "/setup.request");
            try { Apply(); }
            catch (Exception error)
            {
                File.WriteAllText(Output + "/verification.txt", "FAIL " + error);
                Debug.LogException(error);
            }
        }

        [MenuItem("Tools/Nytherion/Afterglow/표창 적용 및 검증")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");
            Directory.CreateDirectory(Output);

            var tiers = new ShurikenWeapon.TierFrames[5];
            for (int i = 0; i < tiers.Length; i++)
            {
                string tier = ((Rarity)i).ToString();
                tiers[i] = new ShurikenWeapon.TierFrames
                {
                    spin = Slice(SpriteFolder + "Shuriken_" + tier + "_Spin.png", 64, 8),
                    trail = Slice(SpriteFolder + "Shuriken_" + tier + "_Trail.png", 64, 32)
                };
            }
            Sprite[] swing = Slice(SpriteFolder + "Shuriken_SwingArc.png", 96, 6);

            WeaponData data = AssetDatabase.LoadAssetAtPath<WeaponData>(DataPath);
            Require(data != null, "잔향 데이터");
            ShurikenWeapon weapon = BuildWeapon(tiers, swing, data.tierVisuals[0].weaponSprite);
            AddProjectileVisual();

            // 피해·사거리·재사용 시간·탄속은 바꾸지 않습니다.
            Undo.RecordObject(data, "잔향 표창 적용");
            data.weaponPrefab = weapon;
            data.visualScale = WeaponScale;
            data.visualPositionOffset = Vector3.zero;
            data.firePointOffset = Vector3.zero;
            data.useStaffRecoil = false;
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssetIfDirty(data);

            Verify(tiers, swing);
            Debug.Log("[AfterglowShurikenSetup] 잔향 표창 적용 및 검증 완료");
        }

        private static Sprite[] Slice(string path, int cell, int count)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            Texture2D sheet = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            Require(sheet != null, path);
            WeaponFireEffectAssets.SliceGrid(sheet, new Vector2Int(cell, cell), 32f);
            // 이름 정렬에 기대지 않고 위에서 아래, 왼쪽에서 오른쪽 순서로 정렬합니다.
            Sprite[] frames = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>()
                .OrderByDescending(sprite => sprite.rect.y).ThenBy(sprite => sprite.rect.x).ToArray();
            Require(frames.Length == count, path + " 프레임 " + count + "개");
            return frames;
        }

        private static ShurikenWeapon BuildWeapon(ShurikenWeapon.TierFrames[] tiers, Sprite[] swing, Sprite sprite)
        {
            // 공용 템플릿은 다른 무기도 쓰므로 복사본만 고칩니다.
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
                    UnityEngine.Object.DestroyImmediate(generic);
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
                    SetSprites(list.GetArrayElementAtIndex(i).FindPropertyRelative("spin"), tiers[i].spin);
                    SetSprites(list.GetArrayElementAtIndex(i).FindPropertyRelative("trail"), tiers[i].trail);
                }
                SetSprites(serialized.FindProperty("swingFrames"), swing);
                serialized.FindProperty("swingRenderer").objectReferenceValue = swingRenderer;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, WeaponPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            return AssetDatabase.LoadAssetAtPath<GameObject>(WeaponPath).GetComponent<ShurikenWeapon>();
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

        private static void Verify(ShurikenWeapon.TierFrames[] tiers, Sprite[] swing)
        {
            var report = new List<string>();
            WeaponData data = AssetDatabase.LoadAssetAtPath<WeaponData>(DataPath);
            Require(data.weaponPrefab is ShurikenWeapon, "무기 프리팹 연결");
            Require(Mathf.Approximately(data.damage, 12f) && Mathf.Approximately(data.range, 5f) &&
                Mathf.Approximately(data.cooldown, 0.65f) && Mathf.Approximately(data.projectileSpeed, 10f), "전투 수치 유지");
            Require(data.tierVisuals.Length == 5 && data.tierVisuals.All(v => v.weaponSprite != null && v.icon != null), "등급 그림 5종");
            for (int i = 0; i < 5; i++)
            {
                string tier = ((Rarity)i).ToString();
                Require(AssetDatabase.GetAssetPath(data.tierVisuals[i].weaponSprite) == SpriteFolder + "Afterglow_" + tier + ".png" &&
                    AssetDatabase.GetAssetPath(data.tierVisuals[i].icon) == IconFolder + "Afterglow_" + tier + "_Icon.png", tier + " 그림 경로");
            }
            GameObject template = AssetDatabase.LoadAssetAtPath<GameObject>(TemplatePath);
            Require(template.GetComponent<GenericRangedWeapon>() != null && template.transform.Find("SwingArc") == null, "공용 템플릿 보존");
            report.Add("PASS 등급 그림·아이콘 5종 / 회전 40장·잔상 160장·자국 6장 / 전투 수치·공용 템플릿 유지");

            Scene preview = EditorSceneManager.NewPreviewScene();
            WeaponData legendary = UnityEngine.Object.Instantiate(data);
            try
            {
                VerifyWeapon(preview, legendary, tiers, swing);
                report.Add("PASS 대기 자세 / 젖히기·뿌리기 / 빈손 / 새 표창 꺼내기");
                VerifyProjectile(preview, tiers[4]);
                report.Add("PASS 비행 중 표창 표시 / 적중 후 은하 / 최근 3개 개별 표시·4번째 오래된 것 숨김·복귀·크기 1배 / 풀 재사용 초기화");
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(preview);
                UnityEngine.Object.DestroyImmediate(legendary);
            }
            File.WriteAllLines(Output + "/verification.txt", report);
        }

        private static void VerifyWeapon(Scene preview, WeaponData data, ShurikenWeapon.TierFrames[] tiers, Sprite[] swing)
        {
            var point = new GameObject("WeaponPoint");
            SceneManager.MoveGameObjectToScene(point, preview);
            var weapon = (ShurikenWeapon)PrefabUtility.InstantiatePrefab(data.weaponPrefab, preview);
            weapon.transform.SetParent(point.transform, false);
            SpriteRenderer renderer = weapon.GetComponent<SpriteRenderer>();
            Set(weapon, "weaponRenderer", renderer);
            weapon.weaponData = data;
            Set(weapon, "lastAttackTime", -100f);
            Call(weapon, "ResetPose");
            Set(weapon, "releasedAt", Time.time - 10f);
            Call(weapon, "LateUpdate");
            Require(renderer.sprite == tiers[(int)data.rarity].spin[0], "대기 그림");
            Require(((Vector2)weapon.transform.localPosition - new Vector2(0.17f, -0.13f)).magnitude < 0.01f, "대기 손 위치");

            weapon.Attack(Vector2.right, Vector3.right);
            Require(weapon.IsThrowPending, "던지기 준비");
            float delay = (float)Get(weapon, "releaseDelay");
            Require(delay > 0.09f && delay <= 0.1001f, "던지기 지연 0.1초");
            Set(weapon, "throwStartedAt", Time.time - delay * 0.55f);
            Call(weapon, "LateUpdate");
            Require(weapon.transform.localPosition.x < -0.3f, "뒤로 젖힘");
            Set(weapon, "throwStartedAt", Time.time - delay * 0.99f);
            Call(weapon, "LateUpdate");
            Require(weapon.transform.localPosition.x > 0.38f, "앞으로 뿌림");
            SpriteRenderer arc = weapon.transform.Find("SwingArc").GetComponent<SpriteRenderer>();
            Require(arc.sprite == swing[0], "휘두르는 자국");
            Require((arc.transform.position - point.transform.position).magnitude < 0.001f, "자국 중심");

            Set(weapon, "isThrowPending", false);
            Set(weapon, "handEmpty", true);
            Set(weapon, "releasedAt", Time.time - 0.05f);
            Call(weapon, "LateUpdate");
            Require(renderer.sprite == null && arc.sprite == swing[2], "던진 뒤 빈손");
            Set(weapon, "releasedAt", Time.time - 0.25f);
            Call(weapon, "LateUpdate");
            Require(renderer.sprite != null && !weapon.IsHandEmpty, "새 표창");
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
            foreach (ShurikenProjectileVisual visual in shots)
            {
                visual.Launch(frames.spin, frames.trail, Vector2.right, 0.17f, WeaponScale);
                Require(visual.IsFlying && Root(visual).forceRenderingOff && Child(visual, "Shuriken").enabled, "비행 중 표창");
            }

            // 1~3발 적중: 매 적중마다 흰 표창 번쩍임, 이후 최근 3개 모두 각자 위치에 1배 크기로 표시
            Require(!shots[0].OnHit(hitbox), "탄 생존 판정 불간섭");
            Require(Child(shots[0], "Shuriken").enabled && !Child(shots[0], "GalaxyVisual").enabled, "1발 흰 표창 번쩍임");
            Set(shots[0], "stateTime", 0.1f);
            Call(shots[0], "LateUpdate");
            Require(!shots[0].IsFlying && Root(shots[0]).forceRenderingOff && Child(shots[0], "GalaxyVisual").enabled &&
                !Child(shots[0], "Shuriken").enabled, "1발 적중 후 은하");

            Require(!shots[1].OnHit(hitbox), "2발 탄 생존 판정 불간섭");
            Require(Child(shots[1], "Shuriken").enabled && !Child(shots[1], "GalaxyVisual").enabled, "2발 흰 표창 번쩍임");
            Set(shots[1], "stateTime", 0.1f);
            Require(!shots[2].OnHit(hitbox), "3발 탄 생존 판정 불간섭");
            Require(Child(shots[2], "Shuriken").enabled && !Child(shots[2], "GalaxyVisual").enabled, "3발 흰 표창 번쩍임");
            Set(shots[2], "stateTime", 0.1f);

            for (int i = 0; i < 3; i++) Call(shots[i], "LateUpdate");
            for (int i = 0; i < 3; i++)
            {
                SpriteRenderer gv = Child(shots[i], "GalaxyVisual");
                Require(gv.enabled && Root(shots[i]).forceRenderingOff, $"최근 3개 중 {i + 1}번째 은하 표시");
                Require(gv.transform.localScale == Vector3.one && shots[i].transform.localScale == Vector3.one, $"은하 {i + 1} 크기 1배 유지");
                float offsetDist = Vector2.Distance(gv.transform.position, shots[i].transform.position);
                Require(offsetDist <= 0.125f, $"은하 {i + 1} 오프셋 범위(0.12 이내)");
                Require(shots[i].transform.position == Vector3.zero, $"탄 {i + 1} 본체 위치 불변");
            }
            Require(Vector2.Distance(Child(shots[0], "GalaxyVisual").transform.position, Child(shots[1], "GalaxyVisual").transform.position) > 0.01f &&
                Vector2.Distance(Child(shots[1], "GalaxyVisual").transform.position, Child(shots[2], "GalaxyVisual").transform.position) > 0.01f,
                "겹친 은하 위치 어긋남");
            Require(Mathf.Abs(Mathf.DeltaAngle(Child(shots[0], "GalaxyVisual").transform.eulerAngles.z, Child(shots[1], "GalaxyVisual").transform.eulerAngles.z)) > 1f,
                "겹친 은하 회전 각도 차이");
            Require(Child(shots[0], "GalaxyVisual").sortingOrder < Child(shots[1], "GalaxyVisual").sortingOrder &&
                Child(shots[1], "GalaxyVisual").sortingOrder < Child(shots[2], "GalaxyVisual").sortingOrder,
                "최신 은하가 위에 그려짐");

            // 4발 적중: 가장 오래된 1발만 숨기고 2·3·4발 표시
            Require(!shots[3].OnHit(hitbox), "4발 탄 생존 판정 불간섭");
            Require(Child(shots[3], "Shuriken").enabled, "4발 흰 표창 번쩍임");
            Set(shots[3], "stateTime", 0.1f);
            for (int i = 0; i < 4; i++) Call(shots[i], "LateUpdate");
            Require(Root(shots[0]).forceRenderingOff && !Child(shots[0], "GalaxyVisual").enabled && !Child(shots[0], "Shuriken").enabled,
                "4발째 적중 시 가장 오래된 은하 숨김");
            for (int i = 1; i < 4; i++)
            {
                SpriteRenderer gv = Child(shots[i], "GalaxyVisual");
                Require(gv.enabled && gv.transform.localScale == Vector3.one, $"4발째 적중 시 최근 은하 {i + 1} 표시 및 크기 1배");
            }
            Require(Child(shots[1], "GalaxyVisual").sortingOrder < Child(shots[2], "GalaxyVisual").sortingOrder &&
                Child(shots[2], "GalaxyVisual").sortingOrder < Child(shots[3], "GalaxyVisual").sortingOrder,
                "4발째 적중 시 최신 은하 정렬 순서");

            // 최신 은하가 사라지면 숨겨진 1발 복귀
            Call(shots[3], "ResetVisual");
            for (int i = 0; i < 3; i++) Call(shots[i], "LateUpdate");
            Require(Child(shots[0], "GalaxyVisual").enabled && Child(shots[1], "GalaxyVisual").enabled && Child(shots[2], "GalaxyVisual").enabled,
                "최신 은하 소멸 시 숨긴 은하 복귀");

            for (int i = 0; i < 3; i++) Call(shots[i], "ResetVisual");
            var active = (System.Collections.IDictionary)typeof(ShurikenProjectileVisual)
                .GetField("ActiveByTarget", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
            var hitCounts = (System.Collections.IDictionary)typeof(ShurikenProjectileVisual)
                .GetField("HitCountByTarget", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
            Require(active.Count == 0 && hitCounts.Count == 0 && !Root(shots[0]).forceRenderingOff &&
                !Child(shots[0], "GalaxyVisual").enabled && Child(shots[0], "GalaxyVisual").transform.localPosition == Vector3.zero,
                "풀 재사용 초기화");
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
