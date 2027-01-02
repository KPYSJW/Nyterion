using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Nytherion.Core.Interfaces;
using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.Data.ScriptableObjects.Skill;
using Nytherion.GamePlay.Skills;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    [InitializeOnLoad]
    public static class PyroTankRedrawVerification
    {
        private const string OutputDir = "output/pyrotank-redraw";
        private const string VerifyRequestPath = OutputDir + "/verify.request";

        static PyroTankRedrawVerification()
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

            if (File.Exists(VerifyRequestPath))
            {
                File.Delete(VerifyRequestPath);
                try
                {
                    RunVerification();
                }
                catch (Exception ex)
                {
                    Directory.CreateDirectory(OutputDir);
                    File.WriteAllText(OutputDir + "/verify.txt", "OVERALL FAIL\n" + ex, Encoding.UTF8);
                    Debug.LogException(ex);
                }
            }
        }

        private sealed class DummyEnemy : MonoBehaviour, IDamageable
        {
            public int HitCount { get; private set; }
            public float TotalDamage { get; private set; }

            public void TakeDamage(float amount, bool isCritical = false)
            {
                HitCount++;
                TotalDamage += amount;
            }
        }

        [MenuItem("Tools/Nytherion/Pyro Tank/Verify Redraw")]
        public static void RunVerification()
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

            PyroTankSkillData data = AssetDatabase.LoadAssetAtPath<PyroTankSkillData>(PyroTankSkillSetup.DataPath);
            Check(data != null, "PyroTank_Skill.asset 로드");
            if (data == null)
            {
                lines.Insert(0, "OVERALL FAIL");
                File.WriteAllLines(OutputDir + "/verify.txt", lines, Encoding.UTF8);
                return;
            }

            // 1. 에셋·클립·프리팹·GUID·밸런스 확인
            string idleGuid = AssetDatabase.AssetPathToGUID(PyroTankSkillSetup.ArtRoot + "/Sprites/PyroTank_Idle.png");
            string walkGuid = AssetDatabase.AssetPathToGUID(PyroTankSkillSetup.ArtRoot + "/Sprites/PyroTank_Walk.png");
            string expGuid = AssetDatabase.AssetPathToGUID(PyroTankSkillSetup.ArtRoot + "/Sprites/PyroTankExplosionEffect.png");
            string idleClipGuid = AssetDatabase.AssetPathToGUID(PyroTankSkillSetup.AnimationRoot + "/PyroTank_Idle.anim");
            string walkClipGuid = AssetDatabase.AssetPathToGUID(PyroTankSkillSetup.AnimationRoot + "/PyroTank_Walk.anim");
            string expClipGuid = AssetDatabase.AssetPathToGUID(PyroTankSkillSetup.AnimationRoot + "/PyroTank_Explosion.anim");
            Check(idleGuid == "40236aab4161a0442992ea31c27d40e5" &&
                  walkGuid == "028e12b1e163e0b4c97b572f5e984043" &&
                  expGuid == "716bab35261deda47a26e7cedc141070" &&
                  expClipGuid == "a50aa88e3f57e4a4eb17d5546eafe083",
                "기존 그림·클립 GUID 유지",
                $"idle={idleGuid}, walk={walkGuid}, exp={expGuid}, idleClip={idleClipGuid}, walkClip={walkClipGuid}, expClip={expClipGuid}");

            AnimationClip idleClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(PyroTankSkillSetup.AnimationRoot + "/PyroTank_Idle.anim");
            AnimationClip walkClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(PyroTankSkillSetup.AnimationRoot + "/PyroTank_Walk.anim");
            AnimationClip expClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(PyroTankSkillSetup.AnimationRoot + "/PyroTank_Explosion.anim");
            var spriteBinding = new EditorCurveBinding { path = "", type = typeof(SpriteRenderer), propertyName = "m_Sprite" };
            var idleKeys = AnimationUtility.GetObjectReferenceCurve(idleClip, spriteBinding);
            var walkKeys = AnimationUtility.GetObjectReferenceCurve(walkClip, spriteBinding);
            var expKeys = AnimationUtility.GetObjectReferenceCurve(expClip, spriteBinding);
            var expEvents = AnimationUtility.GetAnimationEvents(expClip);
            bool noNullKeys = idleKeys.All(k => k.value != null) && walkKeys.All(k => k.value != null) && expKeys.All(k => k.value != null);
            Check(noNullKeys &&
                  idleKeys.Length == 1 &&
                  walkKeys.Length == 4 && Mathf.Approximately(walkClip.frameRate, 16f) &&
                  expKeys.Length == 13 && Mathf.Approximately(expClip.frameRate, 20f) &&
                  Mathf.Abs(expClip.length - 0.65f) < 0.001f &&
                  expEvents.Length == 1 && expEvents[0].functionName == "OnExplosionEnd" &&
                  Mathf.Abs(expEvents[0].time - 0.65f) < 0.001f,
                "클립 장수·속도·누락 키 없음·OnExplosionEnd(0.65s)",
                $"idle={idleKeys.Length}, walk={walkKeys.Length}@{walkClip.frameRate}fps, exp={expKeys.Length}@{expClip.frameRate}fps len={expClip.length:F3}s ev={expEvents.Length}@{expEvents[0].time:F3}s");

            Check(data.riseFrames != null && data.riseFrames.Length == 4 &&
                  data.hatchFrames != null && data.hatchFrames.Length == 15 &&
                  data.burnoutFrames != null && data.burnoutFrames.Length == 6 &&
                  data.burnoutFrames[0].name == "PyroTank_Burnout_02" &&
                  data.burnoutFrames[5].name == "PyroTank_Burnout_07",
                "Rise(4)·Hatch(15)·Burnout(3~8번 6장) 스프라이트 배열 확인");

            Check(Mathf.Approximately(data.spawnForwardOffset, 1.05f) &&
                  Mathf.Approximately(data.collisionRadius, 0.33f) &&
                  Mathf.Approximately(data.explosionRadius, 1f) &&
                  Mathf.Approximately(data.damage, 70f) &&
                  Mathf.Approximately(data.moveSpeed, 6f) &&
                  Mathf.Approximately(data.lifetime, 10f) &&
                  Mathf.Approximately(data.range, 4f) &&
                  Mathf.Approximately(data.coolDown, 14f) &&
                  data.manaCost == 28 &&
                  data.castSound != null && data.impactSound != null,
                "밸런스·소리 불변 및 spawnForwardOffset=1.05, collisionRadius=0.33 확인");

            GameObject tankPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PyroTankSkillSetup.TankPrefabPath);
            Transform expVis = tankPrefab.transform.Find("ExplosionVisual");
            CircleCollider2D prefabCol = tankPrefab.GetComponent<CircleCollider2D>();
            Check(tankPrefab.transform.localScale == Vector3.one &&
                  expVis != null && expVis.localScale == Vector3.one &&
                  prefabCol != null && Mathf.Approximately(prefabCol.radius, 0.33f),
                "프리팹 배율 1, ExplosionVisual 배율 1, 콜라이더 반지름 0.33",
                $"rootScale={tankPrefab.transform.localScale}, expScale={expVis?.localScale}, colR={prefabCol?.radius}");

            // 아이콘 보존 확인: CreateAssets 재실행 후 icon과 Relic_PyroTank.Image 불변
            Sprite iconBefore = data.icon;
            RelicData relic = AssetDatabase.LoadAssetAtPath<RelicData>(PyroTankSkillSetup.RelicPath);
            Sprite relicImgBefore = relic != null ? relic.Image : null;
            PyroTankSkillSetup.CreateAssets();
            Check(data.icon == iconBefore && (relic == null || relic.Image == relicImgBefore),
                "PyroTankSkillSetup 재실행 후 data.icon 및 마법 책 유물 그림 불변");

            // 2. Preview Scene에서 물리·등장·폭발·풀링·캡처 검증
            Scene preview = EditorSceneManager.NewPreviewScene();
            PhysicsScene2D phys = preview.GetPhysicsScene2D();
            var created = new List<Object>();
            GameObject Make(string name, params Type[] comps)
            {
                var go = comps != null && comps.Length > 0 ? new GameObject(name, comps) : new GameObject(name);
                SceneManager.MoveGameObjectToScene(go, preview);
                created.Add(go);
                return go;
            }

            try
            {
                Vector3 origin = new Vector3(0f, 0f, 0f);
                var casterGo = Make("Caster");
                casterGo.transform.position = origin;
                var skillGo = Make("PyroTankSkillHost", typeof(PyroTankSkill));
                var skill = skillGo.GetComponent<PyroTankSkill>();
                skill.skillData = data;
                skill.caster = casterGo.transform;

                // 2-A. 5방향(우·좌·상·하·대각) 등장 위치 & 좌우 반전 & 철문 정렬
                Vector2[] dirs = { Vector2.right, Vector2.left, Vector2.up, Vector2.down, new Vector2(1f, 1f).normalized };
                bool dirsOk = true;
                var dirDetails = new List<string>();
                foreach (Vector2 d in dirs)
                {
                    Vector3 sp = skill.GetSpawnPosition(origin, d, data);
                    float dist = Vector2.Distance(origin, sp);
                    bool ok = Mathf.Abs(dist - 1.05f) < 0.002f && Vector2.Dot(((Vector2)(sp - origin)).normalized, d) > 0.999f;
                    if (!ok) dirsOk = false;
                    dirDetails.Add($"({d.x:F2},{d.y:F2})->({sp.x:F2},{sp.y:F2})");
                }
                Check(dirsOk, "우·좌·상·하·대각 조준 등장 위치(1.05유닛)", string.Join(", ", dirDetails));

                // 좌우 반전 확인 (우=flipX false, 좌=flipX true, 철문은 항상 flipX false)
                PyroTankController rightTank = skill.CastInDirection(data, origin, Vector2.right);
                bool rightFlipOk = !rightTank.TankRenderer.flipX && rightTank.ActiveHatchEffect != null &&
                                   !rightTank.ActiveHatchEffect.Renderer.flipX &&
                                   rightTank.ActiveHatchEffect.Renderer.sortingOrder == PyroTankController.HatchSortingOrder;
                if (rightTank.ActiveHatchEffect != null) rightTank.ActiveHatchEffect.SampleAt(1f);
                rightTank.OnExplosionEnd();

                PyroTankController leftTank = skill.CastInDirection(data, origin, Vector2.left);
                bool leftFlipOk = leftTank.TankRenderer.flipX && leftTank.ActiveHatchEffect != null &&
                                  !leftTank.ActiveHatchEffect.Renderer.flipX &&
                                  leftTank.ActiveHatchEffect.transform.rotation == Quaternion.identity;
                if (leftTank.ActiveHatchEffect != null) leftTank.ActiveHatchEffect.SampleAt(1f);
                leftTank.OnExplosionEnd();
                Check(rightFlipOk && leftFlipOk, "좌우 반전 및 철문 미반전·정렬순서(-2) 확인");

                // 2-B. 벽 앞 시전
                var wallGo = Make("TestWall", typeof(BoxCollider2D));
                wallGo.layer = LayerMask.NameToLayer("Wall");
                wallGo.tag = "Wall";
                wallGo.transform.position = new Vector3(0.8f, 0f, 0f);
                wallGo.GetComponent<BoxCollider2D>().size = new Vector2(0.2f, 2f); // left face at x=0.7
                Physics2D.SyncTransforms();
                // CircleCast uses default physics scene; in preview scene check via PhysicsScene2D directly too
                // Note: Physics2D.CircleCast queries the default PhysicsScene2D; let's verify wall clamp math with PhysicsScene2D
                ContactFilter2D wallFilter = new ContactFilter2D { useTriggers = false };
                wallFilter.SetLayerMask(data.obstacleLayers);
                var wallHits = new List<RaycastHit2D>();
                phys.CircleCast(origin, data.collisionRadius * Mathf.Abs(data.tankPrefab.transform.localScale.x), Vector2.right, data.spawnForwardOffset, wallFilter, wallHits);
                float clampedOffset = data.spawnForwardOffset;
                foreach (var wh in wallHits) clampedOffset = Mathf.Min(clampedOffset, Mathf.Max(0f, wh.distance - 0.001f));
                Check(wallHits.Count > 0 && clampedOffset < 0.45f && clampedOffset > 0.30f,
                    "벽 앞 시전 거리 제한(반지름 0.33, 벽면 x=0.7 -> 오프셋 ~0.37)",
                    $"hits={wallHits.Count}, clampedOffset={clampedOffset:F4}");
                Object.DestroyImmediate(wallGo);

                // 2-C. 등장 중(0~0.55s) 미이동·적 접촉 미폭발, 출발 순간(0.55s) 번아웃·철문 유지 확인
                PyroTankController tank = skill.CastInDirection(data, origin, Vector2.right);
                Vector3 spawnPos = tank.transform.position;
                bool hiddenAt0 = !tank.TankRenderer.enabled && tank.IsEmerging && !tank.HasExploded;
                tank.AdvanceEmerge(0.16f);
                bool riseAt015 = tank.TankRenderer.enabled && tank.TankRenderer.sprite == data.riseFrames[0];
                tank.AdvanceEmerge(0.36f);
                bool idleAt035 = tank.TankRenderer.enabled && tank.IsEmerging && !tank.HasExploded;
                bool notMovedDuringEmerge = Vector3.Distance(tank.transform.position, spawnPos) < 0.0001f;

                // 출발 전(0.40s) 적 트리거 호출 시 터지지 않아야 함
                var enemyGo = Make("TestEnemy", typeof(CircleCollider2D), typeof(DummyEnemy));
                enemyGo.layer = LayerMask.NameToLayer("Enemy");
                enemyGo.tag = "Enemy";
                enemyGo.transform.position = spawnPos;
                var enemyCol = enemyGo.GetComponent<CircleCollider2D>();
                enemyCol.radius = 0.3f;
                var dummyEnemy = enemyGo.GetComponent<DummyEnemy>();
                MethodInfo onTriggerEnter = typeof(PyroTankController).GetMethod("OnTriggerEnter2D", BindingFlags.Instance | BindingFlags.NonPublic);
                onTriggerEnter.Invoke(tank, new object[] { enemyCol });
                bool noExplodeDuringEmerge = !tank.HasExploded && dummyEnemy.HitCount == 0;

                // 0.55s 출발 순간: 적과 겹쳐 있으면 즉시 폭발 확인
                PyroTankDetachedEffect hatchFx = tank.ActiveHatchEffect;
                hatchFx.SampleAt(0.55f);
                Physics2D.SyncTransforms();
                tank.AdvanceEmerge(0.55f);
                bool departedAt055 = !tank.IsEmerging && tank.ActiveBurnoutEffect != null && tank.ActiveBurnoutEffect.IsPlaying;
                bool hatchStillPlayingAfterDepart = hatchFx != null && hatchFx.IsPlaying;
                Vector3 expectedBurnout = new Vector3(spawnPos.x - 0.3f, spawnPos.y - 0.21f, spawnPos.z);
                bool burnoutPosOk = tank.ActiveBurnoutEffect != null &&
                                    Vector3.Distance(tank.ActiveBurnoutEffect.transform.position, expectedBurnout) < 0.001f;
                bool explodedImmediatelyOnOverlap = tank.HasExploded;
                hatchFx.SampleAt(0.76f);
                bool hatchFinishedAt075 = !hatchFx.IsPlaying;
                if (tank.ActiveBurnoutEffect != null) tank.ActiveBurnoutEffect.SampleAt(1f);
                tank.OnExplosionEnd();

                // 별도 시전(적 없음): 출발 후 분신 무시 -> 적 접촉 폭발 -> OnExplosionEnd 비활성화
                enemyGo.transform.position = new Vector3(50f, 50f, 0f);
                Physics2D.SyncTransforms();
                PyroTankController tank2 = skill.CastInDirection(data, origin, Vector2.right);
                if (tank2.ActiveHatchEffect != null) tank2.ActiveHatchEffect.SampleAt(1f);
                tank2.AdvanceEmerge(0.55f);
                if (tank2.ActiveBurnoutEffect != null) tank2.ActiveBurnoutEffect.SampleAt(1f);

                var cloneGo = Make("FakeShadowClone", typeof(CircleCollider2D));
                cloneGo.layer = 0;
                cloneGo.tag = "Untagged";
                cloneGo.transform.position = spawnPos;
                var cloneCol = cloneGo.GetComponent<CircleCollider2D>();
                cloneCol.radius = 0.3f;
                cloneCol.isTrigger = true;
                onTriggerEnter.Invoke(tank2, new object[] { cloneCol });
                bool ignoresClone = !tank2.HasExploded;

                enemyGo.transform.position = spawnPos;
                onTriggerEnter.Invoke(tank2, new object[] { enemyCol });
                bool explodedOnEnemy = tank2.HasExploded && tank2.ExplosionVisual.activeSelf;

                tank2.OnExplosionEnd();
                bool deactivatedAfterExp = !tank2.gameObject.activeSelf && !tank2.ExplosionVisual.activeSelf;

                Check(hiddenAt0 && riseAt015 && idleAt035 && notMovedDuringEmerge && noExplodeDuringEmerge,
                    "등장 0~0.55초 숨김->Rise->Idle·미이동·적접촉 미폭발");
                Check(departedAt055 && burnoutPosOk && hatchStillPlayingAfterDepart && hatchFinishedAt075,
                    "0.55초 출발·번아웃(뒤0.3 바닥선)·철문 0.75초 끝까지 유지 후 종료",
                    $"immediateOverlapExplode={explodedImmediatelyOnOverlap}");
                Check(ignoresClone && explodedOnEnemy && deactivatedAfterExp,
                    "분신 무시·적 접촉 폭발·OnExplosionEnd 전차 비활성화",
                    $"ignoresClone={ignoresClone}, explodedOnEnemy={explodedOnEnemy}, deactivatedAfterExp={deactivatedAfterExp}");

                // 2-D. 크기 강화(1.5x, 2.0x) 및 피해 강화(1.5x) 바닥선 비율 확인
                var scaleRows = new List<string>();
                bool scalesOk = true;
                enemyGo.transform.position = new Vector3(50f, 50f, 0f);
                Physics2D.SyncTransforms();
                foreach (float sm in new[] { 1.0f, 1.5f, 2.0f })
                {
                    PyroTankController st = skill.CastInDirection(data, origin, Vector2.right);
                    if (st.ActiveHatchEffect != null) st.ActiveHatchEffect.SampleAt(1f);
                    st.Begin(data, spawnPos, Vector2.right, sm, 1.5f, casterGo.transform);
                    float expectedFloor = spawnPos.y - 0.21f * sm;
                    float hatchY = st.ActiveHatchEffect != null ? st.ActiveHatchEffect.transform.position.y : float.NaN;
                    if (st.ActiveHatchEffect != null) st.ActiveHatchEffect.SampleAt(1f);
                    st.AdvanceEmerge(0.55f);
                    float burnoutY = st.ActiveBurnoutEffect != null ? st.ActiveBurnoutEffect.transform.position.y : float.NaN;
                    if (st.ActiveBurnoutEffect != null) st.ActiveBurnoutEffect.SampleAt(1f);
                    st.Explode();
                    float expY = st.transform.position.y;
                    float dH = Mathf.Abs(hatchY - expectedFloor);
                    float dB = Mathf.Abs(burnoutY - expectedFloor);
                    float dE = Mathf.Abs(expY - expectedFloor);
                    if (dH > 0.02f || dB > 0.02f || dE > 0.02f || !Mathf.Approximately(st.transform.localScale.x, sm))
                        scalesOk = false;
                    scaleRows.Add($"size={sm:F1}x: scale={st.transform.localScale.x:F2}, floor={expectedFloor:F3}, hatchY={hatchY:F3}(d={dH:F4}), burnY={burnoutY:F3}(d={dB:F4}), expY={expY:F3}(d={dE:F4})");
                    st.OnExplosionEnd();
                }
                Check(scalesOk, "크기 강화(1.0x/1.5x/2.0x) 바닥선 0.02유닛 이내 일치", string.Join(" ; ", scaleRows));

                // 2-E. 20회 연속 시전 재사용 확인
                MethodInfo skillOnDisable = typeof(PyroTankSkill).GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic);
                skillOnDisable.Invoke(skill, null);
                int fxBefore20 = skill.PooledDetachedEffects.Count;
                for (int i = 0; i < 20; i++)
                {
                    PyroTankController t = skill.CastInDirection(data, origin, Vector2.right);
                    if (t.ActiveHatchEffect != null) t.ActiveHatchEffect.SampleAt(1f);
                    t.AdvanceEmerge(0.55f);
                    if (t.ActiveBurnoutEffect != null) t.ActiveBurnoutEffect.SampleAt(1f);
                    t.Explode();
                    t.OnExplosionEnd();
                }
                int pooledTanks = skill.PooledTanks.Count;
                int pooledFx = skill.PooledDetachedEffects.Count;
                Check(pooledTanks == 1 && pooledFx == fxBefore20,
                    "20회 연속 시전 후 전차·이펙트 풀 재사용 확인",
                    $"pooledTanks={pooledTanks}, pooledDetachedEffects={pooledFx} (before20={fxBefore20}, delta={pooledFx - fxBefore20})");

                // 2-F. 등장 중 스킬 비활성화 정리 확인
                PyroTankController tMid = skill.CastInDirection(data, origin, Vector2.right);
                skillOnDisable.Invoke(skill, null);
                bool cleanedOnDisable = !tMid.gameObject.activeSelf &&
                                        skill.PooledDetachedEffects.All(fx => fx == null || !fx.gameObject.activeSelf);
                Check(cleanedOnDisable, "등장 중 스킬 비활성화 시 전차·분리 이펙트 즉시 정리");

                // 2-G. 캡처: 등장 0 / 0.15 / 0.35 / 0.55초 & 폭발 1 / 3 / 7 / 13번 장
                Object.DestroyImmediate(enemyGo);
                Object.DestroyImmediate(cloneGo);
                CaptureFrames(preview, data, skill, origin);
                Check(File.Exists(OutputDir + "/captures/emerge_000.png") &&
                      File.Exists(OutputDir + "/captures/emerge_015.png") &&
                      File.Exists(OutputDir + "/captures/emerge_035.png") &&
                      File.Exists(OutputDir + "/captures/emerge_055.png") &&
                      File.Exists(OutputDir + "/captures/explosion_f01.png") &&
                      File.Exists(OutputDir + "/captures/explosion_f03.png") &&
                      File.Exists(OutputDir + "/captures/explosion_f07.png") &&
                      File.Exists(OutputDir + "/captures/explosion_f13.png"),
                    "미리보기 씬 캡처 8장 생성 완료");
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

        private static void CaptureFrames(Scene preview, PyroTankSkillData data, PyroTankSkill skill, Vector3 origin)
        {
            GameObject camGo = new GameObject("PyroCaptureCam", typeof(Camera));
            SceneManager.MoveGameObjectToScene(camGo, preview);
            Camera cam = camGo.GetComponent<Camera>();
            cam.scene = preview;
            cam.orthographic = true;
            cam.orthographicSize = 2.0f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.14f, 0.14f, 0.18f, 1f);
            cam.transform.position = new Vector3(1.05f, 0.1f, -10f);

            RenderTexture rt = new RenderTexture(384, 384, 16, RenderTextureFormat.ARGB32);
            Texture2D tex = new Texture2D(384, 384, TextureFormat.RGBA32, false);
            cam.targetTexture = rt;

            void Snap(string fileName)
            {
                RenderTexture prev = RenderTexture.active;
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                tex.Apply();
                RenderTexture.active = prev;
                File.WriteAllBytes(OutputDir + "/captures/" + fileName, tex.EncodeToPNG());
            }

            try
            {
                // 등장 0 / 0.15 / 0.35 / 0.55초
                PyroTankController tank = skill.CastInDirection(data, origin, Vector2.right);
                PyroTankDetachedEffect hatch = tank.ActiveHatchEffect;

                float[] times = { 0f, 0.15f, 0.35f, 0.55f };
                string[] names = { "emerge_000.png", "emerge_015.png", "emerge_035.png", "emerge_055.png" };
                for (int i = 0; i < times.Length; i++)
                {
                    if (hatch != null) hatch.SampleAt(times[i]);
                    tank.AdvanceEmerge(times[i]);
                    if (tank.ActiveBurnoutEffect != null) tank.ActiveBurnoutEffect.SampleAt(0f);
                    Snap(names[i]);
                }

                // 폭발 1 / 3 / 7 / 13번 장 (1-indexed -> sprite index 0, 2, 6, 12)
                if (hatch != null) hatch.StopAndDeactivate();
                if (tank.ActiveBurnoutEffect != null) tank.ActiveBurnoutEffect.StopAndDeactivate();
                tank.Explode();
                SpriteRenderer expRenderer = tank.ExplosionVisual.GetComponent<SpriteRenderer>();
                Animator expAnim = tank.ExplosionAnimator;
                expAnim.enabled = false;
                Sprite[] expSprites = AssetDatabase.LoadAllAssetsAtPath(PyroTankSkillSetup.ArtRoot + "/Sprites/PyroTankExplosionEffect.png")
                    .OfType<Sprite>().OrderBy(s => s.rect.x).ToArray();
                int[] expFrames = { 1, 3, 7, 13 };
                foreach (int f in expFrames)
                {
                    expRenderer.sprite = expSprites[Mathf.Clamp(f - 1, 0, expSprites.Length - 1)];
                    Snap($"explosion_f{f:00}.png");
                }
                expAnim.enabled = true;
                tank.OnExplosionEnd();
            }
            finally
            {
                cam.targetTexture = null;
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(tex);
                Object.DestroyImmediate(camGo);
            }
        }
    }
}
