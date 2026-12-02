using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Nytherion.GamePlay.Characters.Companions;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.GamePlay.Combat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    public static class ThornSpiritCompanionVerification
    {
        private const BindingFlags InstanceFields = BindingFlags.Instance | BindingFlags.NonPublic;

        public static void Verify(GameObject prefab)
        {
            Scene previous = SceneManager.GetActiveScene();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                Vector3 origin = new Vector3(10000, 10000, 0);
                GameObject owner = Create("검증 플레이어", scene, origin);
                GameObject instance = Object.Instantiate(prefab);
                SceneManager.MoveGameObjectToScene(instance, scene);
                ThornSpiritCompanion companion = instance.GetComponent<ThornSpiritCompanion>();
                typeof(SummonedCompanion).GetField("owner", InstanceFields).SetValue(companion, owner.transform);
                SetLevel(companion, 1);
                EnemyBase near = CreateEnemy(scene, origin + Vector3.right);
                near.gameObject.AddComponent<CircleCollider2D>();
                GameObject child = Create("자식 콜라이더", scene, near.transform.position);
                child.transform.SetParent(near.transform, true);
                child.AddComponent<BoxCollider2D>();
                EnemyBase far = CreateEnemy(scene, origin + Vector3.right * 3f);
                EnemyBase outside = CreateEnemy(scene, origin + Vector3.right * 8f);
                EnemyBase dead = CreateEnemy(scene, origin + Vector3.left);
                typeof(EnemyBase).GetProperty("isDead").GetSetMethod(true).Invoke(dead, new object[] { true });
                Physics2D.SyncTransforms();
                MethodInfo find = typeof(ThornSpiritCompanion).GetMethod("FindPriorityTarget", InstanceFields);
                Transform target = (Transform)find.Invoke(companion, null);
                var targets = (List<EnemyBase>)typeof(ThornSpiritCompanion).GetField("targets", InstanceFields).GetValue(companion);
                Require(target == near.transform && targets.Count == 2 && targets[1] == far &&
                    !targets.Contains(dead) && !targets.Contains(outside), "거리순 선택·다중 콜라이더 중복·사망·범위 밖 제외");

                MethodInfo attack = typeof(ThornSpiritCompanion).GetMethod("TryAttack", InstanceFields);
                Require((bool)attack.Invoke(companion, new object[] { target }), "표적 공격 시작");
                var pending = (List<EnemyBase>)typeof(ThornSpiritCompanion).GetField("pendingTargets", InstanceFields).GetValue(companion);
                Require(pending.Count == 1, "1레벨 표적 한 명");
                pending.Clear();
                companion.ReleaseSpikes();
                companion.ReleaseSpikes();
                Require(!(bool)typeof(ThornSpiritCompanion).GetField("attackPending", InstanceFields).GetValue(companion),
                    "공격 이벤트 한 번만 소비");

                typeof(SummonedCompanion).GetField("attackFreezeTimer", InstanceFields).SetValue(companion, 0f);
                SetLevel(companion, 3);
                Require((bool)attack.Invoke(companion, new object[] { target }) && pending.Count == 2, "3레벨 서로 다른 표적 두 명");
                typeof(SummonedCompanion).GetField("nextAttackTime", InstanceFields).SetValue(companion, Time.time + 3f);
                Require(find.Invoke(companion, null) == null, "공격 대기 중 재선택 없음");
                pending.Clear();

                MethodInfo damage = typeof(SummonedCompanion).GetMethod("GetProjectileDamage", InstanceFields);
                SetLevel(companion, 1);
                float first = (float)damage.Invoke(companion, new object[] { null });
                SetLevel(companion, 7);
                Require((float)damage.Invoke(companion, new object[] { null }) > first, "레벨별 피해 증가");

                SpriteRenderer body = near.gameObject.AddComponent<SpriteRenderer>();
                body.sprite = prefab.GetComponent<SpriteRenderer>().sprite;
                body.transform.localScale = new Vector3(2f, -0.5f, 1f);
                body.flipX = true;
                body.flipY = true;
                Vector3 foot = ThornSpiritCompanion.GetVisibleFootPosition(body, near.transform.position);
                Require(!float.IsNaN(foot.x) && foot.y <= body.bounds.max.y && foot.y >= body.bounds.min.y &&
                    foot.y < body.bounds.center.y, "비균일 크기·음수 배율·반전의 발 위치");
                GameObject effectPrefab = (GameObject)new SerializedObject(companion).FindProperty("spikeEffectPrefab").objectReferenceValue;
                GameObject effect = Object.Instantiate(effectPrefab);
                SceneManager.MoveGameObjectToScene(effect, scene);
                ThornSpiritSpikeVisual spike = effect.GetComponent<ThornSpiritSpikeVisual>();
                Sprite[] frames = (Sprite[])typeof(ThornSpiritSpikeVisual).GetField("frames", InstanceFields).GetValue(spike);
                Require(frames.Length == 10, "가시 10프레임");
                MethodInfo showFrame = typeof(ThornSpiritSpikeVisual).GetMethod("ShowFrame", InstanceFields);
                foreach (Vector3 scale in new[] { Vector3.one * 0.5f, new Vector3(2f, 0.75f, 1f), new Vector3(-1f, -0.5f, 1f) })
                {
                    effect.transform.localScale = scale;
                    effect.transform.position = foot;
                    spike.Begin(body, companion);
                    for (int index = 0; index < frames.Length; index++)
                    {
                        showFrame.Invoke(spike, new object[] { index });
                        Sprite frame = frames[index];
                        Require(Vector2.Distance(frame.pivot, new Vector2(frame.rect.width * 0.5f, 7.5f)) < 0.0001f,
                            "모든 프레임의 하단 7.5px 피벗");
                        Vector2 anchor = (new Vector2(frame.rect.width * 0.5f, 7.5f) - frame.pivot) / frame.pixelsPerUnit;
                        Require(Vector3.Distance(effect.transform.TransformPoint(anchor), foot) < 0.002f &&
                            effect.transform.position == foot,
                            "하단 7.5px와 적 발 위치 일치·프레임 전환 중 위치 고정");
                    }
                }
                effect.transform.localScale = Vector3.one * 0.5f;
                effect.transform.position = origin;
                Bounds area = spike.GetDamageBounds();
                Require(Mathf.Abs(area.size.x - 119f / 64f) < 0.001f &&
                    Mathf.Abs(area.size.y - 42f / 64f) < 0.001f, "투명 여백 제외 가시 이미지 119×42px의 실제 배율 적용");
                // 한 명을 겨냥한 가시 안에 다른 적과 여러 콜라이더가 함께 들어온 상황입니다.
                near.transform.localScale = Vector3.one;
                near.transform.position = area.center;
                far.transform.position = area.center + Vector3.right * 0.6f;
                outside.transform.position = area.center + Vector3.right * 4f;
                CircleCollider2D sensor = outside.gameObject.AddComponent<CircleCollider2D>();
                sensor.radius = 6f;
                dead.transform.position = area.center;
                EnemyBase above = CreateEnemy(scene, area.center + Vector3.up);
                above.GetComponent<BoxCollider2D>().size = new Vector2(2f, 4f);
                GameObject aboveVisual = Create("검증 위쪽 적 이미지", scene, above.transform.position);
                aboveVisual.transform.SetParent(above.transform, true);
                aboveVisual.transform.localScale = Vector3.one * 0.25f;
                aboveVisual.AddComponent<SpriteRenderer>().sprite = body.sprite;
                Physics2D.SyncTransforms();
                MethodInfo collect = typeof(ThornSpiritCompanion).GetMethod("CollectAreaTargets", InstanceFields);
                collect.Invoke(companion, new object[] { area });
                collect.Invoke(companion, new object[] { area });
                var affected = (HashSet<EnemyBase>)typeof(ThornSpiritCompanion).GetField("affectedEnemies", InstanceFields).GetValue(companion);
                Require(affected.Count == 2 && affected.Contains(near) && affected.Contains(far) &&
                    !affected.Contains(outside) && !affected.Contains(dead) && !affected.Contains(above),
                    "군집 적 광역 피격·중복 콜라이더 및 겹친 가시 중복 제외·감지 콜라이더와 사망 적 제외");
                FieldInfo health = typeof(EnemyBase).GetField("currentHealth", InstanceFields);
                foreach (EnemyBase enemy in new[] { near, far, outside, dead }) health.SetValue(enemy, 1000f);
                typeof(ThornSpiritCompanion).GetMethod("ApplyAreaDamage", InstanceFields).Invoke(companion, new object[] { 12f });
                Require((float)health.GetValue(near) == 988f && (float)health.GetValue(far) == 988f &&
                    (float)health.GetValue(outside) == 1000f && (float)health.GetValue(dead) == 1000f,
                    "군집 두 적에게 각각 한 번 피해·범위 밖 및 사망 적 피해 없음");
                aboveVisual.transform.localPosition = Vector3.down;
                Physics2D.SyncTransforms();
                collect.Invoke(companion, new object[] { area });
                Require(affected.Contains(above), "적 실제 이미지가 가시 높이 안으로 들어오면 피격");
                affected.Clear();
                File.AppendAllText("output/thorn-spirit/verification.txt",
                    "PASS 거리순 대상·다중 콜라이더 중복 방지·사망 및 범위 밖 제외\n" +
                    "PASS 레벨별 실제 표적 목록·공격 대기·이벤트 중복 방지·피해 성장\n" +
                    "PASS 비균일 크기·음수 배율·반전의 발 위치\n" +
                    "PASS 가시 10프레임 하단 7.5px와 적 발 위치 일치·프레임 전환 위치 고정·풀 재사용·배율 보정\n" +
                    "PASS 이미지 크기 광역 피해·군집 적 실제 피해·중복 콜라이더 및 겹친 범위 중복 피해 방지·사망 및 범위 밖 제외\n" +
                    "PASS 가시 끝 높이 유지·실제 이미지가 위로 벗어난 적 제외·큰 몸체 콜라이더만 겹치는 적 제외\n");
            }
            finally
            {
                if (previous.IsValid()) SceneManager.SetActiveScene(previous);
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static void SetLevel(ThornSpiritCompanion companion, int value) =>
            typeof(SummonedCompanion).GetField("level", InstanceFields).SetValue(companion, value);

        private static EnemyBase CreateEnemy(Scene scene, Vector3 position)
        {
            GameObject root = Create("검증 적", scene, position);
            root.AddComponent<BoxCollider2D>();
            return root.AddComponent<EnemyBase>();
        }

        private static GameObject Create(string name, Scene scene, Vector3 position)
        {
            GameObject root = new GameObject(name);
            SceneManager.MoveGameObjectToScene(root, scene);
            root.transform.position = position;
            return root;
        }

        private static void Require(bool value, string message)
        {
            if (!value) throw new InvalidOperationException("가시령 검증 실패: " + message);
        }
    }
}
