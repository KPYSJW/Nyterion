using System;
using System.IO;
using System.Reflection;
using Nytherion.Data.ScriptableObjects.Skill;
using Nytherion.Data.ScriptableObjects.Gacha;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.GamePlay.Combat;
using Nytherion.GamePlay.Skills;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    public static class ShieldBashSkillVerification
    {
        private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;

        public static void Verify(ShieldBashSkillData source)
        {
            Check(source.HasValidFrames && source.skillPrefab.GetComponent<ShieldBashSkill>().skillData == source,
                "프레임 또는 스킬 프리팹 참조가 누락됐습니다.");
            for (int i = 0; i < 7; i++)
            {
                Check(source.shieldFrames[i].rect.x == i * 40,
                    "프레임 순서가 다릅니다.");
            }
            for (int i = 0; i < 5; i++)
                Check(source.bashFrames[i].rect.x == i * 72 && source.smokeFrames[i].rect.x == i * 72,
                    "빛 또는 연기 프레임 순서가 다릅니다.");
            const string dataRoot = "Assets/Nytherion/Data/ScriptableObjects/";
            Check(AssetDatabase.LoadAssetAtPath<SkillDatabaseSO>(dataRoot + "Skill/SkillDatabaseSO.asset").allSkills.Contains(source),
                "스킬 데이터베이스 등록 누락");
            Check(AssetDatabase.LoadAssetAtPath<GachaPoolSO>(dataRoot + "Gacha/GachaPool/Skill/SkillGachaPool.asset")
                .items.Exists(item => item.item == source), "스킬 가챠 등록 누락");
            foreach (string name in new[] { "Boss_Knight", "Boss_Witch", "Boss_DemonSlime", "Boss_GameMaster" })
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Characters/Enemies/" + name + ".prefab");
                Check(prefab != null && ShieldBashSkill.IsBoss(prefab.GetComponent<EnemyBase>()), "보스 식별 누락: " + name);
            }
            Scene preview = EditorSceneManager.NewPreviewScene();
            ShieldBashSkillData data = Object.Instantiate(source);
            AnimatorController animation = new AnimatorController();
            animation.AddLayer("Base Layer");
            animation.layers[0].stateMachine.AddState("Idle");
            try
            {
                Vector2 center = new Vector2(15000f, 15000f);
                GameObject player = Create("ShieldBashPlayerProbe", preview, center);
                Rigidbody2D body = player.AddComponent<Rigidbody2D>();
                body.gravityScale = 0f;
                body.constraints = RigidbodyConstraints2D.FreezeRotation;
                player.AddComponent<BoxCollider2D>().size = Vector2.one * 0.4f;
                player.AddComponent<SpriteRenderer>();
                Animator animator = player.AddComponent<Animator>();
                animator.runtimeAnimatorController = animation;
                PlayerController controller = player.AddComponent<PlayerController>();
                Set(controller, "animator", animator);
                Set(controller, "rb", body);
                GameObject skillRoot = Create("ShieldBashSkillProbe", preview, center);
                skillRoot.transform.SetParent(player.transform, false);
                ShieldBashSkill skill = skillRoot.AddComponent<ShieldBashSkill>();
                skill.skillData = data;
                skill.caster = player.transform;
                GameObject aim = Create("Aim", preview, center);
                skill.firePoint = aim.transform;

                Action reset = () =>
                {
                    Call(skill, "Cancel");
                    body.position = center;
                    player.transform.position = center;
                    aim.transform.rotation = Quaternion.identity;
                    Physics2D.SyncTransforms();
                };
                Action start = () => Call(skill, "Activate");
                Action<float> step = dt => Call(skill, "Advance", dt);
                Func<SpriteRenderer> shield = () => Get<SpriteRenderer>(skill, "shield");
                Func<SpriteRenderer> bash = () => Get<SpriteRenderer>(skill, "bash");
                Func<SpriteRenderer> smoke = () => Get<SpriteRenderer>(skill, "smoke");
                float frame = 1f / data.framesPerSecond;

                start();
                Check(controller.IsDashing && !skill.CanUse(), "시전 중 이동 제어 또는 재시전 차단 실패");
                Check(shield().sprite == data.shieldFrames[0] && !bash().enabled, "소환 1프레임 실패");
                step(frame + 0.0001f);
                Check(shield().sprite == data.shieldFrames[1], "소환 2프레임 실패");
                step(frame);
                Check(shield().sprite == data.shieldFrames[2] && body.position == center, "소환 3프레임 또는 준비 중 이동 오류");
                step(frame);
                Check(bash().sprite == data.bashFrames[0] && shield().sprite == data.shieldFrames[2] && !smoke().enabled,
                    "돌진 시작·실드 유지 또는 연기 시작 시점 오류");
                step(frame);
                Check(bash().sprite == data.bashFrames[1] && shield().sprite == data.shieldFrames[2], "돌진 2프레임 유지 오류");
                step(frame);
                Check(bash().sprite == data.bashFrames[2] && shield().sprite == data.shieldFrames[3] && !controller.IsDashing,
                    "배쉬 3프레임에 돌진 종료·실드 파괴가 시작되지 않았습니다.");
                Check(Mathf.Abs(body.position.x - center.x - data.range) < 0.01f, "돌진 거리가 다릅니다.");
                Check(smoke().enabled && smoke().sprite == data.smokeFrames[0] &&
                    Vector3.Dot(smoke().transform.right, Vector3.right) < -0.99f && smoke().flipY &&
                    !bash().flipY && Vector3.Dot(bash().transform.right, Vector3.right) > 0.99f,
                    "연기 반대 방향·빛 진행 방향·상하 보정 오류");
                Check(smoke().sortingOrder < shield().sortingOrder, "바닥 연기 그리기 순서 오류");
                Vector3 groundAnchor = smoke().transform.position;
                Vector3 lightAnchor = bash().transform.position;
                player.transform.position += Vector3.up * 2f;
                body.position = player.transform.position;
                Call(skill, "UpdateVisual");
                Check(smoke().transform.position == groundAnchor &&
                    Vector3.Distance(bash().transform.position, lightAnchor + Vector3.up * 2f) < 0.01f,
                    "바닥 연기 위치 고정 또는 실드 빛 추적 실패");
                for (int i = 4; i < 7; i++) { step(frame); Check(shield().sprite == data.shieldFrames[i], "실드 파괴 순서 오류"); }
                step(frame);
                Check(!shield().enabled && !bash().enabled && smoke().enabled && smoke().sprite == data.smokeFrames[4],
                    "실드 파괴 후 연기 마지막 프레임 유지 실패");
                body.velocity = Vector2.up;
                step(frame);
                Check(!Get<bool>(skill, "running") && !bash().enabled && !smoke().enabled && body.velocity == Vector2.up,
                    "마지막 프레임 후 정리 또는 이동 복귀 후 속도 보존 실패");

                reset();
                ShieldBashEnemyProbe enemy = Enemy(preview, center + Vector2.right, false);
                CircleCollider2D detection = enemy.gameObject.AddComponent<CircleCollider2D>();
                detection.isTrigger = true;
                detection.radius = 10f;
                start();
                step(data.OpeningDuration);
                Check(enemy.Hits == 0, "소환 중 피해 발생");
                for (int i = 0; i < 8; i++) step(data.DashDuration / 8f);
                Check(enemy.Hits == 1 && Mathf.Approximately(enemy.Damage, data.damage), "피해 중복 또는 누락");
                Check(enemy.transform.position.x > center.x + 1.5f &&
                    !enemy.GetComponent<EnemyMovementLock>().IsLocked, "넉백 또는 종료 후 이동 제어 복원 실패");
                enemy.gameObject.SetActive(false);

                reset();
                ShieldBashEnemyProbe boss = Enemy(preview, center + Vector2.right * 1.5f, true);
                Vector3 bossPosition = boss.transform.position;
                start();
                for (int i = 0; i < 10; i++) step(data.OpeningDuration / 10f);
                for (int i = 0; i < 10; i++) step(data.DashDuration / 10f);
                Check(boss.Hits == 1 && boss.transform.position == bossPosition &&
                    boss.GetComponent<EnemyMovementLock>() == null && body.position.x < center.x + 1.2f,
                    "보스 단일 피해·밀림 면역·통과 차단 실패");
                Check(bash().sprite == data.bashFrames[2] && shield().sprite == data.shieldFrames[3], "보스 충돌 후 연출 중단");
                boss.gameObject.SetActive(false);

                reset();
                GameObject wall = Create("WallProbe", preview, center + Vector2.right * 1.5f);
                wall.layer = LayerMask.NameToLayer("Wall");
                wall.AddComponent<BoxCollider2D>().size = new Vector2(0.2f, 3f);
                ShieldBashEnemyProbe behindWall = Enemy(preview, center + Vector2.right * 2f, false);
                start();
                step(data.OpeningDuration + data.DashDuration + 0.0001f);
                Check(body.position.x < center.x + 1.2f && behindWall.Hits == 0, "큰 시간 간격의 벽 관통 또는 벽 뒤 피해");
                wall.SetActive(false);
                behindWall.gameObject.SetActive(false);

                reset();
                ShieldBashEnemyProbe bound = Enemy(preview, center + Vector2.right, false);
                EnemyMovementLock binding = bound.gameObject.AddComponent<EnemyMovementLock>();
                object otherSource = new object();
                binding.Acquire(otherSource);
                Vector3 anchor = bound.transform.position;
                start();
                step(data.OpeningDuration + frame);
                Check(bound.transform.position == anchor && binding.IsLocked && bound.Hits == 1, "다른 속박을 덮어썼습니다.");
                skill.gameObject.SetActive(false);
                // 편집 모드에서는 일반 MonoBehaviour의 비활성 콜백을 직접 실행합니다.
                Call(skill, "OnDisable");
                Check(!controller.IsDashing && binding.IsLocked && !shield().enabled && body.velocity == Vector2.zero,
                    "장착 해제 정리 또는 다른 속박 보존 실패");
                binding.Release(otherSource);
                Check(!binding.IsLocked, "속박 해제 실패");
                bound.gameObject.SetActive(false);
                skill.gameObject.SetActive(true);

                reset();
                aim.transform.rotation = Quaternion.Euler(0f, 0f, 180f);
                start();
                step(data.OpeningDuration + data.DashDuration + 0.0001f);
                Check(Vector3.Dot(smoke().transform.right, Vector3.right) > 0.99f && !smoke().flipY &&
                    Vector3.Dot(bash().transform.right, Vector3.right) < -0.99f && bash().flipY,
                    "왼쪽 돌진의 연기·빛 반전 오류");
                Call(skill, "OnDisable");
                Check(!smoke().enabled, "연기 비활성 정리 실패");

                reset();
                ShieldBashEnemyProbe touchingBoss = Enemy(preview, center + Vector2.right * data.shieldOffset, true);
                start();
                step(data.OpeningDuration + data.DashDuration + 0.0001f);
                Check(Vector2.Distance(body.position, center) < 0.001f && touchingBoss.Hits == 1,
                    "이미 접촉한 보스를 통과했습니다.");
                touchingBoss.gameObject.SetActive(false);

                reset();
                aim.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
                start();
                step(data.OpeningDuration + data.DashDuration + 0.0001f);
                Check(Mathf.Abs(body.position.y - center.y - data.range) < 0.01f &&
                    Mathf.Abs(body.position.x - center.x) < 0.01f, "공격 방향 돌진 실패");
                reset();
                start();
                controller.ChangeState(new IdleState());
                Check(!controller.IsDashing && !Get<bool>(skill, "running"), "외부 상태 전환 후 정리 실패");

                SpriteRenderer playerVisual = player.GetComponent<SpriteRenderer>();
                playerVisual.sprite = Array.Find(data.sourceOutlines,
                    entry => AssetDatabase.GetAssetPath(entry.sprite).Contains("/Characters/Player/")).sprite;
                Check(playerVisual.sprite != null, "플레이어 원본 픽셀 외곽 누락");
                foreach (float scale in new[] { 0.5f, 1f, 2f })
                foreach (float angle in new[] { 0f, 45f, 90f, 135f, 180f, -90f })
                {
                    reset();
                    player.transform.localScale = new Vector3(-scale, scale, 1f);
                    playerVisual.flipX = true;
                    aim.transform.rotation = Quaternion.Euler(0f, 0f, angle);
                    start();
                    for (int i = 0; i < 3; i++)
                    {
                        Set(skill, "elapsed", i * frame + 0.0001f);
                        Call(skill, "UpdateVisual");
                        Vector3 expected = player.transform.position + aim.transform.right * data.shieldOffset;
                        Check(Vector3.Distance(shield().transform.position, expected) < 0.01f &&
                            Vector3.Distance(bash().transform.position, expected) < 0.01f,
                            "소환 프레임의 방패·빛 원래 위치 복원 실패");
                    }
                    step(data.DashDuration + frame + 0.0001f);
                    // 편집 모드에서는 물리 시뮬레이션 대신 돌진 후 몸체 위치를 렌더러에 반영합니다.
                    player.transform.position = body.position;
                    Call(skill, "UpdateVisual");
                    float groundY = ReadPixelBottom(playerVisual);
                    Vector3 smokeOrigin = Get<Vector3>(skill, "smokePosition");
                    Check(Mathf.Abs(smokeOrigin.y - groundY) < 0.01f, "흙먼지 발생점의 발밑 정렬 실패");
                    for (int i = 0; i < 5; i++)
                    {
                        Set(skill, "elapsed", data.OpeningDuration + data.DashDuration + i * frame + 0.0001f);
                        Call(skill, "UpdateVisual");
                        if (shield().enabled)
                        {
                            Vector3 expected = player.transform.position + aim.transform.right * data.shieldOffset;
                            Check(Vector3.Distance(shield().transform.position, expected) < 0.01f &&
                                Vector3.Distance(bash().transform.position, expected) < 0.01f,
                                "유지·파괴 프레임의 방패·빛 원래 위치 복원 실패");
                        }
                        Check(Vector3.Distance(smoke().transform.position, smokeOrigin) < 0.01f,
                            $"흙먼지 발생점 고정 실패: 각도 {angle}, 배율 {scale}, 프레임 {i}");
                        Vector3 smokeAxis = smoke().transform.right;
                        Check(Vector3.Dot(smokeAxis, -aim.transform.right) > 0.99f,
                            "상하·대각선 조준의 연기 진행 방향 오류");
                        player.transform.position += Vector3.up * 0.25f;
                    }
                    Call(skill, "Cancel");
                }
                player.transform.localScale = Vector3.one;

                File.WriteAllText(ShieldBashSkillSetup.Output + "/verification.txt",
                    "PASS Unity 컴파일·실드 7프레임 및 빛·연기 각 5프레임 순서·스킬 프리팹 및 데이터 참조\n" +
                    "PASS 빛은 실드에서 진행 방향·연기는 종료 지점 바닥에서 반대 방향·좌우 상하 보정·바닥 위치 고정·빛 추적·연기 종료 및 비활성 정리\n" +
                    "PASS 방패·빛 원래 위치 유지·원본 알파 픽셀 기준 연기 발생점만 발밑 고정·상하 이동 반대 방향 유지: 전 프레임, 6방향·0.5/1/2배·부모 및 스프라이트 반전\n" +
                    "PASS 소환 1~3·돌진 중 실드 3 유지·배쉬 3에서 이동 종료 및 실드 4~7 파괴·배쉬 잔상 종료\n" +
                    "PASS 돌진 거리·공격 방향·소환 중 무피해·다중 콜라이더 단일 피해·일반 적 넉백\n" +
                    "PASS 보스 피해·밀림 면역·이동 차단 후 연출 지속·벽 관통 및 벽 뒤 피해 차단·큰 시간 간격\n" +
                    "PASS 실제 보스 프리팹 4종 식별·초기 보스 접촉·스킬 데이터베이스 및 가챠 등록\n" +
                    "PASS 다른 속박 보존·이동 제약 복원·재사용·재시전 차단·장착 해제 및 외부 상태 전환 정리·잔상 종료 후 이동 속도 보존\n");
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(preview);
                Object.DestroyImmediate(data);
                Object.DestroyImmediate(animation);
            }
        }

        private static float ReadPixelBottom(SpriteRenderer renderer)
        {
            Sprite sprite = renderer.sprite;
            Texture2D texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                texture.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(sprite)));
                Rect rect = sprite.rect;
                float ratioX = (float)texture.width / sprite.texture.width;
                float ratioY = (float)texture.height / sprite.texture.height;
                int width = Mathf.RoundToInt(rect.width * ratioX), height = Mathf.RoundToInt(rect.height * ratioY);
                Color[] pixels = texture.GetPixels(Mathf.RoundToInt(rect.x * ratioX), Mathf.RoundToInt(rect.y * ratioY), width, height);
                float bottom = float.PositiveInfinity;
                for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    if (pixels[y * width + x].a <= 0f) continue;
                    for (int corner = 0; corner < 4; corner++)
                    {
                        Vector2 point = new Vector2(((x + corner % 2) / ratioX - sprite.pivot.x) / sprite.pixelsPerUnit,
                            ((y + corner / 2) / ratioY - sprite.pivot.y) / sprite.pixelsPerUnit);
                        if (renderer.flipX) point.x = -point.x;
                        if (renderer.flipY) point.y = -point.y;
                        bottom = Mathf.Min(bottom, renderer.transform.TransformPoint(point).y);
                    }
                }
                return bottom;
            }
            finally { Object.DestroyImmediate(texture); }
        }

        private static ShieldBashEnemyProbe Enemy(Scene scene, Vector2 position, bool boss)
        {
            GameObject root = Create(boss ? "BossProbe" : "EnemyProbe", scene, position);
            root.layer = LayerMask.NameToLayer("Enemy");
            root.AddComponent<BoxCollider2D>().size = Vector2.one * 0.4f;
            root.AddComponent<BoxCollider2D>().size = Vector2.one * 0.35f;
            ShieldBashEnemyProbe enemy = root.AddComponent<ShieldBashEnemyProbe>();
            if (boss) root.AddComponent<BossKnightCombatBehavior>();
            return enemy;
        }

        private static GameObject Create(string name, Scene scene, Vector2 position)
        {
            GameObject root = new GameObject(name);
            SceneManager.MoveGameObjectToScene(root, scene);
            root.transform.position = position;
            return root;
        }
        private static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
        private static T Get<T>(object target, string name) => (T)target.GetType().GetField(name, Private).GetValue(target);
        private static void Set(object target, string name, object value) => target.GetType().GetField(name, Private).SetValue(target, value);
        private static void Call(object target, string name, params object[] args) => target.GetType().GetMethod(name, Private).Invoke(target, args);
    }

    public sealed class ShieldBashEnemyProbe : EnemyBase
    {
        public int Hits { get; private set; }
        public float Damage { get; private set; }
        protected override bool HasUnlimitedHealth => true;
        protected override float ModifyIncomingDamage(float damage, Vector2? hitPoint)
        {
            Hits++;
            Damage += damage;
            return damage;
        }
    }
}
