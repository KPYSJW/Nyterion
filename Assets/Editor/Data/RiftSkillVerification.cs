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
        private const string ReferenceEnemyPrefabPath = "Assets/Prefabs/Characters/Enemies/Monster_SwordsmanZombie_Melee.prefab";

        [MenuItem("Tools/Nytherion/Rift/Verify Damage")]
        public static void Verify() => Verify(AssetDatabase.LoadAssetAtPath<RiftSkillData>(RiftSkillSetup.DataPath));

        public static void Verify(RiftSkillData source)
        {
            if (source == null) throw new MissingReferenceException("균열 스킬 데이터가 없습니다.");
            VerifyAssetSpecs(source);

            Scene preview = EditorSceneManager.NewPreviewScene();
            RiftSkillData data = Object.Instantiate(source);
            try
            {
                data.fieldDuration = 1f;
                data.fieldTickInterval = 0.25f;
                data.fieldVisualScale = 1f;
                data.fieldHitSize = new Vector2(1f, 93f / 32f);
                data.framesPerSecond = RiftSkillSetup.SlashFramesPerSecond;
                data.damageFrame = RiftSkillSetup.SlashDamageFrame;
                data.damageEndFrame = RiftSkillSetup.SlashDamageEndFrame;
                data.frameHitRects = Array.Empty<Rect>();
                data.hitOffset = RiftSkillSetup.FixedSlashHitOffset;
                data.hitSize = RiftSkillSetup.FixedSlashHitSize;
                data.hitCenterChance = 1f;
                data.targetLayers = LayerMask.GetMask("Enemy");

                Vector3 center = new Vector3(10000f, -10000f, 0f);
                GameObject owner = Create("균열 검증 시전자", preview);
                owner.transform.position = center - Vector3.right * 4f;
                GameObject effectRoot = Create("균열 검증 이펙트", preview);
                effectRoot.SetActive(false);
                SpriteRenderer effectRenderer = effectRoot.AddComponent<SpriteRenderer>();
                effectRenderer.sortingOrder = 20;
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
                float slashFps = Mathf.Max(1f, data.framesPerSecond);
                float closeFps = Mathf.Max(1f, data.closeFramesPerSecond);
                effect.Begin(data, owner.transform, center, Quaternion.Euler(0f, 0f, -90f), 11f, 3f, 1f);
                Quaternion startRotation = effect.transform.rotation;

                // 정렬 순서 전환 검증: 베기 0~3번 프레임은 20, 4번 프레임 이후부터 -2
                for (int i = 0; i < data.frames.Length; i++)
                {
                    step((i + 0.1f) / slashFps);
                    int expectedOrder = i < 4 ? 20 : -2;
                    Require(effectRenderer.sortingOrder == expectedOrder && effectRenderer.sprite == data.frames[i],
                        $"베기 {i}번 프레임 정렬 순서({effectRenderer.sortingOrder}) 또는 스프라이트가 기대({expectedOrder})와 다릅니다.");
                }
                step(slashDuration - 0.005f);
                Require(effectRoot.activeSelf && effectRenderer.sprite == data.frames[data.frames.Length - 1],
                    "첫 검기 종료 전 지속 균열이 나타났습니다.");

                step(slashDuration);
                Require(effectRenderer.sprite == data.fieldFrames[0] && effectRenderer.sortingOrder == -2,
                    "첫 검기 종료 후 지속 균열이 시작되지 않았거나 정렬 순서가 -2가 아닙니다.");
                Require(Quaternion.Angle(startRotation, effect.transform.rotation) < 0.001f,
                    "지속 균열 전환 시 불필요한 추가 회전이 발생했습니다.");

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

                // 재진입 + 마지막 틱 적용 후 닫힘 애니메이션 재생(피해 0) 및 종료 후 비활성화 검증
                targetRoot.transform.position = center;
                step(slashDuration + 1f);
                Require(target.Hits == 3 && Mathf.Approximately(target.Damage, 9f),
                    "재진입·마지막 틱 피해가 잘못됐습니다.");
                Require(effectRoot.activeSelf && effectRenderer.sprite == data.closeFrames[0] && effectRenderer.sortingOrder == -2,
                    "지속 종료 직후 닫힘 애니메이션 첫 프레임이 재생되지 않았습니다.");
                Require(hitPool.Count == 2 && firstHit.gameObject.activeSelf, "타격 이펙트 풀 재사용이 잘못됐습니다.");

                for (int c = 0; c < data.closeFrames.Length; c++)
                {
                    step(slashDuration + 1f + (c + 0.1f) / closeFps);
                    Require(effectRoot.activeSelf && effectRenderer.sprite == data.closeFrames[c] && effectRenderer.sortingOrder == -2,
                        $"닫힘 {c}번 프레임 재생 또는 정렬 순서가 잘못됐습니다.");
                    Require(target.Hits == 3, "닫힘 재생 중에 피해가 발생했습니다.");
                }
                step(slashDuration + 1f + data.CloseDuration + 0.01f);
                Require(!effectRoot.activeSelf && target.Hits == 3,
                    "닫힘 애니메이션 종료 후 비활성화되지 않았거나 닫힘 중 피해가 발생했습니다.");

                // 풀 재사용 + 저프레임 보정(지속 + 닫힘 전체를 한 번에 건너뜀)
                targetRoot.SetActive(false);
                effect.Begin(data, owner.transform, center, Quaternion.Euler(0f, 0f, -90f), 11f, 3f, 1f);
                Require(effectRenderer.sortingOrder == 20 && effectRenderer.sprite == data.frames[0],
                    "풀 재사용 시 정렬 순서(20) 또는 닫힘 상태 초기화가 누락됐습니다.");
                step(slashDuration);
                targetRoot.SetActive(true);
                step(slashDuration + 2f);
                Require(target.Hits == 7 && Mathf.Approximately(target.Damage, 21f) && !effectRoot.activeSelf,
                    "저프레임 보정 또는 풀 재사용 시 피해 횟수·종료가 잘못됐습니다.");

                // 8방향 시작 회전 = 지속 회전, 위치, 회전 판정 검증
                targetRoot.SetActive(false);
                for (int i = 0; i < 8; i++)
                {
                    float angle = i * 45f;
                    Vector2 aim = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));
                    effect.Begin(data, owner.transform, center, Quaternion.Euler(0f, 0f, angle - 90f), 11f, 3f, 1f);
                    Quaternion initialRot = effect.transform.rotation;
                    Require(Vector2.Dot(effect.transform.right, aim) > 0.999f &&
                        Mathf.Abs(Vector2.Dot(effect.transform.up, aim)) < 0.0001f,
                        "시전 시작 회전이 조준 방향(+X)·세로 균열(+Y)과 일치하지 않습니다.");
                    step(slashDuration);
                    Require(Quaternion.Angle(initialRot, effect.transform.rotation) < 0.001f &&
                        Vector3.Distance(effect.transform.position, center) < 0.001f,
                        "지속 균열 전환 시 회전이 달라지거나 지정점에서 벗어났습니다.");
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
                VerifyHitBodyScaling(data, firstHit, preview);
                Directory.CreateDirectory("output/rift");
                File.WriteAllText("output/rift/field-verification.txt",
                    "PASS: 베기 9·지속 16·닫힘 6·타격 7프레임 및 피벗, 시작/지속 회전 일치, 정렬 전환(20→-2), 첫 틱 지연, 중복 방지, 이탈/재진입, 닫힘 무피해·비활성화, 저프레임 보정, 풀 재사용, 8방향 회전 판정, 기준 적 타격 배율 1.0 검증.");
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(preview);
                Object.DestroyImmediate(data);
            }
        }

        private static void VerifyAssetSpecs(RiftSkillData data)
        {
            Require(data.frames != null && data.frames.Length == RiftSkillSetup.SlashFrameCount, "베기 프레임 수가 9장이 아닙니다.");
            Require(data.fieldFrames != null && data.fieldFrames.Length == RiftSkillSetup.FieldFrameCount, "지속 프레임 수가 16장이 아닙니다.");
            Require(data.closeFrames != null && data.closeFrames.Length == RiftSkillSetup.CloseFrameCount, "닫힘 프레임 수가 6장이 아닙니다.");
            Require(data.hitFrames != null && data.hitFrames.Length == RiftSkillSetup.HitFrameCount, "타격 프레임 수가 7장이 아닙니다.");
            Require(data.frameHitRects == null || data.frameHitRects.Length == 0, "frameHitRects가 비어 있지 않습니다.");
            for (int i = 0; i < data.frames.Length; i++)
            {
                Rect rect = data.GetHitRect(i);
                Require(rect.size.x > 0f && rect.size.y > 0f,
                    $"베기 {i}번 프레임 판정 크기가 0 이하입니다.");
                Require(data.frames[i].rect.size == new Vector2(96f, 94f) &&
                    Vector2.Distance(data.frames[i].pivot, new Vector2(48f, 47f)) < 0.01f,
                    $"베기 {i}번 프레임 칸 또는 피벗이 96x94 / (48,47)이 아닙니다.");
            }
            for (int i = 0; i < data.fieldFrames.Length; i++)
                Require(data.fieldFrames[i].rect.size == new Vector2(96f, 94f) &&
                    Vector2.Distance(data.fieldFrames[i].pivot, new Vector2(48f, 47f)) < 0.01f,
                    $"지속 {i}번 프레임 칸 또는 피벗이 96x94 / (48,47)이 아닙니다.");
            for (int i = 0; i < data.closeFrames.Length; i++)
                Require(data.closeFrames[i].rect.size == new Vector2(96f, 94f) &&
                    Vector2.Distance(data.closeFrames[i].pivot, new Vector2(48f, 47f)) < 0.01f,
                    $"닫힘 {i}번 프레임 칸 또는 피벗이 96x94 / (48,47)이 아닙니다.");
            for (int i = 0; i < data.hitFrames.Length; i++)
                Require(data.hitFrames[i].rect.size == new Vector2(48f, 48f) &&
                    Vector2.Distance(data.hitFrames[i].pivot, new Vector2(24f, 24f)) < 0.01f,
                    $"타격 {i}번 프레임 칸 또는 피벗이 48x48 / (24,24)가 아닙니다.");
        }

        private static void VerifySlash(RiftSkillData data, RiftSlash effect, Transform owner,
            GameObject targetRoot, RiftDamageProbe target, Vector3 center, Action<float> step)
        {
            float fps = Mathf.Max(1f, data.framesPerSecond);
            for (int entryFrame = data.damageFrame; entryFrame <= data.LastDamageFrame; entryFrame++)
            {
                targetRoot.SetActive(false);
                effect.Begin(data, owner, center, Quaternion.Euler(0f, 0f, 45f), 11f, 3f, 1f);
                targetRoot.transform.position = center + Vector3.up * 20f;
                targetRoot.SetActive(true);
                int before = target.Hits;
                step(0.5f / fps);
                Require(target.Hits == before, "첫 번째 프레임에서 검기 피해를 줬습니다.");
                for (int frame = data.damageFrame; frame < entryFrame; frame++) step((frame + 0.2f) / fps);
                for (int frame = entryFrame; frame <= data.LastDamageFrame; frame++)
                {
                    targetRoot.transform.position = effect.transform.TransformPoint(data.GetHitRect(frame).center);
                    step((frame + 0.2f) / fps);
                    step((frame + 0.3f) / fps);
                    Require(target.Hits == before + 1, $"{entryFrame + 1}번째 프레임 진입 시 타격 누락 또는 구간 내 중복 피해가 있습니다.");
                }
                targetRoot.SetActive(false);
                step((data.LastDamageFrame + 1.2f) / fps);
                targetRoot.transform.position = effect.transform.TransformPoint(data.GetHitRect(data.LastDamageFrame).center);
                targetRoot.SetActive(true);
                step((data.LastDamageFrame + 2.2f) / fps);
                Require(target.Hits == before + 1, "타격 구간 종료 후 검기 피해를 줬습니다.");
                effect.gameObject.SetActive(false);
            }

            targetRoot.SetActive(false);
            effect.Begin(data, owner, center, Quaternion.identity, 11f, 3f, 1f);
            targetRoot.SetActive(true);
            Rect hitRect = data.GetHitRect(data.damageFrame);
            targetRoot.transform.position = effect.transform.TransformPoint(hitRect.center + Vector2.right * (hitRect.width * 0.5f + 0.3f));
            int baseline = target.Hits;
            step((data.damageFrame + 0.2f) / fps);
            Require(target.Hits == baseline, "베기 판정 바깥 또는 탐지 콜라이더에 피해를 줬습니다.");
            targetRoot.transform.position = effect.transform.TransformPoint(data.GetHitRect(data.LastDamageFrame).center);
            step((data.LastDamageFrame + 1.2f) / fps);
            Require(target.Hits == baseline, "타격 종료 후 처음 진입한 적에게 검기 피해를 줬습니다.");
            effect.gameObject.SetActive(false);

            targetRoot.SetActive(false);
            effect.Begin(data, owner, center, Quaternion.identity, 11f, 3f, 2f);
            Require(Mathf.Approximately(effect.transform.localScale.x, data.visualScale * 2f), "검기 효과 범위 증가 배율이 누락됐습니다.");
            targetRoot.transform.position = effect.transform.TransformPoint(data.GetHitRect(data.damageFrame).center);
            targetRoot.SetActive(true);
            baseline = target.Hits;
            step(data.Duration - 0.005f);
            Require(target.Hits == baseline + 1, "저프레임으로 타격 구간이 생략되었을 때 누락 또는 중복 피해가 있습니다.");
            step(data.Duration);
            Require(Mathf.Approximately(effect.transform.localScale.x, data.fieldVisualScale * 2f), "지속 균열 효과 범위 증가 배율이 누락됐습니다.");
            targetRoot.SetActive(false);
            effect.gameObject.SetActive(false);
            File.WriteAllText("output/rift/slash-verification.txt",
                "PASS: 2~5번째 프레임(1~4) 진입 타격, 구간 내 동일 적 1회, 고정 판정 밖·구간 밖 피해 없음, 저프레임 보정, 두 이펙트 효과 범위 배율.");
        }

        private static void VerifyHitBodyScaling(RiftSkillData data, RiftHitEffect effect, Scene preview)
        {
            UnityEngine.Random.State randomState = UnityEngine.Random.state;
            GameObject refPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ReferenceEnemyPrefabPath);
            Require(refPrefab != null, "기준 적 프리팹을 찾을 수 없습니다: " + ReferenceEnemyPrefabPath);
            GameObject refInstance = (GameObject)PrefabUtility.InstantiatePrefab(refPrefab, preview);
            try
            {
                SpriteRenderer refBody = refInstance.GetComponentInChildren<SpriteRenderer>();
                Require(refBody != null && refBody.sprite != null, "기준 적 프리팹의 SpriteRenderer가 없습니다.");
                MethodInfo updatePosition = typeof(RiftHitEffect).GetMethod("UpdatePosition", BindingFlags.Instance | BindingFlags.NonPublic);

                // 기준 적에서 최종 타격 배율 1.0, 90도 단위 회전만, 무작위 크기 없음 검증
                float firstScale = -1f;
                for (int i = 0; i < 16; i++)
                {
                    effect.Play(data, refBody, 1f);
                    if (SystemInfo.supportsAsyncGPUReadback) UnityEngine.Rendering.AsyncGPUReadback.WaitAllRequests();
                    updatePosition.Invoke(effect, null);
                    float angle = Mathf.Repeat(effect.transform.eulerAngles.z, 360f);
                    float mod90 = Mathf.Min(angle % 90f, 90f - (angle % 90f));
                    Require(mod90 < 0.01f, $"타격 회전이 0/90/180/270도가 아닙니다: {angle}");
                    float scale = effect.transform.localScale.x;
                    Require(Mathf.Abs(scale - 1f) < 0.002f, $"기준 적 타격 최종 배율이 1.0이 아닙니다: {scale}");
                    if (firstScale < 0f) firstScale = scale;
                    else Require(Mathf.Approximately(scale, firstScale), "타격 크기에 무작위 배율이 남아 있습니다.");
                }

                // 기준 적 4배 크기에서 지수(log(3)/log(4))에 따라 3.0배로 커지는지 검증
                refInstance.transform.localScale *= 4f;
                effect.Play(data, refBody, 1f);
                if (SystemInfo.supportsAsyncGPUReadback) UnityEngine.Rendering.AsyncGPUReadback.WaitAllRequests();
                updatePosition.Invoke(effect, null);
                float bigScale = effect.transform.localScale.x;
                Require(Mathf.Abs(bigScale - 3f) < 0.01f,
                    $"기준 적 4배 크기에서 타격 배율이 3.0과 다릅니다: {bigScale}");

                File.WriteAllText("output/rift/body-scale-verification.txt",
                    $"PASS: 기준 적(SwordsmanZombie_Idle_00) 타격 최종 배율 {firstScale:F4}(기대 1.0), 4배 크기 {bigScale:F4}(기대 3.0), 90도 단위 회전·무작위 크기 없음 검증.");
            }
            finally
            {
                effect.gameObject.SetActive(false);
                Object.DestroyImmediate(refInstance);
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
