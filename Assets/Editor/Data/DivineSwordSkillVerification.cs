using System;
using System.IO;
using System.Reflection;
using System.Linq;
using Nytherion.Core.Interfaces;
using Nytherion.Data.ScriptableObjects.Skill;
using Nytherion.GamePlay.Skills;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.Core.Managers;
using Nytherion.Data.ScriptableObjects.Player;
using UnityEditor.SceneManagement;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    public static class DivineSwordSkillVerification
    {
        public static void Verify(DivineSwordSkillData data)
        {
            Require(data.HasValidFrames && data.HasValidCastFrames && data.HasValidHitFrames && data.targetLayers.value != 0 &&
                data.skillPrefab.GetComponent<DivineSwordSkill>().skillData == data, "스킬·이미지·레이어 참조");
            for (int i = 0; i < 8; i++)
                Require(data.frames[i].rect == new Rect(i % 4 * 104, (1 - i / 4) * 112, 104, 112) &&
                    Vector2.Distance(data.frames[i].pivot, new Vector2(52.5f, 10.5f)) < 0.01f, "프레임 순서·공통 검 끝 피벗");
            for (int i = 0; i < 4; i++)
                Require(data.impactFrames[i].rect == new Rect(i * 104, 0, 104, 112) &&
                    Vector2.Distance(data.impactFrames[i].pivot, new Vector2(52.5f, 12f)) < 0.01f,
                    "타격 시트 4프레임 순서·공통 피벗");
            for (int i = 0; i < 6; i++)
                Require(data.hitFrames[i].rect == new Rect(i * 64, 0, 64, 64) &&
                    Vector2.Distance(data.hitFrames[i].pivot, new Vector2(32, 32)) < 0.01f, "적중 시트 6프레임 순서·중앙 피벗");
            Scene preview = EditorSceneManager.NewPreviewScene();
            try
            {
                Vector3 target = new Vector3(10000, -10000, 0);
                GameObject parent = Create("시전자", preview);
                GameObject root = Create("성검 검증", preview);
                root.transform.SetParent(parent.transform, false);
                DivineSwordImpact effect = root.AddComponent<DivineSwordImpact>();
                GameObject enemyObject = Create("피격 대상", preview);
                enemyObject.layer = LayerMask.NameToLayer("Enemy");
                enemyObject.transform.position = target;
                DivineSwordDamageProbe enemy = enemyObject.AddComponent<DivineSwordDamageProbe>();
                enemyObject.AddComponent<BoxCollider2D>();
                enemyObject.AddComponent<CircleCollider2D>().isTrigger = true;
                GameObject outside = Create("범위 밖 대상", preview);
                outside.layer = enemyObject.layer;
                outside.transform.position = target + Vector3.right * 20f;
                DivineSwordDamageProbe distant = outside.AddComponent<DivineSwordDamageProbe>();
                outside.AddComponent<BoxCollider2D>();
                Action<float> advance = delta => typeof(DivineSwordImpact).GetMethod("Advance", BindingFlags.NonPublic | BindingFlags.Instance)
                    .Invoke(effect, new object[] { delta });
                SpriteRenderer flash;
                float step = 1f / Mathf.Max(1f, data.framesPerSecond);
                effect.Begin(data, target, 20f, 1f, null);
                SpriteRenderer left = root.transform.Find("Sword0").GetComponent<SpriteRenderer>();
                SpriteRenderer middle = root.transform.Find("Sword1").GetComponent<SpriteRenderer>();
                SpriteRenderer right = root.transform.Find("Sword2").GetComponent<SpriteRenderer>();
                flash = root.transform.Find("ImpactFlash").GetComponent<SpriteRenderer>();
                Require(left.transform.up.x < 0 && right.transform.up.x > 0 && middle.transform.up == Vector3.up,
                    "왼쪽·가운데·오른쪽 부채꼴 방향");
                Require(middle.sortingOrder > left.sortingOrder && middle.sortingOrder > right.sortingOrder,
                    "가운데 검이 양옆 검보다 앞에 표시");
                Require(left.sprite == data.frames[0] && !flash.enabled && enemy.Count == 0, "1프레임 추락·무피해");
                float startDistance = Vector3.Distance(middle.transform.position, target);
                Require(Mathf.Abs(startDistance - data.fallDistance) < 0.01f &&
                    left.transform.position.x < target.x && right.transform.position.x > target.x &&
                    middle.transform.position.y > target.y, "세 검이 각 낙하 방향의 먼 위치에서 출발");
                foreach (SpriteRenderer blade in new[] { left, middle, right })
                    Require(Mathf.Abs(Vector3.Distance(blade.transform.position, target) - startDistance) < 0.01f,
                        "세 검의 추가 낙하 거리 일치");
                advance(step);
                Require(left.sprite == data.frames[1] && !flash.enabled && enemy.Count == 0, "2프레임 추락·무피해");
                Require(Vector3.Distance(middle.transform.position, target) < startDistance &&
                    Vector3.Distance(middle.transform.position, target) > 0.01f, "2프레임에 착탄점으로 접근");
                parent.transform.position = new Vector3(10, 20, 0);
                parent.transform.localScale = new Vector3(-2, 2, 1);
                advance(step);
                Require(left.sprite == data.frames[2] && flash.enabled && flash.sprite == data.impactFrames[0] &&
                    enemy.Count == 1 && enemy.TotalDamage == 20f,
                    "3프레임 섬광·다중 콜라이더 단일 타격");
                Require(distant.Count == 0, "범위 밖 피해 제외");
                foreach (SpriteRenderer blade in new[] { left, middle, right })
                    Require(Vector3.Distance(blade.transform.position, target) < 0.01f &&
                        Mathf.Abs(blade.transform.lossyScale.x - data.visualScale) < 0.01f, "시전자 이동·반전 후 공통 착탄점 유지");
                advance(step);
                Require(left.sprite == data.frames[3] && flash.enabled && flash.sprite == data.impactFrames[1] &&
                    left.color.a < 1f && enemy.Count == 1, "4프레임 타격 이미지·검 소멸 시작·추가 피해 없음");
                for (int frame = 4; frame <= 5; frame++)
                {
                    advance(step);
                    Require(left.sprite == data.frames[frame] && flash.enabled && flash.sprite == data.impactFrames[frame - 2] &&
                        enemy.Count == 1, "5~6프레임 타격 이미지 순차 재생·추가 피해 없음");
                }
                advance(step);
                Require(left.sprite == data.frames[6] && !flash.enabled && enemy.Count == 1, "7프레임 타격 이미지 해제");
                advance(step * 2f);
                Require(!root.activeSelf && !flash.enabled && enemy.Count == 1, "재생 종료 및 회수");
                effect.Begin(data, target, 7f, 1f, null);
                Require(!flash.enabled && left.color.a == 1f, "재사용 상태 초기화");
                advance(10f);
                Require(root.activeSelf && left.sprite == data.frames[2] && flash.enabled && enemy.Count == 2,
                    "큰 deltaTime에도 3프레임 표시·착탄 한 번");
                advance(10f);
                Require(!root.activeSelf && !flash.enabled && enemy.Count == 2, "큰 deltaTime 종료·중복 타격 방지");
                VerifyAutomatic(data, preview);
                VerifyActualEnemySprites(data, preview);
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
            File.WriteAllText(DivineSwordSkillSetup.Output + "/verification.txt",
                "PASS: 에셋 참조, 8프레임 순서, 검 끝 공통 피벗, 부채꼴 방향, 1~2프레임 무피해, " +
                "중앙 검 우선 표시, 3~6프레임 타격 이미지 순차 재생, 3프레임 단일 피해, 7프레임 타격 이미지 해제, " +
                "추가 낙하 거리·3방향 접근·착탄점 수렴, 범위 밖 제외, 4프레임 검 소멸, 위치 고정, 재사용, 큰 deltaTime 착탄.\n" +
                "PASS: 시전 10프레임·후광 8프레임 연결, 카메라 화면 내 주기별 최근접 적 재탐색, 6유닛 밖 화면 내 적 허용, " +
                "화면 밖·사망·감지 트리거·카메라 제외 레이어 차단, 카메라 이동·줌 반영, 대상 없는 지속 유지, 플레이어 이동·반전 시 중심 및 머리 위 추적, " +
                "시전 연출 종료·후광 반복, 지속 종료·장착 해제 정리·재시전 초기화, " +
                "추가 투사체별 동시 대상 수·부족한 대상 수 제한·다중 콜라이더 중복 제외·실제 이미지 하단 착탄 정렬.\n" +
                "PASS: 실제 허수아비 프리팹·개구리 프리팹 및 대기·점프·회복 프레임의 원본 알파 픽셀 하단과 착탄한 가운데 검 끝 일치.\n" +
                "PASS: 적중 6프레임 순차 재생·원본 알파 경계 중심 정렬·이동 추적·재사용 초기화·종료 회수.");
        }

        private static void VerifyAutomatic(DivineSwordSkillData source, Scene scene)
        {
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
            DivineSwordSkillData data = Object.Instantiate(source);
            try
            {
                data.duration = 3.2f;
                data.activationFps = 10f;
                data.strikeInterval = 1f;
                data.targetRadius = 6f;
                data.manaCost = 0;
                data.coolDown = 0;
                GameObject owner = Create("자동 타격 시전자", scene);
                owner.transform.position = new Vector3(20000, -20000, 0);
                SpriteRenderer body = owner.AddComponent<SpriteRenderer>();
                body.sprite = data.frames[0];
                DivineSwordSkill skill = owner.AddComponent<DivineSwordSkill>();
                skill.skillData = data;
                skill.caster = owner.transform;
                GameObject cameraObject = Create("성검 검증 카메라", scene);
                Camera camera = cameraObject.AddComponent<Camera>();
                camera.orthographic = true;
                camera.orthographicSize = 6f;
                camera.aspect = 2f;
                camera.cullingMask = data.targetLayers;
                camera.transform.position = owner.transform.position + Vector3.back * 10f;
                Action begin = () => typeof(DivineSwordSkill).GetMethod("BeginCast", flags).Invoke(skill, new object[] { camera });
                EnemyBase near = CreateTarget(scene, owner.transform.position + Vector3.right * 2f);
                EnemyBase far = CreateTarget(scene, owner.transform.position + Vector3.left * 4f);
                EnemyBase outside = CreateTarget(scene, owner.transform.position + Vector3.right * 20f);
                outside.gameObject.AddComponent<CircleCollider2D>().radius = 30f;
                Action<float> advance = delta => typeof(DivineSwordSkill).GetMethod("Advance", flags).Invoke(skill, new object[] { delta });
                var effectsField = typeof(DivineSwordSkill).GetField("effects", flags);
                var impacts = (System.Collections.Generic.List<DivineSwordImpact>)effectsField.GetValue(skill);
                begin();
                Require(skill.IsBuffActive && !skill.CanUse(), "카메라 기준 자동 시전·지속 중 중복 시전 방지");
                Require(impacts.Count == 0, "시전 즉시 공격하지 않고 첫 주기까지 대기");
                SpriteRenderer activation = owner.transform.Find("DivineSwordActivation").GetComponent<SpriteRenderer>();
                SpriteRenderer halo = owner.transform.Find("DivineSwordHalo").GetComponent<SpriteRenderer>();
                Require(activation.sprite == data.activationFrames[0] && halo.sprite == data.haloFrames[0] &&
                    activation.enabled && !halo.enabled && halo.transform.position.y > activation.transform.position.y,
                    "시전 이펙트 시작·후광 대기");
                Vector3 center = activation.transform.position;
                Vector3 haloPosition = halo.transform.position;
                owner.transform.position += Vector3.up;
                advance(0.5f);
                Require(impacts.Count == 0 && Vector3.Distance(activation.transform.position, center + Vector3.up) < 0.01f &&
                    Vector3.Distance(halo.transform.position, haloPosition + Vector3.up) < 0.01f,
                    "주기 전 추가 타격 없음·이동 중 이펙트 추적");
                Require(!halo.enabled && halo.sprite == data.haloFrames[0], "시전 중 후광 숨김·첫 프레임 대기");
                far.transform.position = owner.transform.position + Vector3.left;
                advance(0.4f);
                Require(activation.enabled && activation.sprite == data.activationFrames[9] && !halo.enabled,
                    "시전 마지막 프레임까지 후광 숨김");
                advance(0.1f);
                Require(impacts.Count == 1 && Vector3.Distance(impacts[0].transform.position, DivineSwordImpact.GetImpactPosition(far, data, 1f)) < 0.01f,
                    "1초 주기 후 이동한 최근접 적 재선택");
                Require(!activation.enabled && halo.enabled && halo.sprite == data.haloFrames[0],
                    "시전 애니메이션 종료 직후 후광 첫 프레임 시작");
                typeof(EnemyBase).GetProperty("isDead").GetSetMethod(true).Invoke(far, new object[] { true });
                near.transform.position = owner.transform.position + Vector3.right * 20f;
                advance(1f);
                Require(impacts.Count == 1 && skill.IsBuffActive && halo.enabled,
                    "사망·범위 밖·큰 감지 트리거 제외·대상 없어도 지속 유지");
                Require(halo.sprite == data.haloFrames[4], "후광 시작 시점 기준 반복 재생");
                near.transform.position = owner.transform.position + Vector3.right * 8f;
                advance(1f);
                Require(impacts.Count == 2 && Vector3.Distance(impacts[1].transform.position, DivineSwordImpact.GetImpactPosition(near, data, 1f)) < 0.01f,
                    "6유닛보다 멀어도 화면 안의 적은 다음 주기에 타격");
                Func<bool> hasTarget = () => (int)typeof(DivineSwordSkill).GetMethod("CollectTargets", flags).Invoke(skill, null) > 0;
                camera.cullingMask = 0;
                Require(!hasTarget(), "카메라가 제외한 적 레이어 차단");
                camera.cullingMask = data.targetLayers;
                camera.orthographicSize = 2f;
                Require(!hasTarget(), "카메라 줌으로 화면 밖이 된 적 제외");
                camera.orthographicSize = 6f;
                Require(hasTarget(), "카메라 줌 복구 시 적 재포함");
                camera.transform.position += Vector3.left * 40f;
                Require(!hasTarget(), "카메라 이동에 따른 탐색 영역 갱신");
                camera.transform.position -= Vector3.left * 40f;
                advance(0.21f);
                Require(!skill.IsBuffActive && !halo.enabled && !activation.enabled && impacts.Count == 2,
                    "지속 종료 시 추가 타격 중단 및 후광 해제");
                begin();
                Require(skill.IsBuffActive && halo.sprite == data.haloFrames[0] && !halo.enabled && activation.enabled, "재시전 연출 초기화·후광 대기");
                typeof(DivineSwordSkill).GetMethod("OnDisable", flags).Invoke(skill, null);
                Require(!skill.IsBuffActive && !halo.enabled && !activation.enabled && impacts.TrueForAll(item => !item.gameObject.activeSelf),
                    "장착 해제 시 자동 타격·후광·진행 중 검 회수");
                begin();
                Require(skill.IsBuffActive, "반전 추적 검증 시작");
                owner.transform.localScale = new Vector3(-2f, 2f, 1f);
                advance(0f);
                Require(Mathf.Abs(halo.transform.lossyScale.x - data.haloScale) < 0.01f &&
                    Mathf.Abs(activation.transform.lossyScale.x - data.activationScale) < 0.01f &&
                    halo.transform.position.y > activation.transform.position.y, "플레이어 크기·반전과 무관한 연출 크기 및 머리 위 유지");
                advance(10f);
                Require(!skill.IsBuffActive && !halo.enabled, "긴 프레임에 지속 종료·밀린 타격 폭주 방지");
                typeof(DivineSwordSkill).GetMethod("OnDisable", flags).Invoke(skill, null);
                PlayerManager player = owner.AddComponent<PlayerManager>();
                PlayerData playerData = ScriptableObject.CreateInstance<PlayerData>();
                try
                {
                    player.currentPlayerData = playerData;
                    playerData.extraProjectiles = 2.9f;
                    owner.transform.localScale = Vector3.one;
                    near.transform.position = owner.transform.position + Vector3.right * 2f;
                    far.transform.position = owner.transform.position + Vector3.left * 4f;
                    typeof(EnemyBase).GetProperty("isDead").GetSetMethod(true).Invoke(far, new object[] { false });
                    near.gameObject.AddComponent<CircleCollider2D>().isTrigger = true;
                    begin();
                    advance(1f);
                    Require(impacts.FindAll(item => item.gameObject.activeSelf).Count == 2,
                        "추가 투사체 2개라도 화면 안의 서로 다른 적 2명까지만 타격");
                    typeof(DivineSwordSkill).GetMethod("OnDisable", flags).Invoke(skill, null);
                    EnemyBase third = CreateTarget(scene, owner.transform.position + Vector3.right * 6f);
                    begin();
                    advance(1f);
                    Require(impacts.FindAll(item => item.gameObject.activeSelf).Count == 3,
                        "기본 1명과 추가 투사체 2개로 3명 동시 타격·중복 콜라이더 제외");
                    playerData.extraProjectiles = 0f;
                    int previousCount = impacts.FindAll(item => item.gameObject.activeSelf).Count;
                    advance(1f);
                    Require(impacts.FindAll(item => item.gameObject.activeSelf).Count == previousCount + 1, "기본 투사체일 때 주기마다 한 명 타격");
                    playerData.extraProjectiles = 1f;
                    previousCount = impacts.FindAll(item => item.gameObject.activeSelf).Count;
                    advance(1f);
                    Require(impacts.FindAll(item => item.gameObject.activeSelf).Count == previousCount + 2, "지속 중 투사체 수 변경을 다음 주기부터 반영");
                    VerifyFeet(data, third);
                    typeof(DivineSwordSkill).GetMethod("OnDisable", flags).Invoke(skill, null);
                    data.duration = 20f;
                    data.strikeInterval = 4f;
                    playerData.extraProjectiles = 0f;
                    begin();
                    Require(impacts.TrueForAll(item => !item.gameObject.activeSelf), "4초 간격 설정에서 시전 즉시 공격 없음");
                    advance(3.99f);
                    Require(impacts.TrueForAll(item => !item.gameObject.activeSelf), "시전 4초 전까지 공격 대기");
                    advance(0.01f);
                    Require(impacts.FindAll(item => item.gameObject.activeSelf).Count == 1, "시전 4초 뒤 첫 공격");
                    typeof(DivineSwordSkill).GetMethod("OnDisable", flags).Invoke(skill, null);
                }
                finally { Object.DestroyImmediate(playerData); }
            }
            finally { Object.DestroyImmediate(data); }
        }

        private static void VerifyFeet(DivineSwordSkillData data, EnemyBase enemy)
        {
            SpriteRenderer renderer = enemy.gameObject.AddComponent<SpriteRenderer>();
            renderer.sprite = data.frames[2];
            renderer.flipY = true;
            enemy.transform.localScale = new Vector3(-1.5f, 2f, 1f);
            typeof(EnemyBase).GetField("spriteRenderer", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(enemy, renderer);
            // 첫 호출로 픽셀 경계 읽기를 요청하고 완료된 실제 알파 경계를 검사합니다.
            DivineSwordImpact.GetImpactPosition(enemy, data, 1f);
            UnityEngine.Rendering.AsyncGPUReadback.WaitAllRequests();
            float expectedBottom = enemy.transform.position.y - (96f - 10.5f) / 32f * 2f;
            foreach (float size in new[] { 0.5f, 1f, 2f })
            {
                Vector3 impact = DivineSwordImpact.GetImpactPosition(enemy, data, size);
                float actualBottom = impact.y + ReadAlphaBounds(data.frames[2]).min.y * data.visualScale * size;
                Require(Mathf.Abs(actualBottom - expectedBottom) < 0.01f,
                    "투명 여백·적 반전·적 크기·이펙트 크기에 관계없이 실제 이미지 하단과 착탄 최하단 일치");
            }
        }

        private static void VerifyActualEnemySprites(DivineSwordSkillData source, Scene scene)
        {
            DivineSwordSkillData data = Object.Instantiate(source);
            data.targetLayers = 0;
            var results = new System.Collections.Generic.List<string>();
            try
            {
                foreach (string path in new[] { "Assets/Prefabs/Debug/TrainingDummy.prefab", "Assets/Prefabs/Characters/Enemies/Enemy_Frog.prefab" })
                {
                    GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    GameObject root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                    root.transform.position = new Vector3(30000, -30000, 0);
                    EnemyBase enemy = root.GetComponent<EnemyBase>();
                    SpriteRenderer body = enemy.BodyRenderer;
                    Require(body != null && body.sprite != null, "실제 적 프리팹 몸체 스프라이트 참조");
                    var sprites = new System.Collections.Generic.List<Sprite> { body.sprite };
                    if (path.Contains("Frog"))
                        foreach (string sheet in new[] { "Idle_2x1.png", "Jump_Full_22x1.png", "Recover_4x1.png" })
                            sprites.AddRange(AssetDatabase.LoadAllAssetsAtPath("Assets/Resources/Sprites/Monster/Frog/" + sheet).OfType<Sprite>());
                    GameObject visual = Create("실제 적 착탄 검증", scene);
                    DivineSwordImpact impact = visual.AddComponent<DivineSwordImpact>();
                    GameObject hitRoot = Create("실제 적 중심 적중 검증", scene);
                    hitRoot.transform.SetParent(visual.transform, false);
                    DivineSwordHitEffect hitEffect = hitRoot.AddComponent<DivineSwordHitEffect>();
                    foreach (Sprite sprite in sprites.Distinct())
                    {
                        body.sprite = sprite;
                        Require(data.TryGetSourceSpriteBounds(sprite, out _), "실제 적 프레임 원본 알파 경계 저장: " + sprite.name);
                        Bounds local = ReadAlphaBounds(sprite);
                        foreach (float scale in new[] { 0.5f, 1f, 2f })
                        {
                            root.transform.localScale = new Vector3(-scale, scale, 1f);
                            body.flipX = true;
                            Vector3 expected = body.transform.TransformPoint(new Vector3(-local.center.x, local.min.y, 0f));
                            impact.Begin(data, enemy.transform.position, 0f, scale, null, enemy);
                            typeof(DivineSwordImpact).GetMethod("Advance", BindingFlags.NonPublic | BindingFlags.Instance)
                                .Invoke(impact, new object[] { 2f / data.framesPerSecond });
                            Transform blade = visual.transform.Find("Sword1");
                            float tipY = blade.TransformPoint(new Vector3(0f, ReadAlphaBounds(data.frames[2]).min.y, 0f)).y;
                            Require(Mathf.Abs(tipY - expected.y) < 0.005f,
                                path + "/" + sprite.name + " 실제 픽셀 최하단과 가운데 검 끝 정렬: " + (tipY - expected.y));
                            hitEffect.Play(data, enemy, scale);
                            Vector3 center = local.center;
                            if (body.flipX) center.x = -center.x;
                            if (body.flipY) center.y = -center.y;
                            Require(Vector3.Distance(hitRoot.transform.position, body.transform.TransformPoint(center)) < 0.005f,
                                path + "/" + sprite.name + " 실제 알파 경계 중심에 적중 이펙트 정렬");
                            SpriteRenderer hitRenderer = hitRoot.GetComponent<SpriteRenderer>();
                            Require(hitRenderer.sprite == data.hitFrames[0] && hitRenderer.enabled, "적중 이펙트 첫 프레임·재사용 초기화");
                            Action<float> advanceHit = delta => typeof(DivineSwordHitEffect).GetMethod("Advance", BindingFlags.NonPublic | BindingFlags.Instance)
                                .Invoke(hitEffect, new object[] { delta });
                            root.transform.position += Vector3.up;
                            advanceHit(0f);
                            Require(Vector3.Distance(hitRoot.transform.position, body.transform.TransformPoint(center)) < 0.005f,
                                "적중 이펙트 이동 중 실제 이미지 중심 추적");
                            root.transform.position -= Vector3.up;
                            for (int frame = 1; frame < 6; frame++)
                            {
                                advanceHit(1f / data.hitFps);
                                Require(hitRenderer.sprite == data.hitFrames[frame], "적중 6프레임 순차 재생");
                            }
                            advanceHit(1f / data.hitFps);
                            Require(!hitRoot.activeSelf && !hitRenderer.enabled, "적중 이펙트 재생 종료 및 회수");
                        }
                    }
                    hitEffect.Play(data, enemy, 1f);
                    Vector3 lastHitPosition = hitRoot.transform.position;
                    typeof(EnemyBase).GetProperty("isDead").GetSetMethod(true).Invoke(enemy, new object[] { true });
                    root.transform.position += Vector3.right * 3f;
                    typeof(DivineSwordHitEffect).GetMethod("Advance", BindingFlags.NonPublic | BindingFlags.Instance)
                        .Invoke(hitEffect, new object[] { 0f });
                    Require(Vector3.Distance(hitRoot.transform.position, lastHitPosition) < 0.005f,
                        "사망 후에는 마지막 실제 이미지 중심에서 재생 유지");
                    typeof(EnemyBase).GetProperty("isDead").GetSetMethod(true).Invoke(enemy, new object[] { false });
                    root.transform.position -= Vector3.right * 3f;
                    hitRoot.SetActive(false);

                    float hitFps = data.hitFps;
                    data.hitFps = 2f;
                    impact.Begin(data, enemy.transform.position, 0f, 1f, null, enemy);
                    typeof(DivineSwordImpact).GetMethod("PlayHit", BindingFlags.NonPublic | BindingFlags.Instance)
                        .Invoke(impact, new object[] { enemy });
                    typeof(DivineSwordImpact).GetMethod("Advance", BindingFlags.NonPublic | BindingFlags.Instance)
                        .Invoke(impact, new object[] { 10f });
                    typeof(DivineSwordImpact).GetMethod("Advance", BindingFlags.NonPublic | BindingFlags.Instance)
                        .Invoke(impact, new object[] { 10f });
                    Require(visual.activeSelf && !visual.transform.Find("Sword1").GetComponent<SpriteRenderer>().enabled,
                        "검 소멸 후에도 긴 적중 애니메이션은 끝까지 유지");
                    DivineSwordHitEffect ownedHit = visual.GetComponentsInChildren<DivineSwordHitEffect>(true)
                        .First(effect => effect != hitEffect);
                    typeof(DivineSwordHitEffect).GetMethod("Advance", BindingFlags.NonPublic | BindingFlags.Instance)
                        .Invoke(ownedHit, new object[] { 10f });
                    typeof(DivineSwordImpact).GetMethod("Advance", BindingFlags.NonPublic | BindingFlags.Instance)
                        .Invoke(impact, new object[] { 0f });
                    Require(!visual.activeSelf, "적중 재생 종료 후 검 인스턴스 회수");
                    data.hitFps = hitFps;
                    results.Add(path + ": " + sprites.Distinct().Count() + "개 프레임, 0.5/1/2 배율 및 좌우 반전 PASS");
                }
                File.WriteAllLines(DivineSwordSkillSetup.Output + "/actual-enemy-alignment.txt", results);
            }
            finally { Object.DestroyImmediate(data); }
        }

        private static Bounds ReadAlphaBounds(Sprite sprite)
        {
            Texture2D texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                texture.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(sprite)));
                Rect rect = sprite.rect;
                Color[] pixels = texture.GetPixels((int)rect.x, (int)rect.y, (int)rect.width, (int)rect.height);
                int minX = (int)rect.width, minY = (int)rect.height, maxX = -1, maxY = -1;
                for (int y = 0; y < (int)rect.height; y++)
                for (int x = 0; x < (int)rect.width; x++)
                    if (pixels[y * (int)rect.width + x].a > 0f)
                    {
                        minX = Mathf.Min(minX, x); minY = Mathf.Min(minY, y);
                        maxX = Mathf.Max(maxX, x); maxY = Mathf.Max(maxY, y);
                    }
                Require(maxX >= minX && maxY >= minY, "원본 스프라이트 알파 픽셀 존재");
                Vector3 minimum = ((Vector3)new Vector2(minX, minY) - (Vector3)sprite.pivot) / sprite.pixelsPerUnit;
                Vector3 maximum = ((Vector3)new Vector2(maxX + 1, maxY + 1) - (Vector3)sprite.pivot) / sprite.pixelsPerUnit;
                return new Bounds((minimum + maximum) * 0.5f, maximum - minimum);
            }
            finally { Object.DestroyImmediate(texture); }
        }

        private static EnemyBase CreateTarget(Scene scene, Vector3 position)
        {
            GameObject root = Create("자동 타격 대상", scene);
            root.layer = LayerMask.NameToLayer("Enemy");
            root.transform.position = position;
            root.AddComponent<BoxCollider2D>();
            return root.AddComponent<EnemyBase>();
        }

        private static GameObject Create(string name, Scene scene)
        {
            GameObject root = new GameObject(name);
            SceneManager.MoveGameObjectToScene(root, scene);
            return root;
        }

        private static void Require(bool result, string message)
        {
            if (!result) throw new InvalidOperationException("성검 검증 실패: " + message);
        }
    }

    public sealed class DivineSwordDamageProbe : MonoBehaviour, IDamageable
    {
        public int Count { get; private set; }
        public float TotalDamage { get; private set; }
        public void TakeDamage(float amount, bool isChain = false) { Count++; TotalDamage += amount; }
    }
}
