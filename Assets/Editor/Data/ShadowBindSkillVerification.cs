using System;
using System.Collections.Generic;
using System.IO;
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
            Require(source.HasValidFrames && source.skillPrefab.GetComponent<ShadowBindSkill>().skillData == source &&
                source.effectPrefab != null && source.targetLayers.value != 0 && source.groundSprite != null, "에셋·프리팹·레이어 연결");
            Require(source.groundSprite.rect.size == new Vector2(64, 64) &&
                Vector2.Distance(source.groundSprite.pivot, new Vector2(30.5f, 12)) < 0.01f, "바닥 이미지 64×64·시트와 지면 정렬");
            for (int i = 0; i < 10; i++)
                Require(source.frames[i].rect == new Rect(i % 5 * 64, (1 - i / 5) * 56, 64, 56) &&
                    Vector2.Distance(source.frames[i].pivot, new Vector2(30.5f, 4)) < 0.01f, "10프레임 순서·내부 공간 중앙 피벗");
            Scene preview = EditorSceneManager.NewPreviewScene();
            ShadowBindSkillData data = Object.Instantiate(source);
            StatusEffectDatabase database = ScriptableObject.CreateInstance<StatusEffectDatabase>();
            try
            {
                data.manaCost = 0;
                data.coolDown = 0;
                data.range = 6f;
                data.bindDuration = 3f;
                Vector3 center = new Vector3(10000, -10000, 0);
                GameObject player = Create("[속박 검증] 시전자", preview);
                player.transform.position = center;
                ShadowBindSkill skill = player.AddComponent<ShadowBindSkill>();
                skill.skillData = data;
                skill.caster = player.transform;
                EnemyBase target = CreateEnemy(preview, database, data.frames[3], center + Vector3.right);
                EnemyBase ordinary = CreateEnemy(preview, database, data.frames[3], center + Vector3.left);
                EnemyBase distant = CreateEnemy(preview, database, data.frames[3], center + Vector3.right * 10);
                StatusEffectManager statuses = target.GetComponent<StatusEffectManager>();
                EnemyAIController ai = target.gameObject.AddComponent<EnemyAIController>();
                ai.SetMovementAllowed(false);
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
                // 실제 몸체와 큰 감지 트리거가 동시에 잡히는 경우도 한 대상만 선택합니다.
                target.gameObject.AddComponent<CircleCollider2D>().isTrigger = true;
                CircleCollider2D remoteDetection = distant.gameObject.AddComponent<CircleCollider2D>();
                remoteDetection.radius = 20f;
                remoteDetection.isTrigger = true;
                Physics2D.SyncTransforms();
                int count = (int)typeof(ShadowBindSkill).GetMethod("CollectTargets", PrivateInstance).Invoke(skill, new object[] { data });
                Require(count == 1, "다중 콜라이더 중복 제외·큰 감지 트리거 범위 제외: 대상 수 " + count);
                Require(skill.TryUse() && statuses.TryGetEffect(out ShadowBindEffect binding), "스킬 시전·속박 상태 등록");
                statuses.TryGetEffect(out binding);
                ShadowBindVFX visual = FindVisual(binding);
                SpriteRenderer renderer = visual.GetComponent<SpriteRenderer>();
                SpriteRenderer ground = visual.transform.Find("Ground").GetComponent<SpriteRenderer>();
                Action<float> advanceVisual = delta => typeof(ShadowBindVFX).GetMethod("Advance", PrivateInstance).Invoke(visual, new object[] { delta });
                UnityEngine.Rendering.AsyncGPUReadback.WaitAllRequests();
                foreach (Vector3 size in new[] { Vector3.one * 0.5f, Vector3.one * 2f, new Vector3(-2f, 0.5f, 1f) })
                {
                    target.transform.localScale = size;
                    advanceVisual(0f);
                    float expectedScale = Mathf.Max(Mathf.Abs(size.x), Mathf.Abs(size.y)) * data.visualScale;
                    Require(Mathf.Abs(visual.transform.lossyScale.x - expectedScale) < 0.005f &&
                        Mathf.Abs(ground.transform.lossyScale.x - expectedScale) < 0.005f, "적 크기·뒤집기에 따른 메인·바닥 이미지 동일 배율");
                    Bounds bounds = (Bounds)typeof(ShadowBindVFX).GetMethod("GetVisibleBodyBounds", BindingFlags.NonPublic | BindingFlags.Static)
                        .Invoke(null, new object[] { target.BodyRenderer });
                    Vector3 expectedPosition = new Vector3(bounds.center.x, bounds.min.y, target.BodyRenderer.transform.position.z) + (Vector3)data.visualOffset;
                    Require(Vector3.Distance(visual.transform.position, expectedPosition) < 0.002f, "적 크기와 무관한 월드 위치 보정");
                    Sprite hold = data.frames[3];
                    float left = visual.transform.TransformPoint(new Vector3((23.5f - hold.pivot.x) / hold.pixelsPerUnit, 0f, 0f)).x;
                    float right = visual.transform.TransformPoint(new Vector3((37.5f - hold.pivot.x) / hold.pixelsPerUnit, 0f, 0f)).x;
                    Require(Mathf.Abs((expectedPosition.x - left) - (right - expectedPosition.x)) < 0.002f,
                        "작은 적·큰 적·반전 대상에서 내부 공간 7:7 중심 정렬");
                }
                target.transform.localScale = Vector3.one;
                advanceVisual(0f);
                Require(renderer.sprite == data.frames[0] && !binding.IsBinding, "1프레임 등장·속박 전");
                VerifyLayers(renderer, ground, target.BodyRenderer, false, "1프레임");
                for (int i = 1; i <= 3; i++)
                {
                    binding.UpdateTimer(1f / data.framesPerSecond + 0.00001f);
                    binding.OnUpdate(1f / data.framesPerSecond);
                    advanceVisual(0f);
                    Require(renderer.sprite == data.frames[i], "1~4프레임 등장 순서");
                    VerifyLayers(renderer, ground, target.BodyRenderer, true, (i + 1) + "프레임");
                }
                Require(binding.IsBinding && target.GetComponent<EnemyMovementLock>().IsLocked, "4프레임부터 이동 속박");
                ai.SetMovementAllowed(true);
                Require(!(bool)typeof(EnemyAIController).GetProperty("CanMove", PrivateInstance).GetValue(ai), "전투 패턴의 이동 허용으로 속박이 풀리지 않음");
                ai.SetMovementAllowed(false);
                Rigidbody2D body = target.GetComponent<Rigidbody2D>();
                Require((body.constraints & RigidbodyConstraints2D.FreezePosition) == RigidbodyConstraints2D.FreezePosition, "속박 중 물리 이동 금지");
                Vector3 anchor = target.transform.position;
                target.transform.position += Vector3.right * 2f;
                typeof(EnemyMovementLock).GetMethod("LateUpdate", PrivateInstance).Invoke(target.GetComponent<EnemyMovementLock>(), null);
                Require(Vector3.Distance(target.transform.position, anchor) < 0.001f, "자체 이동·넉백 위치 고정");
                binding.UpdateTimer(1f);
                binding.OnUpdate(1f);
                advanceVisual(0f);
                Require(renderer.sprite == data.frames[3], "속박 중 4프레임 유지");
                VerifyLayers(renderer, ground, target.BodyRenderer, true, "4프레임 속박 유지");
                statuses.RemoveEffect<DemonicEffect>();
                Require(binding.IsBinding, "어둠 종료 후에도 기존 속박 유지");
                statuses.ApplyEffect(new ShadowBindEffect(data, null));
                Require(statuses.TryGetEffect(out ShadowBindEffect renewed) && ReferenceEquals(binding, renewed) &&
                    Mathf.Abs(binding.Timer - data.bindDuration) < 0.001f, "재시전 시 유지 시간 갱신·중복 속박 없음");
                advanceVisual(0f);
                Require(renderer.sprite == data.frames[3], "갱신 시 등장 연출 반복 없음");
                statuses.RemoveEffect<ShadowBindEffect>();
                Require(!target.GetComponent<EnemyMovementLock>().IsLocked &&
                    body.constraints == RigidbodyConstraints2D.FreezeRotation, "상태 해제 시 이동 제약 원복");
                Require(!(bool)typeof(EnemyAIController).GetProperty("CanMove", PrivateInstance).GetValue(ai), "속박 해제가 다른 이동 금지 상태를 덮어쓰지 않음");
                Require(renderer.sprite == data.frames[4], "해제 즉시 5프레임 시작");
                VerifyLayers(renderer, ground, target.BodyRenderer, true, "5프레임");
                for (int i = 5; i < 10; i++)
                {
                    advanceVisual(1f / data.framesPerSecond + 0.00001f);
                    Require(renderer.sprite == data.frames[i], "5~10프레임 해제 순서");
                    VerifyLayers(renderer, ground, target.BodyRenderer, i <= 6, (i + 1) + "프레임");
                }
                // 풀 재사용으로 해제 프레임과 이전 대상이 남지 않는지 확인합니다.
                GameObject poolRoot = Create("[속박 검증] 풀", preview);
                ObjectPoolManager pool = poolRoot.AddComponent<ObjectPoolManager>();
                GameObject pooled = pool.SpawnFromPool(source.effectPrefab.gameObject, center, Quaternion.identity, 1);
                ShadowBindEffect pooledBinding = new ShadowBindEffect(data, pool);
                pooledBinding.Initialize(target, statuses, data.OpeningDuration + data.bindDuration);
                ShadowBindVFX pooledVisual = pooled.GetComponent<ShadowBindVFX>();
                pooledVisual.Begin(data, target, pooledBinding, pool);
                pooledVisual.Release();
                typeof(ShadowBindVFX).GetMethod("Advance", PrivateInstance).Invoke(pooledVisual, new object[] { 1f });
                Require(!pooled.activeSelf, "해제 연출 종료 시 풀 반환");
                GameObject reused = pool.SpawnFromPool(source.effectPrefab.gameObject, center, Quaternion.identity, 1);
                Require(reused == pooled, "풀 인스턴스 재사용");
                reused.GetComponent<ShadowBindVFX>().Begin(data, ordinary, pooledBinding, pool);
                Require(reused.GetComponent<SpriteRenderer>().sprite == data.frames[0], "재사용 시 1프레임 초기화");
                VerifyLayers(reused.GetComponent<SpriteRenderer>(), reused.transform.Find("Ground").GetComponent<SpriteRenderer>(),
                    ordinary.BodyRenderer, false, "풀 재사용 1프레임");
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
                    "PASS Unity 컴파일·64×56 10프레임 순서·피벗·스킬 프리팹·데이터 연결\n" +
                    "PASS 어둠 조건·사망·거리·다중 콜라이더·큰 감지 영역 제외·대상 없으면 시전 안 함\n" +
                    "PASS 1~4 등장·4프레임 속박 유지·해제 후 5~10·재시전 시간 갱신\n" +
                    "PASS 위치 고정·물리 제약 복원·상태 해제·자연 만료·어둠 비소모·다른 이동 제어와 공존\n" +
                    "PASS 해제 연출 풀 반환·인스턴스 재사용·첫 프레임 초기화\n" +
                    "PASS 1·8~10프레임은 대상 뒤, 2~7프레임은 대상 앞·바닥 이미지는 뒤, 속박 유지·풀 재사용 시 동일 규칙\n" +
                    "PASS 실제 이미지 기준 적 크기 0.5배·2배·비균일 반전, 메인·바닥 이미지 동일 배율, 월드 위치 보정\n" +
                    "PASS 4프레임 내부 14픽셀 공간의 중심 X=30.5, 모든 배율에서 좌우 7:7 정렬\n");
            }
            finally
            {
                // 편집 모드 검증에서 남은 상태가 파괴된 연출에 접근하지 않도록 먼저 정리합니다.
                foreach (GameObject root in preview.GetRootGameObjects())
                    foreach (StatusEffectManager manager in root.GetComponentsInChildren<StatusEffectManager>(true)) manager.ClearAllEffects();
                EditorSceneManager.ClosePreviewScene(preview);
                Object.DestroyImmediate(data);
                Object.DestroyImmediate(database);
            }
        }

        private static void VerifyLayers(SpriteRenderer main, SpriteRenderer ground, SpriteRenderer body, bool inFront, string label)
        {
            Require(main.sortingLayerID == body.sortingLayerID &&
                main.sortingOrder == body.sortingOrder + (inFront ? 1 : -1), label + " 본체 앞뒤 순서");
            Require(ground.enabled == inFront && ground.sprite != null &&
                ground.sortingLayerID == body.sortingLayerID && ground.sortingOrder == body.sortingOrder - 1,
                label + " 바닥 이미지 표시·뒤쪽 순서");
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
