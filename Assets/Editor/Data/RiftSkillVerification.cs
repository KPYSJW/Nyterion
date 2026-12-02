using System;
using System.IO;
using System.Reflection;
using Nytherion.Core.Interfaces;
using Nytherion.Data.ScriptableObjects.Skill;
using Nytherion.GamePlay.Skills;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    /// <summary>화면 조작 없이 실제 콜라이더와 균열 재생 로직을 검증합니다.</summary>
    public static class RiftSkillVerification
    {
        [MenuItem("Tools/Nytherion/Rift/Verify Damage")]
        public static void Verify() => Verify(AssetDatabase.LoadAssetAtPath<RiftSkillData>(RiftSkillSetup.DataPath));

        public static void Verify(RiftSkillData source)
        {
            if (source == null) throw new MissingReferenceException("균열 스킬 데이터가 없습니다.");
            Scene preview = EditorSceneManager.NewPreviewScene();
            RiftSkillData data = Object.Instantiate(source);
            try
            {
                data.fieldDuration = 1f;
                data.fieldTickInterval = 0.25f;
                data.fieldVisualScale = 1f;
                data.fieldHitSize = new Vector2(1f, 93f / 32f);
                data.damageFrame = 1;
                data.damageEndFrame = 3;
                data.hitCenterChance = 1f;
                data.targetLayers = LayerMask.GetMask("Enemy");
                Vector3 center = new Vector3(10000f, -10000f, 0f);
                GameObject owner = Create("균열 검증 시전자", preview);
                owner.transform.position = center - Vector3.right * 4f;
                GameObject effectRoot = Create("균열 검증 이펙트", preview);
                effectRoot.SetActive(false);
                RiftSlash effect = effectRoot.AddComponent<RiftSlash>();
                GameObject targetRoot = Create("균열 검증 피격 대상", preview);
                targetRoot.layer = LayerMask.NameToLayer("Enemy");
                targetRoot.transform.position = center;
                BoxCollider2D body = targetRoot.AddComponent<BoxCollider2D>();
                body.size = Vector2.one * 0.2f;
                RiftDamageProbe target = targetRoot.AddComponent<RiftDamageProbe>();
                target.Body = body;
                SpriteRenderer targetVisual = targetRoot.AddComponent<SpriteRenderer>();
                targetVisual.sprite = data.frames[1];
                // 같은 적의 큰 탐지 영역이 닿아도 실제 몸체로 범위를 판단해야 합니다.
                CircleCollider2D detection = targetRoot.AddComponent<CircleCollider2D>();
                detection.radius = 5f;
                detection.isTrigger = true;
                targetRoot.SetActive(false);

                MethodInfo advance = typeof(RiftSlash).GetMethod("Advance", BindingFlags.Instance | BindingFlags.NonPublic);
                if (advance == null) throw new MissingMethodException("균열 재생 메서드가 없습니다.");
                Action<float> step = elapsed => advance.Invoke(effect, new object[] { elapsed });
                float slashDuration = data.Duration;
                effect.Begin(data, owner.transform, center, Quaternion.Euler(0f, 0f, -90f), 11f, 3f, 1f);
                step(slashDuration - 0.01f);
                Require(effectRoot.activeSelf && effectRoot.GetComponent<SpriteRenderer>().sprite == data.frames[6], "첫 검기 종료 전 지속 균열이 나타났습니다.");
                step(slashDuration);
                Require(effectRoot.GetComponent<SpriteRenderer>().sprite == data.fieldFrames[0], "첫 검기 종료 후 지속 균열이 시작되지 않았습니다.");
                FieldInfo hitPoolField = typeof(RiftSlash).GetField("hitEffects", BindingFlags.Instance | BindingFlags.NonPublic);
                System.Collections.IList hitPool = (System.Collections.IList)hitPoolField.GetValue(effect);
                Require(hitPool.Count == 0, "첫 검기에서 지속 균열 전용 타격 이펙트가 생성됐습니다.");
                targetRoot.SetActive(true);
                step(slashDuration + 0.24f);
                Require(target.Hits == 0, "첫 피해 간격 전에 피해를 줬습니다.");
                step(slashDuration + 0.25f);
                step(slashDuration + 0.25f);
                Require(target.Hits == 1 && Mathf.Approximately(target.Damage, 3f),
                    $"첫 틱·중복 판정 오류: 실제 피해 횟수 {target.Hits}, 피해량 {target.Damage}, 기대 1회·3.");
                Require(hitPool.Count == 1 && ((RiftHitEffect)hitPool[0]).gameObject.activeSelf,
                    "첫 지속 피해의 타격 이펙트가 누락되거나 중복 생성됐습니다.");
                RiftHitEffect firstHit = (RiftHitEffect)hitPool[0];
                FieldInfo hitOffsetField = typeof(RiftHitEffect).GetField("offset", BindingFlags.Instance | BindingFlags.NonPublic);
                Require((Vector2)hitOffsetField.GetValue(firstHit) == Vector2.zero &&
                    firstHit.GetComponent<SpriteRenderer>().sortingOrder > targetVisual.sortingOrder,
                    "중앙 발생 설정 또는 적 위 타격 이펙트 정렬이 잘못됐습니다.");
                data.hitCenterChance = 0f;
                step(slashDuration + 0.5f);
                Require(target.Hits == 2, "지속 영역 안의 적에게 다음 틱 피해를 주지 않았습니다.");
                Require(hitPool.Count == 2, "매 지속 피해에 새 타격 이펙트가 생성되지 않았습니다.");
                Vector2 randomOffset = (Vector2)hitOffsetField.GetValue(hitPool[1]);
                Require(randomOffset.magnitude <= data.hitOffsetRatio + 0.0001f, "타격 위치가 적 중앙 부근의 이동 범위를 벗어났습니다.");
                typeof(RiftHitEffect).GetField("elapsed", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(firstHit, 100f);
                typeof(RiftHitEffect).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(firstHit, null);
                Require(!firstHit.gameObject.activeSelf, "타격 애니메이션 종료 후 풀로 반환되지 않았습니다.");
                targetRoot.transform.position = center + Vector3.right * 2f;
                step(slashDuration + 0.75f);
                Require(target.Hits == 2, "균열 밖의 몸체 또는 탐지 콜라이더에 피해를 줬습니다.");
                Require(hitPool.Count == 2, "균열 밖의 적에게 타격 이펙트가 생성됐습니다.");
                targetRoot.transform.position = center;
                step(slashDuration + 1f);
                Require(target.Hits == 3 && Mathf.Approximately(target.Damage, 9f) && !effectRoot.activeSelf,
                    "재진입·마지막 틱 또는 수명 종료가 잘못됐습니다.");
                Require(hitPool.Count == 2 && firstHit.gameObject.activeSelf, "타격 이펙트 풀 재사용이 잘못됐습니다.");

                targetRoot.SetActive(false);
                effect.Begin(data, owner.transform, center, Quaternion.Euler(0f, 0f, -90f), 11f, 3f, 1f);
                step(slashDuration);
                targetRoot.SetActive(true);
                step(slashDuration + 2f);
                Require(target.Hits == 7 && Mathf.Approximately(target.Damage, 21f) && !effectRoot.activeSelf,
                    "저프레임 보정 또는 풀 재사용 시 피해 횟수가 잘못됐습니다.");

                targetRoot.SetActive(false);
                for (int i = 0; i < 8; i++)
                {
                    float angle = i * 45f;
                    Vector2 aim = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));
                    effect.Begin(data, owner.transform, center, Quaternion.Euler(0f, 0f, angle - 90f), 11f, 3f, 1f);
                    step(slashDuration);
                    Require(Mathf.Abs(Vector2.Dot(effect.transform.up, aim)) < 0.0001f &&
                        Vector3.Distance(effect.transform.position, center) < 0.001f,
                        "지속 균열이 지정점에서 벗어나거나 시전 방향과 직각이 아닙니다.");
                    // 판정도 연출과 같은 방향으로 회전하는지 긴 축과 짧은 축 각각 검사합니다.
                    targetRoot.transform.position = center + effect.transform.up;
                    targetRoot.SetActive(true);
                    int before = target.Hits;
                    step(slashDuration + 0.25f);
                    Require(target.Hits == before + 1, "회전한 균열의 긴 축 안에서 피해를 받지 않았습니다.");
                    targetRoot.transform.position = center + effect.transform.right * 2f;
                    step(slashDuration + 0.5f);
                    Require(target.Hits == before + 1, "회전한 균열의 짧은 축 밖에서 피해를 받았습니다.");
                    targetRoot.SetActive(false);
                    effectRoot.SetActive(false);
                }
                VerifySlash(data, effect, owner.transform, targetRoot, target, center, step);
                VerifyHitBodyScaling(data, firstHit, targetVisual);
                Directory.CreateDirectory("output/rift");
                File.WriteAllText("output/rift/field-verification.txt",
                    "PASS: 검기 종료 후 생성, 첫 틱 지연, 동일 적 복수 콜라이더 중복 방지, 영역 이탈/재진입, 수명 종료, 저프레임 틱 보정, 풀 재사용, 8방향 직각·위치·회전 판정. 지속 피해마다 타격 이펙트 1개, 중앙/무작위 오프셋·정렬·재생 종료·풀 재사용 검증.");
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(preview);
                Object.DestroyImmediate(data);
            }
        }

        private static void VerifySlash(RiftSkillData data, RiftSlash effect, Transform owner,
            GameObject targetRoot, RiftDamageProbe target, Vector3 center, Action<float> step)
        {
            float fps = Mathf.Max(1f, data.framesPerSecond);
            for (int entryFrame = 1; entryFrame <= 3; entryFrame++)
            {
                targetRoot.SetActive(false);
                effect.Begin(data, owner, center, Quaternion.Euler(0f, 0f, 45f), 11f, 3f, 1f);
                targetRoot.transform.position = center + Vector3.up * 20f;
                targetRoot.SetActive(true);
                int before = target.Hits;
                step(0.5f / fps);
                Require(target.Hits == before, "첫 번째 프레임에서 검기 피해를 줬습니다.");
                for (int frame = 1; frame < entryFrame; frame++) step((frame + 0.2f) / fps);
                for (int frame = entryFrame; frame <= 3; frame++)
                {
                    targetRoot.transform.position = effect.transform.TransformPoint(data.GetHitRect(frame).center);
                    step((frame + 0.2f) / fps);
                    step((frame + 0.3f) / fps);
                    Require(target.Hits == before + 1, $"{entryFrame + 1}번째 프레임 진입 시 타격 누락 또는 구간 내 중복 피해가 있습니다.");
                }
                targetRoot.SetActive(false);
                step(4.2f / fps);
                targetRoot.transform.position = effect.transform.TransformPoint(data.GetHitRect(3).center);
                targetRoot.SetActive(true);
                step(5.2f / fps);
                Require(target.Hits == before + 1, "타격 구간 종료 후 검기 피해를 줬습니다.");
                effect.gameObject.SetActive(false);
            }

            targetRoot.SetActive(false);
            effect.Begin(data, owner, center, Quaternion.identity, 11f, 3f, 1f);
            targetRoot.SetActive(true);
            Rect hitRect = data.GetHitRect(1);
            targetRoot.transform.position = effect.transform.TransformPoint(hitRect.center + Vector2.right * (hitRect.width * 0.5f + 0.3f));
            int baseline = target.Hits;
            step(1.2f / fps);
            Require(target.Hits == baseline, "검기의 실화상 바깥 또는 탐지 콜라이더에 피해를 줬습니다.");
            targetRoot.transform.position = effect.transform.TransformPoint(data.GetHitRect(3).center);
            step(4.2f / fps);
            Require(target.Hits == baseline, "타격 종료 후 처음 진입한 적에게 검기 피해를 줬습니다.");
            effect.gameObject.SetActive(false);

            targetRoot.SetActive(false);
            effect.Begin(data, owner, center, Quaternion.identity, 11f, 3f, 2f);
            Require(Mathf.Approximately(effect.transform.localScale.x, data.visualScale * 2f), "검기 효과 범위 증가 배율이 누락됐습니다.");
            targetRoot.transform.position = effect.transform.TransformPoint(data.GetHitRect(1).center);
            targetRoot.SetActive(true);
            baseline = target.Hits;
            step(data.Duration - 0.01f);
            Require(target.Hits == baseline + 1, "저프레임으로 타격 구간이 생략되었을 때 누락 또는 중복 피해가 있습니다.");
            step(data.Duration);
            Require(Mathf.Approximately(effect.transform.localScale.x, data.fieldVisualScale * 2f), "지속 균열 효과 범위 증가 배율이 누락됐습니다.");
            targetRoot.SetActive(false);
            effect.gameObject.SetActive(false);
            File.WriteAllText("output/rift/slash-verification.txt",
                "PASS: 2·3·4번째 프레임 진입 타격, 구간 내 동일 적 1회, 실화상 밖·구간 밖 피해 없음, 저프레임 보정, 두 이펙트 효과 범위 배율.");
        }

        private static void VerifyHitBodyScaling(RiftSkillData data, RiftHitEffect effect, SpriteRenderer body)
        {
            UnityEngine.Random.State randomState = UnityEngine.Random.state;
            Vector3 originalScale = body.transform.localScale;
            data.hitReferenceBodySize = 1f;
            data.hitBodySizeExponent = Mathf.Log(3f) / Mathf.Log(4f);
            try
            {
                body.gameObject.SetActive(true);
                MethodInfo updatePosition = typeof(RiftHitEffect).GetMethod("UpdatePosition", BindingFlags.Instance | BindingFlags.NonPublic);
                body.transform.localScale = Vector3.one;
                UnityEngine.Random.InitState(834);
                effect.Play(data, body, 1f);
                if (SystemInfo.supportsAsyncGPUReadback) UnityEngine.Rendering.AsyncGPUReadback.WaitAllRequests();
                updatePosition.Invoke(effect, null);
                float normalSize = effect.transform.localScale.x;
                body.transform.localScale = Vector3.one * 4f;
                UnityEngine.Random.InitState(834); // 같은 난수로 적 크기에 따른 차이만 비교합니다.
                effect.Play(data, body, 1f);
                updatePosition.Invoke(effect, null);
                float ratio = effect.transform.localScale.x / normalSize;
                Require(ratio >= 0.8f / 0.3f && ratio <= 1f / 0.3f,
                    "적 크기 4배에서 타격 이펙트가 약 3배로 완만하게 커지지 않습니다.");
                Require(Mathf.Approximately(0.3f * data.GetHitBodySizeMultiplier(1f), 0.3f) &&
                    Mathf.Approximately(0.3f * data.GetHitBodySizeMultiplier(4f), 0.9f),
                    "적 크기 1과 4에서 기본 타격 크기가 요청 범위와 다릅니다.");
                File.WriteAllText("output/rift/body-scale-verification.txt",
                    "PASS: 실제 적 스프라이트 4배 확대 시 타격 이펙트 3배, 기본 크기 1→0.3 / 4→0.9, 전역 난수 상태 복원.");
            }
            finally
            {
                body.transform.localScale = originalScale;
                body.gameObject.SetActive(false);
                effect.gameObject.SetActive(false);
                UnityEngine.Random.state = randomState;
            }
        }

        private static GameObject Create(string name, Scene preview)
        {
            GameObject root = new GameObject(name);
            SceneManager.MoveGameObjectToScene(root, preview);
            return root;
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }

    public sealed class RiftDamageProbe : MonoBehaviour, IGroundDamageable
    {
        public BoxCollider2D Body;
        public int Hits { get; private set; }
        public float Damage { get; private set; }
        public void TakeDamage(float amount, bool isChain = false) { Hits++; Damage += amount; }
        public bool TryGetGroundHitBounds(out Bounds bounds) { bounds = Body.bounds; return Body.enabled; }
        public bool TryGetGroundHitCircle(out Vector2 center, out float radius)
        { center = Body.bounds.center; radius = Body.bounds.extents.x; return Body.enabled; }
    }
}
