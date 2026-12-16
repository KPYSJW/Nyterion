using System;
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
    public static class WispCompanionVerification
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        public static void Verify(GameObject prefab)
        {
            Scene previous = SceneManager.GetActiveScene();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                Vector3 origin = new Vector3(20000f, 20000f);
                GameObject instance = Object.Instantiate(prefab);
                SceneManager.MoveGameObjectToScene(instance, scene);
                instance.transform.position = origin;
                WispCompanion companion = instance.GetComponent<WispCompanion>();
                FieldInfo health = typeof(EnemyBase).GetField("currentHealth", Private);
                EnemyBase[] enemies = new EnemyBase[40];
                for (int i = 0; i < enemies.Length; i++)
                {
                    enemies[i] = CreateEnemy(scene, origin + Vector3.right * (0.5f + i * 0.04f));
                    health.SetValue(enemies[i], 1000f);
                }
                GameObject child = new GameObject("위습 검증 중복 콜라이더");
                child.transform.SetParent(enemies[0].transform, false);
                child.AddComponent<CircleCollider2D>();
                EnemyBase outside = CreateEnemy(scene, origin + Vector3.right * 6f);
                outside.gameObject.AddComponent<CircleCollider2D>().radius = 8f;
                health.SetValue(outside, 1000f);
                EnemyBase dead = CreateEnemy(scene, origin);
                typeof(EnemyBase).GetProperty("isDead").GetSetMethod(true).Invoke(dead, new object[] { true });
                health.SetValue(dead, 1000f);
                EnemyBase disabled = CreateEnemy(scene, origin);
                disabled.enabled = false;
                health.SetValue(disabled, 1000f);
                Physics2D.SyncTransforms();

                // 시각 연출은 별도로 검증하고 피해 판정만 실행합니다.
                SerializedObject data = new SerializedObject(companion);
                GameObject effectPrefab = (GameObject)data.FindProperty("pulseEffectPrefab").objectReferenceValue;
                data.FindProperty("pulseEffectPrefab").objectReferenceValue = null;
                data.ApplyModifiedPropertiesWithoutUndo();
                typeof(SummonedCompanion).GetField("level", Private).SetValue(companion, 1);
                MethodInfo initialize = typeof(WispCompanion).GetMethod("OnInitialized", Private);
                MethodInfo tick = typeof(WispCompanion).GetMethod("OnCompanionUpdate", Private);
                FieldInfo next = typeof(SummonedCompanion).GetField("nextAttackTime", Private);
                initialize.Invoke(companion, null);
                tick.Invoke(companion, new object[] { null });
                Check((float)health.GetValue(enemies[0]) == 1000f, "소환 직후 공격 대기");
                next.SetValue(companion, Time.time - 1f);
                tick.Invoke(companion, new object[] { null });
                Check(Mathf.Approximately((float)health.GetValue(enemies[0]), 995f), "가장 가까운 적 1회 피격");
                for (int i = 1; i < enemies.Length; i++)
                    Check((float)health.GetValue(enemies[i]) == 1000f, "주변 39명 광역 피해 없음");
                Check((float)health.GetValue(outside) == 1000f && (float)health.GetValue(dead) == 1000f &&
                    (float)health.GetValue(disabled) == 1000f, "범위 밖·사망·비활성 적 제외");
                tick.Invoke(companion, new object[] { null });
                Check((float)health.GetValue(enemies[0]) == 995f && (float)next.GetValue(companion) > Time.time,
                    "대기 중 중복 공격 방지");
                typeof(SummonedCompanion).GetField("level", Private).SetValue(companion, 3);
                next.SetValue(companion, Time.time - 1f);
                tick.Invoke(companion, new object[] { null });
                Check((float)health.GetValue(enemies[0]) < 990f, "레벨별 피해 증가");

                SpriteRenderer enemyBody = enemies[0].gameObject.AddComponent<SpriteRenderer>();
                enemyBody.sprite = prefab.GetComponent<SpriteRenderer>().sprite;
                data.FindProperty("pulseEffectPrefab").objectReferenceValue = effectPrefab;
                data.ApplyModifiedPropertiesWithoutUndo();
                typeof(WispCompanion).GetMethod("ShowPulse", Private).Invoke(companion, new object[] { enemies[0] });
                var active = (System.Collections.Generic.List<WispPulseVisual>)typeof(WispCompanion)
                    .GetField("activeEffects", Private).GetValue(companion);
                Check(active.Count == 1, "타격 이펙트 한 개 생성");
                GameObject effect = active[0].gameObject;
                WispPulseVisual visual = effect.GetComponent<WispPulseVisual>();
                Check(Vector3.Distance(effect.transform.position, enemyBody.bounds.center) < 0.001f &&
                    Vector3.Distance(effect.transform.position, instance.transform.position) > 0.1f,
                    "위습 위치가 아닌 적 이미지 중심에서 이펙트 발동");
                Vector3 firstScale = effect.transform.localScale;
                data.FindProperty("pulseRadius").floatValue = 10f;
                data.ApplyModifiedPropertiesWithoutUndo();
                visual.Begin(enemyBody, companion, 0.5f);
                Check(effect.transform.localScale == firstScale && visual.IsOwnedBy(companion), "파동 재사용 배율·소유자");
                Sprite[] frames = (Sprite[])typeof(WispPulseVisual).GetField("frames", Private).GetValue(visual);
                Check(frames.Length == 8 && frames[0].rect.width == 80f &&
                    Mathf.Approximately(firstScale.x * 80f / 32f, 1.25f), "공격 시트·탐색 범위와 독립된 작은 이펙트");
                effect.SetActive(false);
                // 편집 모드에서는 일반 MonoBehaviour 수명 콜백을 직접 실행합니다.
                typeof(WispPulseVisual).GetMethod("OnDisable", Private).Invoke(visual, null);
                Check(!visual.IsOwnedBy(companion), "비활성화 시 파동 소유 상태 초기화");
                File.AppendAllText("output/wisp/verification.txt",
                    "PASS 소환 직후 및 공격 간격 대기·40명 중 가장 가까운 1명만 피해·다중 콜라이더 중복 방지\n" +
                    "PASS 범위 밖 감지 콜라이더·사망·비활성 적 제외·레벨별 피해 증가\n" +
                    "PASS 적 이미지 중심 타격 이펙트·고정 배율 0.5·8프레임·재사용 및 소유 상태 초기화\n");
            }
            finally
            {
                if (previous.IsValid()) SceneManager.SetActiveScene(previous);
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static EnemyBase CreateEnemy(Scene scene, Vector3 position)
        {
            GameObject root = new GameObject("위습 검증 적");
            SceneManager.MoveGameObjectToScene(root, scene);
            root.transform.position = position;
            root.AddComponent<BoxCollider2D>().size = Vector2.one * 0.2f;
            return root.AddComponent<EnemyBase>();
        }

        private static void Check(bool valid, string message)
        {
            if (!valid) throw new InvalidOperationException("위습 검증 실패: " + message);
        }
    }
}
