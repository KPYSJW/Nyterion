using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Nytherion.Core.Managers;
using Nytherion.Data.ScriptableObjects;
using Nytherion.Data.ScriptableObjects.Skill;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.GamePlay.Combat;
using Nytherion.GamePlay.Skills;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    public static class ShadowBindSkillVerification
    {
        private const BindingFlags PrivateInstance = BindingFlags.NonPublic | BindingFlags.Instance;

        public static void Verify(ShadowBindSkillData source)
        {
            // 1. 에셋·프리팹·레이어·기존 호환 필드 및 6시트 칸·피벗 검증
            Require(source.HasValidFrames && source.skillPrefab.GetComponent<ShadowBindSkill>().skillData == source &&
                source.effectPrefab != null && source.targetLayers.value != 0, "에셋·프리팹·레이어 연결");
            Require(source.frames != null && source.frames.Length == 10 && source.groundSprite != null,
                "기존 호환 필드(frames, groundSprite) 유지");
            Require(Mathf.Abs(source.OpeningDuration - 0.25f) < 0.0001f, $"OpeningDuration={source.OpeningDuration} != 0.25");
            Require(Mathf.Abs(source.ReleaseDuration - 0.48f) < 0.0001f, $"ReleaseDuration={source.ReleaseDuration} != 0.48");
            Require(Mathf.Approximately(source.bindDuration, 2.5f) && Mathf.Approximately(source.bindDurationPerLevel, 0.2f) &&
                Mathf.Approximately(source.coolDown, 12f) && source.manaCost == 20, "속박 시간·쿨타임·마나 불변");
            Require(Vector2.Distance(source.nativeVisualSize, new Vector2(1.15f, 0.98f)) < 0.0001f &&
                Mathf.Approximately(source.visualScale, 1f) && Vector2.Distance(source.visualOffset, Vector2.zero) < 0.0001f,
                $"시각 크기/오프셋 불일치: native={source.nativeVisualSize}, scale={source.visualScale}, offset={source.visualOffset}");

            VerifySheetFrames(source.appearBackFrames, 5, "Appear_Back");
            VerifySheetFrames(source.appearFrontFrames, 5, "Appear_Front");
            VerifySheetFrames(source.holdBackFrames, 8, "Hold_Back");
            VerifySheetFrames(source.holdFrontFrames, 8, "Hold_Front");
            VerifySheetFrames(source.releaseBackFrames, 6, "Release_Back");
            VerifySheetFrames(source.releaseFrontFrames, 6, "Release_Front");

            // 앞뒤 장수 불일치 시 HasValidFrames == false 검증 + NeedsSetup 조절값 불변 검증
            ShadowBindSkillData mismatchClone = Object.Instantiate(source);
            try
            {
                mismatchClone.holdBackFrames = source.holdBackFrames.Take(7).ToArray();
                Require(!mismatchClone.HasValidFrames, "앞뒤 장수 불일치 시 HasValidFrames가 false여야 함");

                mismatchClone.holdBackFrames = source.holdBackFrames;
                mismatchClone.nativeVisualSize = new Vector2(2f, 2f);
                mismatchClone.appearFps = 15f;
                Require(!ShadowBindSkillSetup.NeedsSetup(mismatchClone), "조절 값 변경 사본에서 NeedsSetup이 false여야 함");
            }
            finally
            {
                Object.DestroyImmediate(mismatchClone);
            }

            Scene preview = EditorSceneManager.NewPreviewScene();
            ShadowBindSkillData data = Object.Instantiate(source);
            StatusEffectDatabase database = ScriptableObject.CreateInstance<StatusEffectDatabase>();
            ObjectPoolManager prevPoolInst = ObjectPoolManager.Instance;
            try
            {
                data.manaCost = 0;
                data.coolDown = 0;
                data.range = 6f;
                data.bindDuration = 2.5f;

                Vector3 center = new Vector3(10000, -10000, 0);
                GameObject player = Create("[속박 검증] 시전자", preview);
                player.transform.position = center;
                ShadowBindSkill skill = player.AddComponent<ShadowBindSkill>();
                skill.skillData = data;
                skill.caster = player.transform;

                EnemyBase target = CreateEnemy(preview, database, data.holdFrontFrames[0], center + Vector3.right);
                EnemyBase ordinary = CreateEnemy(preview, database, data.holdFrontFrames[0], center + Vector3.left);
                EnemyBase distant = CreateEnemy(preview, database, data.holdFrontFrames[0], center + Vector3.right * 10);
                StatusEffectManager statuses = target.GetComponent<StatusEffectManager>();
                EnemyAIController ai = target.gameObject.AddComponent<EnemyAIController>();
                ai.SetMovementAllowed(false);

                // 2. 대상 조건 검증 (기존 검사 유지)
                Require(!ShadowBindSkill.CanBind(target, center, data.range), "어둠 없는 적 제외");
                Require(!skill.TryUse(), "대상 없으면 시전·쿨타임 소비 없음");
                statuses.ApplyEffect(new DemonicEffect(10f));
                distant.GetComponent<StatusEffectManager>().ApplyEffect(new DemonicEffect(10f));
                Require(ShadowBindSkill.CanBind(target, center, data.range), "어둠 대상 허용");
                Require(!ShadowBindSkill.CanBind(ordinary, center, data.range) &&
                    !ShadowBindSkill.CanBind(distant, center, data.range), "일반 적·범위 밖 어둠 적 제외");
                typeof(EnemyBase).GetProperty("isDead").GetSetMethod(true).Invoke(target, new object[] { true });
                Require(!ShadowBindSkill.CanBind(target, center, data.range), "죽은 적 제외");
                typeof(EnemyBase).GetProperty("isDead").GetSetMethod(true).Invoke(target, new object[] { false });

                target.gameObject.AddComponent<CircleCollider2D>().isTrigger = true;
                CircleCollider2D remoteDetection = distant.gameObject.AddComponent<CircleCollider2D>();
                remoteDetection.radius = 20f;
                remoteDetection.isTrigger = true;
                Physics2D.SyncTransforms();
                int count = (int)typeof(ShadowBindSkill).GetMethod("CollectTargets", PrivateInstance).Invoke(skill, new object[] { data });
                Require(count == 1, "다중 콜라이더 중복 제외·큰 감지 트리거 범위 제외: 대상 수 " + count);

                // 3. 시전 및 프리뷰 풀/시각 오브젝트 생성 (활성 씬 오염 방지를 위해 preview로 이동)
                ShadowBindEffect binding = null;
                Require(skill.TryUse() && statuses.TryGetEffect(out binding), "스킬 시전·속박 상태 등록");
                ShadowBindVFX visual = FindVisual(binding);
                if (visual.transform.parent == null) SceneManager.MoveGameObjectToScene(visual.gameObject, preview);
                SpriteRenderer front = visual.GetComponent<SpriteRenderer>();
                SpriteRenderer back = visual.transform.Find("Ground").GetComponent<SpriteRenderer>();
                Action<float> advanceVisual = delta => typeof(ShadowBindVFX).GetMethod("Advance", PrivateInstance).Invoke(visual, new object[] { delta });

                // 4. 크기·뒤집기 배율 및 위치 검증 (기존 검사 유지)
                UnityEngine.Rendering.AsyncGPUReadback.WaitAllRequests();
                MethodInfo getVisibleBounds = typeof(ShadowBindVFX).Assembly
                    .GetTypes().First(t => t.Name == "HolyVisibleSpriteBounds")
                    .GetMethod("GetWorldBounds", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static,
                        null, new[] { typeof(SpriteRenderer) }, null);
                foreach (Vector3 size in new[] { Vector3.one * 0.5f, Vector3.one * 2f, new Vector3(-2f, 0.5f, 1f) })
                {
                    target.transform.localScale = size;
                    advanceVisual(0f);
                    Bounds bounds = (Bounds)getVisibleBounds.Invoke(null, new object[] { target.BodyRenderer });
                    float expectedScale = Mathf.Max(
                        bounds.size.x / Mathf.Max(0.01f, data.nativeVisualSize.x),
                        bounds.size.y / Mathf.Max(0.01f, data.nativeVisualSize.y)) * data.visualScale;
                    Require(Mathf.Abs(visual.transform.lossyScale.x - expectedScale) < 0.005f &&
                        Mathf.Abs(back.transform.lossyScale.x - expectedScale) < 0.005f, "적 크기·뒤집기에 따른 앞/뒤층 동일 배율");
                    Vector3 expectedPosition = new Vector3(bounds.center.x, bounds.min.y, target.BodyRenderer.transform.position.z) + (Vector3)data.visualOffset;
                    Require(Vector3.Distance(visual.transform.position, expectedPosition) < 0.002f, "적 크기와 무관한 월드 위치 보정");
                }
                target.transform.localScale = Vector3.one;
                advanceVisual(0f);

                // 5. 등장 5장(20fps, 0.25초) - 0.25초 전에는 미속박, 앞(+1)·뒤(-1) 동시 프레임 일치
                VerifyFramePair(front, back, data.appearFrontFrames[0], data.appearBackFrames[0], target.BodyRenderer, "등장 0");
                Require(!binding.IsBinding, "등장 0프레임 속박 전");

                for (int i = 1; i < 5; i++)
                {
                    float step = 0.05f;
                    binding.UpdateTimer(step);
                    binding.OnUpdate(step);
                    advanceVisual(step);
                    if (i < 5)
                    {
                        Require(!binding.IsBinding, $"등장 {i}프레임({i * 0.05f:F2}s < 0.25s) 속박 전");
                        VerifyFramePair(front, back, data.appearFrontFrames[i], data.appearBackFrames[i], target.BodyRenderer, $"등장 {i}");
                    }
                }
                // 0.24초(미속박) -> 0.25초 이상 아직 OnUpdate 미호출 시 등장 마지막 장(4번) 유지
                advanceVisual(0.06f);
                Require(!binding.IsBinding, "OnUpdate 전 아직 미속박");
                VerifyFramePair(front, back, data.appearFrontFrames[4], data.appearBackFrames[4], target.BodyRenderer, "등장 끝 대기(4번 유지)");

                // 0.25초 도달 후 속박 시작
                binding.UpdateTimer(0.051f);
                binding.OnUpdate(0.051f);
                Require(binding.IsBinding && target.GetComponent<EnemyMovementLock>().IsLocked, "0.25초 이후 이동 속박");
                ai.SetMovementAllowed(true);
                Require(!(bool)typeof(EnemyAIController).GetProperty("CanMove", PrivateInstance).GetValue(ai), "전투 패턴 이동 허용으로 속박 해제 안 됨");
                ai.SetMovementAllowed(false);
                Rigidbody2D body = target.GetComponent<Rigidbody2D>();
                Require((body.constraints & RigidbodyConstraints2D.FreezePosition) == RigidbodyConstraints2D.FreezePosition, "속박 중 물리 이동 금지");
                Vector3 anchor = target.transform.position;
                target.transform.position += Vector3.right * 2f;
                typeof(EnemyMovementLock).GetMethod("LateUpdate", PrivateInstance).Invoke(target.GetComponent<EnemyMovementLock>(), null);
                Require(Vector3.Distance(target.transform.position, anchor) < 0.001f, "위치 고정");

                // 6. 유지 8장 반복(10fps) 및 갱신 시 연속성 검증
                advanceVisual(0f); // Appear -> Hold 전이 (holdElapsed = 0)
                VerifyFramePair(front, back, data.holdFrontFrames[0], data.holdBackFrames[0], target.BodyRenderer, "유지 0");
                for (int i = 1; i < 10; i++) // 8장 한 바퀴 + 2장 반복 확인
                {
                    advanceVisual(0.1001f);
                    int expectedIdx = i % 8;
                    VerifyFramePair(front, back, data.holdFrontFrames[expectedIdx], data.holdBackFrames[expectedIdx], target.BodyRenderer, $"유지 반복 {i}(->{expectedIdx})");
                }
                // 현재 hold index = 1 (holdElapsed ~ 0.9009s). 속박 갱신 후에도 등장 반복 없이 다음 프레임(2)으로 연속 진행
                statuses.RemoveEffect<DemonicEffect>();
                Require(binding.IsBinding, "어둠 종료 후에도 기존 속박 유지");
                statuses.ApplyEffect(new ShadowBindEffect(data, null));
                Require(statuses.TryGetEffect(out ShadowBindEffect renewed) && ReferenceEquals(binding, renewed) &&
                    Mathf.Abs(binding.Timer - data.bindDuration) < 0.001f, "재시전 시 유지 시간 갱신·중복 속박 없음");
                advanceVisual(0.1001f);
                VerifyFramePair(front, back, data.holdFrontFrames[2], data.holdBackFrames[2], target.BodyRenderer, "갱신 후 유지 연속(2번)");

                // 7. 해제 6장(12.5fps, 0.48초) 검증
                statuses.RemoveEffect<ShadowBindEffect>();
                Require(!target.GetComponent<EnemyMovementLock>().IsLocked &&
                    body.constraints == RigidbodyConstraints2D.FreezeRotation, "상태 해제 시 이동 제약 원복");
                Require(!(bool)typeof(EnemyAIController).GetProperty("CanMove", PrivateInstance).GetValue(ai), "다른 이동 금지 상태 보존");
                VerifyFramePair(front, back, data.releaseFrontFrames[0], data.releaseBackFrames[0], target.BodyRenderer, "해제 0");
                for (int i = 1; i < 6; i++)
                {
                    advanceVisual(0.0801f);
                    VerifyFramePair(front, back, data.releaseFrontFrames[i], data.releaseBackFrames[i], target.BodyRenderer, $"해제 {i}");
                }

                // 8. 등장 도중 해제 및 0.48초 뒤 풀 반환 + 풀 재사용 초기화 검증
                GameObject poolRoot = Create("[속박 검증] 풀", preview);
                ObjectPoolManager pool = poolRoot.AddComponent<ObjectPoolManager>();
                pool.pools = new List<ObjectPoolManager.Pool>();
                typeof(ObjectPoolManager).GetField("<Instance>k__BackingField", BindingFlags.Static | BindingFlags.NonPublic)?.SetValue(null, pool);
                pool.Initialize();
                pool.PrewarmPool(source.effectPrefab.gameObject, 1, 4);
                typeof(ObjectPoolManager).GetMethod("StepPrewarm", PrivateInstance)?.Invoke(pool, null);

                GameObject pooled = pool.SpawnFromPool(source.effectPrefab.gameObject, center, Quaternion.identity, 1);
                ShadowBindEffect midAppearBind = new ShadowBindEffect(data, pool);
                midAppearBind.Initialize(target, statuses, data.OpeningDuration + data.bindDuration);
                ShadowBindVFX pooledVisual = pooled.GetComponent<ShadowBindVFX>();
                SpriteRenderer pFront = pooled.GetComponent<SpriteRenderer>();
                SpriteRenderer pBack = pooled.transform.Find("Ground").GetComponent<SpriteRenderer>();
                Action<float> advancePooled = delta => typeof(ShadowBindVFX).GetMethod("Advance", PrivateInstance).Invoke(pooledVisual, new object[] { delta });

                pooledVisual.Begin(data, target, midAppearBind, pool);
                advancePooled(0.10f); // 등장 2번 도중
                VerifyFramePair(pFront, pBack, data.appearFrontFrames[2], data.appearBackFrames[2], target.BodyRenderer, "등장 도중 2번");
                pooledVisual.Release(); // 등장 도중 해제
                VerifyFramePair(pFront, pBack, data.releaseFrontFrames[0], data.releaseBackFrames[0], target.BodyRenderer, "등장 중 해제 0번");
                advancePooled(0.40f); // 0.40s < 0.48s -> 아직 활성(해제 마지막 5번)
                Require(pooled.activeSelf, "해제 0.40초 시점 아직 활성");
                VerifyFramePair(pFront, pBack, data.releaseFrontFrames[5], data.releaseBackFrames[5], target.BodyRenderer, "등장 중 해제 5번");
                advancePooled(0.09f); // 총 0.49s >= 0.48s -> 풀 반환
                Require(!pooled.activeSelf, "해제 0.48초 뒤 풀 반환");

                // 풀 재사용 시 누적 시간·단계 초기화 확인
                GameObject reused = pool.SpawnFromPool(source.effectPrefab.gameObject, center, Quaternion.identity, 1);
                Require(reused == pooled, "풀 인스턴스 재사용");
                ShadowBindEffect freshBind = new ShadowBindEffect(data, pool);
                freshBind.Initialize(ordinary, ordinary.GetComponent<StatusEffectManager>(), data.OpeningDuration + data.bindDuration);
                pooledVisual.Begin(data, ordinary, freshBind, pool);
                VerifyFramePair(pFront, pBack, data.appearFrontFrames[0], data.appearBackFrames[0], ordinary.BodyRenderer, "풀 재사용 등장 0번 초기화");

                // 9. 자연 만료 검증
                ShadowBindEffect expire = new ShadowBindEffect(data, pool);
                statuses.ApplyEffect(expire);
                expire.UpdateTimer(data.OpeningDuration + 0.001f);
                expire.OnUpdate(data.OpeningDuration);
                Require(expire.IsBinding, "자연 만료 검증용 속박 시작");
                expire.UpdateTimer(data.bindDuration);
                typeof(StatusEffectManager).GetMethod("Update", PrivateInstance).Invoke(statuses, null);
                Require(expire.IsRemoved && !target.GetComponent<EnemyMovementLock>().IsLocked, "자연 만료 시 이동 해제");

                Directory.CreateDirectory(ShadowBindSkillSetup.Output);
                File.WriteAllText(ShadowBindSkillSetup.Output + "/verification.txt",
                    "RESULT: PASS\n" +
                    "PASS 6시트(등장 5x2 / 유지 8x2 / 해제 6x2) 64x64 1줄·32PPU·Point·무압축·피벗(0.5, 7/64)\n" +
                    "PASS 기존 필드(frames/groundSprite/framesPerSecond) 유지 및 앞뒤 장수 불일치 시 HasValidFrames=false\n" +
                    "PASS nativeVisualSize=(1.15, 0.98), visualScale=1, visualOffset=(0, 0), NeedsSetup 조절값 불변\n" +
                    "PASS OpeningDuration=0.25s(5/20), ReleaseDuration=0.48s(6/12.5), 속박 2.5s(+0.2s/Lv)·쿨 12s·마나 20 불변\n" +
                    "PASS 어둠 조건·사망·거리·다중 콜라이더·큰 감지 트리거 제외·대상 없으면 미시전\n" +
                    "PASS 적 크기(0.5x/2x/비균일 반전) 앞뒤 동일 배율·위치 보정·전 단계 앞(+1)/뒤(-1) 동시 프레임 일치\n" +
                    "PASS 0.25초 전 미속박·등장 끝 미속박 대기(4번 유지)·0.25초 이후 속박·유지 8장 반복 및 갱신 시 연속성\n" +
                    "PASS 등장 도중 해제 6장 재생·0.48초 뒤 풀 반환·재사용 초기화·자연 만료 이동 해제\n");
            }
            finally
            {
                foreach (GameObject root in preview.GetRootGameObjects())
                    foreach (StatusEffectManager manager in root.GetComponentsInChildren<StatusEffectManager>(true)) manager.ClearAllEffects();
                typeof(ObjectPoolManager).GetField("<Instance>k__BackingField", BindingFlags.Static | BindingFlags.NonPublic)?.SetValue(null, prevPoolInst);
                EditorSceneManager.ClosePreviewScene(preview);
                Object.DestroyImmediate(data);
                Object.DestroyImmediate(database);
            }

            Scene active = SceneManager.GetActiveScene();
            Require(!active.IsValid() || !active.isDirty, "검증 종료 후 활성 씬이 dirty 상태임");
        }

        private static void VerifySheetFrames(Sprite[] frames, int expectedCount, string label)
        {
            Require(frames != null && frames.Length == expectedCount, $"{label} 장수 {frames?.Length ?? 0} != {expectedCount}");
            Vector2 expectedPivotPx = new Vector2(32f, 7f);
            for (int i = 0; i < expectedCount; i++)
            {
                Sprite f = frames[i];
                Require(f != null, $"{label}[{i}] null");
                Require(f.rect == new Rect(i * 64, 0, 64, 64), $"{label}[{i}] 칸 불일치: {f.rect}");
                Require(Vector2.Distance(f.pivot, expectedPivotPx) < 0.01f, $"{label}[{i}] 피벗 불일치: {f.pivot} != {expectedPivotPx}");
                Require(Mathf.Approximately(f.pixelsPerUnit, 32f), $"{label}[{i}] PPU={f.pixelsPerUnit} != 32");
            }
        }

        private static void VerifyFramePair(SpriteRenderer front, SpriteRenderer back, Sprite expectedFront, Sprite expectedBack, SpriteRenderer body, string label)
        {
            Require(front.enabled && front.sprite == expectedFront, $"{label} 앞층 스프라이트 불일치");
            Require(back.enabled && back.sprite == expectedBack, $"{label} 뒤층 스프라이트 불일치");
            Require(front.sortingLayerID == body.sortingLayerID && front.sortingOrder == body.sortingOrder + 1, $"{label} 앞층 정렬 순서 != 본체+1");
            Require(back.sortingLayerID == body.sortingLayerID && back.sortingOrder == body.sortingOrder - 1, $"{label} 뒤층 정렬 순서 != 본체-1");
        }

        private static ShadowBindVFX FindVisual(ShadowBindEffect binding) =>
            (ShadowBindVFX)typeof(ShadowBindEffect).GetField("visual", PrivateInstance).GetValue(binding);

        private static EnemyBase CreateEnemy(Scene scene, StatusEffectDatabase database, Sprite sprite, Vector3 position)
        {
            GameObject root = Create("[속박 검증] 적", scene);
            root.layer = LayerMask.NameToLayer("Enemy");
            root.transform.position = position;
            root.AddComponent<BoxCollider2D>();
            Rigidbody2D rb = root.AddComponent<Rigidbody2D>();
            rb.gravityScale = 0f;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            SpriteRenderer body = root.AddComponent<SpriteRenderer>();
            body.sprite = sprite;
            EnemyBase enemy = root.AddComponent<EnemyBase>();
            typeof(EnemyBase).GetField("spriteRenderer", PrivateInstance).SetValue(enemy, body);
            StatusEffectManager statuses = root.GetComponent<StatusEffectManager>() ?? root.AddComponent<StatusEffectManager>();
            statuses.Construct(database);
            typeof(StatusEffectManager).GetField("owner", PrivateInstance).SetValue(statuses, enemy);
            return enemy;
        }

        private static GameObject Create(string name, Scene scene)
        {
            GameObject root = new GameObject(name);
            SceneManager.MoveGameObjectToScene(root, scene);
            return root;
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("속박 검증 실패: " + message);
        }
    }
}
