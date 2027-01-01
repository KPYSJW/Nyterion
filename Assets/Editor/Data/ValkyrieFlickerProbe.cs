using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Nytherion.Core.Managers;
using Nytherion.Data.ScriptableObjects.Player;
using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.GamePlay;
using Nytherion.GamePlay.Characters.Player;
using Nytherion.GamePlay.Combat;
using Nytherion.Gameplay.Relics.Modules;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Experimental.Rendering.Universal;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    /// <summary>
    /// 발키리 발사 이펙트 깜빡임 원인 조사를 위한 비파괴 재현 프로브입니다.
    /// 실제 프리팹·에셋·오브젝트 풀·카메라·URP 2D 렌더러를 임시 Additive 씬(원점 20000,20000)에 구성해
    /// 프레임별 상태와 실제 렌더 캡처를 수집합니다. 게임 코드·에셋은 수정하지 않습니다.
    /// </summary>
    [InitializeOnLoad]
    public static class ValkyrieFlickerProbe
    {
        private const string OutputDir = "output/valkyrie_flicker";
        private const string RequestFile = OutputDir + "/probe.request";
        private const string StatusFile = OutputDir + "/probe_status.txt";

        private static readonly Vector3 IsolatedOrigin = new Vector3(20000f, 20000f, 0f);

        private const string PlayerPrefabPath = "Assets/Prefabs/Gameplay/Characters/Player/Player.prefab";
        private const string PlayerDataPath = "Assets/Nytherion/Data/ScriptableObjects/Player/Palyer.asset";
        private const string ValkyriePrefabPath = "Assets/Prefabs/Gameplay/Combat/Weapons/Generated/Valkyrie.prefab";
        private const string ValkyrieDataPath = "Assets/Nytherion/Data/ScriptableObjects/Weapons/Valkyrie.asset";
        private const string MainCameraPrefabPath = "Assets/Prefabs/Infrastructure/Managers/Main Camera.prefab";

        private const string RotaryRelicPath = "Assets/Nytherion/Data/ScriptableObjects/Relics/CombatUtility/DroneRotaryBarrel.asset";
        private const string PlasmaRelicPath = "Assets/Nytherion/Data/ScriptableObjects/Relics/CombatUtility/DronePlasmaMagazine.asset";
        private const string BurstRelicPath = "Assets/Nytherion/Data/ScriptableObjects/Relics/CombatUtility/DroneBurstFeeder.asset";
        private const string ShieldRelicPath = "Assets/Nytherion/Data/ScriptableObjects/Relics/CombatUtility/DroneShieldCore.asset";
        private const string ThrusterRelicPath = "Assets/Nytherion/Data/ScriptableObjects/Relics/CombatUtility/DroneThruster.asset";

        private static readonly float[] TestAngles = { 0f, 10f, 16f, 20f, 24f, 27f, 28f, 29f, 32f };
        private static readonly float[] TestDistances = { 1f, 5f };
        private static readonly int[] TestFps = { 60, 144 };
        private static readonly Vector2[] MoveDirections =
        {
            Vector2.zero,
            Vector2.right,
            new Vector2(1f, 1f).normalized,
            Vector2.up,
            new Vector2(-1f, 1f).normalized,
            Vector2.left,
            new Vector2(-1f, -1f).normalized,
            Vector2.down,
            new Vector2(1f, -1f).normalized
        };
        private static readonly string[] MoveDirNames = { "Idle", "E", "NE", "N", "NW", "W", "SW", "S", "SE" };
        private static readonly string[] SymmetryNames = { "RightUp", "RightDown", "LeftUp", "LeftDown" };

        private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
        private const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        private static readonly FieldInfo WeaponLastAttackTimeField = typeof(WeaponBase).GetField("lastAttackTime", PrivateInstance);
        private static readonly FieldInfo ValkyrieTimeSinceRotaryField = typeof(ValkyrieWeapon).GetField("timeSinceLastRotaryShot", PrivateInstance);
        private static readonly FieldInfo ValkyrieRotarySpinProgressField = typeof(ValkyrieWeapon).GetField("rotarySpinProgress", PrivateInstance);
        private static readonly FieldInfo ValkyrieNextFireLeftField = typeof(ValkyrieWeapon).GetField("nextFireLeft", PrivateInstance);
        private static readonly FieldInfo ValkyrieLastFiredLeftField = typeof(ValkyrieWeapon).GetField("lastFiredLeft", PrivateInstance);
        private static readonly FieldInfo ValkyrieBurstShotsField = typeof(ValkyrieWeapon).GetField("pendingBurstShots", PrivateInstance);
        private static readonly FieldInfo ValkyrieBurstTimerField = typeof(ValkyrieWeapon).GetField("burstShotTimer", PrivateInstance);
        private static readonly FieldInfo ValkyrieBurstTargetField = typeof(ValkyrieWeapon).GetField("burstTargetPosition", PrivateInstance);

        private static readonly FieldInfo FlashPlayingField = typeof(SpriteMuzzleFlashEffect).GetField("playing", PrivateInstance);
        private static readonly FieldInfo FlashElapsedField = typeof(SpriteMuzzleFlashEffect).GetField("elapsed", PrivateInstance);
        private static readonly FieldInfo FlashSpawnFrameField = typeof(SpriteMuzzleFlashEffect).GetField("spawnFrame", PrivateInstance);
        private static readonly FieldInfo FlashMuzzleField = typeof(SpriteMuzzleFlashEffect).GetField("muzzle", PrivateInstance);
        private static readonly FieldInfo FlashHasMuzzleField = typeof(SpriteMuzzleFlashEffect).GetField("hasMuzzle", PrivateInstance);
        private static readonly FieldInfo FlashAnimatorField = typeof(SpriteMuzzleFlashEffect).GetField("effectAnimator", PrivateInstance);
        private static readonly MethodInfo FlashFollowMuzzleMethod = typeof(SpriteMuzzleFlashEffect).GetMethod("FollowMuzzle", PrivateInstance);
        private static readonly MethodInfo FlashReturnEffectMethod = typeof(SpriteMuzzleFlashEffect).GetMethod("ReturnEffect", PrivateInstance);

        private static readonly FieldInfo CombatWeaponPointField = typeof(PlayerCombat).GetField("weaponPoint", PrivateInstance);
        private static readonly FieldInfo CombatMeleePointField = typeof(PlayerCombat).GetField("meleeWeaponPoint", PrivateInstance);
        private static readonly MethodInfo CombatUpdateSortingMethod = typeof(PlayerCombat).GetMethod("UpdateWeaponSortingOrder", PrivateInstance);
        private static readonly MethodInfo SortingSyncLateUpdateMethod = typeof(WeaponSortingOrderSync).GetMethod("LateUpdate", PrivateInstance);
        private static readonly MethodInfo RuntimeSyncShieldMethod = typeof(ValkyrieRelicRuntime).GetMethod("SyncShieldVfxTransform", PrivateInstance);

        private static readonly FieldInfo FollowCamTargetField = typeof(FollowCamera).GetField("target", PrivateInstance);
        private static readonly FieldInfo FollowCamVelocityField = typeof(FollowCamera).GetField("velocity", PrivateInstance);

        private static readonly FieldInfo CollisionPiercingField = typeof(CollisionObject).GetField("piercingModifier", PrivateInstance);
        private static readonly FieldInfo CollisionBounceField = typeof(CollisionObject).GetField("bounceModifier", PrivateInstance);
        private static readonly FieldInfo CollisionReturnedField = typeof(CollisionObject).GetField("hasReturnedToPool", PrivateInstance);

        private struct BuildConfig
        {
            public string Name;
            public bool Gatling;
            public bool Plasma;
            public bool Burst;
            public bool Shield;
            public bool Thruster;
        }

        private class FlashTrack
        {
            public SpriteMuzzleFlashEffect Effect;
            public SpriteRenderer Renderer;
            public Animator Animator;
            public int InstanceId;
            public int SpawnSimFrame;
            public string MuzzleSide;
            public Vector3 PrevPos;
            public float PrevAngle;
            public bool PrevFlipY;
            public int PrevOrder;
            public float LastElapsed;
        }

        private class ProjTrack
        {
            public GameObject Obj;
            public CollisionObject Col;
            public Animator Anim;
            public ValkyrieProjectileSortingOrder SortingOrderCtrl;
            public int InstanceId;
            public int SpawnSimFrame;
            public float Age;
            public Vector2 Velocity;
            public Vector2 PrevPhysPos;
            public Vector2 PhysPos;
            public bool Interpolate;
            public bool CheckedNextFrame;
        }

        private class AngleMetrics
        {
            public int Trials;
            public int Frames;
            public int ShotsFired;
            public int SortingFlipCount;
            public int EqualOrderYFlipCount;
            public int PosJumpCount;
            public int AngleJumpCount;
            public int FlipYFlipCount;
            public int SameMuzzleOverlapFrames;
            public int TwoMuzzleSimultaneousFrames;
            public int EarlyCutoffCount;
            public int PoolStealCount;
            public int DirectionOscillationCount;
            public int FacingChangeDuringFlashCount;
            public int ProjInstantDespawnCount;
            public int BurstTargetDriftOver15DegCount;
            public int HorizontalAimOver15DegFrames;
            public float MaxAngleJumpDeg;
            public float MaxPosJumpUnits;
            public float MaxHorizontalAimDiffDeg;
        }

        private class TrialResult
        {
            public string TrialId;
            public AngleMetrics Metrics = new AngleMetrics();
            public List<string> FrameRows = new List<string>();
            public List<string> AnomalyEvents = new List<string>();
            public int FirstAnomalyFrame = -1;
        }

        // 캐시된 풀 리스트 (GC 및 GetComponentsInChildren 반복 제거)
        private static SpriteMuzzleFlashEffect[] cachedPoolFlashes = Array.Empty<SpriteMuzzleFlashEffect>();
        private static CollisionObject[] cachedPoolProjs = Array.Empty<CollisionObject>();
        private static readonly List<SpriteMuzzleFlashEffect> activeFlashBuf = new List<SpriteMuzzleFlashEffect>(32);

        static ValkyrieFlickerProbe()
        {
            EditorApplication.update += ProcessRequest;
        }

        private static void ProcessRequest()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists(RequestFile))
            {
                return;
            }

            string request = File.ReadAllText(RequestFile).Trim();
            File.Delete(RequestFile);
            Directory.CreateDirectory(OutputDir);

            try
            {
                File.WriteAllText(StatusFile, $"RUNNING {request} @ {DateTime.Now:HH:mm:ss}\n", Encoding.UTF8);
                if (request == "probe_focused")
                {
                    RunFocusedStayRightAndTransitionProbe();
                }
                else
                {
                    RunProbeAll();
                }
                File.AppendAllText(StatusFile, $"DONE @ {DateTime.Now:HH:mm:ss}\n", Encoding.UTF8);
            }
            catch (Exception ex)
            {
                File.AppendAllText(StatusFile, $"FAIL {ex}\n", Encoding.UTF8);
                Debug.LogException(ex);
            }
        }

        public static void RunFocusedStayRightAndTransitionProbe()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");

            Directory.CreateDirectory(OutputDir);
            Scene previousScene = SceneManager.GetActiveScene();
            Scene probeScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(probeScene);

            GameObject poolRoot = null, camObj = null, lightObj = null, playerObj = null;
            PlayerData playerDataCopy = null;
            WeaponData weaponDataCopy = null;

            try
            {
                GameObject playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
                PlayerData playerDataAsset = AssetDatabase.LoadAssetAtPath<PlayerData>(PlayerDataPath);
                GameObject valkyriePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ValkyriePrefabPath);
                WeaponData valkyrieDataAsset = AssetDatabase.LoadAssetAtPath<WeaponData>(ValkyrieDataPath);
                GameObject mainCamPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MainCameraPrefabPath);

                RelicData rotaryRelic = AssetDatabase.LoadAssetAtPath<RelicData>(RotaryRelicPath);
                RelicData plasmaRelic = AssetDatabase.LoadAssetAtPath<RelicData>(PlasmaRelicPath);
                RelicData burstRelic = AssetDatabase.LoadAssetAtPath<RelicData>(BurstRelicPath);
                RelicData shieldRelic = AssetDatabase.LoadAssetAtPath<RelicData>(ShieldRelicPath);
                RelicData thrusterRelic = AssetDatabase.LoadAssetAtPath<RelicData>(ThrusterRelicPath);

                lightObj = new GameObject("ProbeGlobalLight2D");
                SceneManager.MoveGameObjectToScene(lightObj, probeScene);
                Light2D globalLight = lightObj.AddComponent<Light2D>();
                globalLight.lightType = Light2D.LightType.Global;
                globalLight.intensity = 1f;

                poolRoot = new GameObject("ProbeObjectPoolManager");
                SceneManager.MoveGameObjectToScene(poolRoot, probeScene);
                ObjectPoolManager pool = poolRoot.AddComponent<ObjectPoolManager>();
                InvokeLifecycle(pool, "Awake");
                pool.pools = new List<ObjectPoolManager.Pool>();
                AddPoolIfAsset(pool.pools, "Assets/Prefabs/Gameplay/Combat/Proj/ValkyrieProj.prefab", 128);
                AddPoolIfAsset(pool.pools, "Assets/Prefabs/Gameplay/Combat/Proj/ValkyriePlasmaProj.prefab", 128);
                AddPoolIfAsset(pool.pools, "Assets/Prefabs/Gameplay/Combat/Proj/ValkyrieGatlingProj.prefab", 128);
                AddPoolIfAsset(pool.pools, "Assets/Prefabs/Gameplay/Combat/VFX/ValkyrieMuzzle.prefab", 24);
                AddPoolIfAsset(pool.pools, "Assets/Prefabs/Gameplay/Combat/VFX/ValkyriePlasmaMuzzle.prefab", 24);
                AddPoolIfAsset(pool.pools, "Assets/Prefabs/Gameplay/Combat/VFX/ValkyrieGatlingMuzzle.prefab", 24);
                pool.Initialize();
                EnsurePooledAwake(poolRoot);
                RefreshPoolCaches(poolRoot);

                camObj = (GameObject)PrefabUtility.InstantiatePrefab(mainCamPrefab, probeScene);
                camObj.tag = "MainCamera";
                Camera cam = camObj.GetComponent<Camera>();
                cam.orthographic = true;
                cam.orthographicSize = 5.1041665f;
                cam.backgroundColor = new Color(0.14f, 0.16f, 0.20f, 1f);
                cam.clearFlags = CameraClearFlags.SolidColor;
                PixelPerfectCamera ppc = camObj.GetComponent<PixelPerfectCamera>();
                if (ppc != null)
                {
                    ppc.assetsPPU = 32;
                    ppc.refResolutionX = 480;
                    ppc.refResolutionY = 270;
                    ppc.cropFrame = PixelPerfectCamera.CropFrame.None;
                    ppc.gridSnapping = PixelPerfectCamera.GridSnapping.None;
                }
                FollowCamera followCam = camObj.GetComponent<FollowCamera>();
                if (followCam != null)
                {
                    followCam.smoothSpeed = 5f;
                    followCam.offset = new Vector3(0f, 0f, -10f);
                }
                AudioListener listener = camObj.GetComponent<AudioListener>();
                if (listener != null) listener.enabled = false;

                playerObj = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab, probeScene);
                playerObj.transform.position = IsolatedOrigin;
                Transform wsCanvas = playerObj.transform.Find("WorldSpaceCanvas");
                if (wsCanvas != null) wsCanvas.gameObject.SetActive(false);

                PlayerManager pm = playerObj.GetComponent<PlayerManager>();
                PlayerCombat combat = playerObj.GetComponent<PlayerCombat>();
                PlayerEightDirectionSprite eightDir = playerObj.GetComponent<PlayerEightDirectionSprite>();
                SpriteRenderer playerSr = playerObj.GetComponent<SpriteRenderer>();
                Rigidbody2D playerRb = playerObj.GetComponent<Rigidbody2D>();

                playerDataCopy = Object.Instantiate(playerDataAsset);
                weaponDataCopy = Object.Instantiate(valkyrieDataAsset);
                weaponDataCopy.fireSound = null;
                weaponDataCopy.fireSoundVariants = null;

                pm.currentPlayerData = playerDataCopy;
                typeof(PlayerManager).GetProperty("PlayerCombat", AnyInstance)?.SetValue(pm, combat);
                PlayerHealth ph = playerObj.GetComponent<PlayerHealth>();
                if (ph != null) typeof(PlayerManager).GetProperty("playerHealth", AnyInstance)?.SetValue(pm, ph);
                InvokeLifecycle(eightDir, "Awake");
                InvokeLifecycle(combat, "Awake");

                Transform wp = (Transform)CombatWeaponPointField?.GetValue(combat);
                if (wp != null) { wp.localPosition = Vector3.zero; wp.localRotation = Quaternion.identity; wp.localScale = Vector3.one; }

                combat.EquipWeapon(valkyriePrefab.GetComponent<ValkyrieWeapon>(), weaponDataCopy);
                ValkyrieWeapon drone = combat.currentWeapon as ValkyrieWeapon;
                InvokeLifecycle(drone, "Awake");
                drone.Initialize(weaponDataCopy);
                WeaponSortingOrderSync sortingSync = drone.GetComponent<WeaponSortingOrderSync>() ?? drone.gameObject.AddComponent<WeaponSortingOrderSync>();
                InvokeLifecycle(sortingSync, "Awake");

                ValkyrieRelicRuntime runtime = ValkyrieRelicRuntime.GetOrCreate(pm);
                drone.BindRelicRuntime(runtime);
                if (followCam != null) { FollowCamTargetField?.SetValue(followCam, playerObj.transform); followCam.TeleportToPlayer(); }

                bool animEventFires = CheckAnimatorEventInEditMode(pool, drone);
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("=== FOCUSED STAY-RIGHT & BOUNDARY PROBE (Exact steadyLag = v * smoothTime) ===");

                int rtW = 1920, rtH = 1080;
                RenderTexture rt = new RenderTexture(rtW, rtH, 24, RenderTextureFormat.ARGB32);
                rt.filterMode = FilterMode.Point;
                rt.Create();
                Texture2D readTex = new Texture2D(rtW, rtH, TextureFormat.RGBA32, false);
                readTex.filterMode = FilterMode.Point;
                RenderTexture prevActive = RenderTexture.active;
                RenderTexture prevTarget = cam.targetTexture;
                cam.targetTexture = rt;

                try
                {
                    BuildConfig plasma = new BuildConfig { Name = "Plasma", Plasma = true };
                    BuildConfig gatling = new BuildConfig { Name = "Gatling", Gatling = true };
                    BuildConfig gatPlasma = new BuildConfig { Name = "Gatling+Plasma", Gatling = true, Plasma = true };
                    BuildConfig plasmaBurst = new BuildConfig { Name = "Plasma+Burst", Plasma = true, Burst = true };
                    BuildConfig gatBurst = new BuildConfig { Name = "Gatling+Burst", Gatling = true, Burst = true };
                    BuildConfig plasmaShield = new BuildConfig { Name = "Plasma+Shield", Plasma = true, Shield = true };

                    // 1) 진짜로 몸이 Right(수평)인 채 이동(Move=E, steadyState=true)하며 +27도 / -27도 사격!
                    Capture8Frames(pool, poolRoot, cam, followCam, playerObj, playerSr, playerRb,
                        eightDir, combat, drone, sortingSync, runtime,
                        rotaryRelic, plasmaRelic, burstRelic, shieldRelic, thrusterRelic,
                        plasma, 27f, 0, 5f, 60, 1, steadyState: true, startFrame: 8,
                        rt, readTex, rtW, rtH, 512, 384, 1, animEventFires,
                        "focused_plasma_p27_stayRight_moveE", sb);

                    Capture8Frames(pool, poolRoot, cam, followCam, playerObj, playerSr, playerRb,
                        eightDir, combat, drone, sortingSync, runtime,
                        rotaryRelic, plasmaRelic, burstRelic, shieldRelic, thrusterRelic,
                        plasma, 27f, 1, 5f, 60, 1, steadyState: true, startFrame: 8,
                        rt, readTex, rtW, rtH, 512, 384, 1, animEventFires,
                        "focused_plasma_m27_stayRight_moveE", sb);

                    Capture8Frames(pool, poolRoot, cam, followCam, playerObj, playerSr, playerRb,
                        eightDir, combat, drone, sortingSync, runtime,
                        rotaryRelic, plasmaRelic, burstRelic, shieldRelic, thrusterRelic,
                        gatling, 27f, 0, 5f, 60, 1, steadyState: true, startFrame: 8,
                        rt, readTex, rtW, rtH, 512, 384, 1, animEventFires,
                        "focused_gatling_p27_stayRight_moveE", sb);

                    Capture8Frames(pool, poolRoot, cam, followCam, playerObj, playerSr, playerRb,
                        eightDir, combat, drone, sortingSync, runtime,
                        rotaryRelic, plasmaRelic, burstRelic, shieldRelic, thrusterRelic,
                        gatling, 27f, 1, 5f, 60, 1, steadyState: true, startFrame: 8,
                        rt, readTex, rtW, rtH, 512, 384, 1, animEventFires,
                        "focused_gatling_m27_stayRight_moveE", sb);

                    // 2) 근거리(1유닛)에서 몸체 Right 유지 +24도 / -24도 (ResolveShotDirection minMuzzleAimDistance=0.6 & MaxBaseAimDeviation=15도 경계!)
                    Capture8Frames(pool, poolRoot, cam, followCam, playerObj, playerSr, playerRb,
                        eightDir, combat, drone, sortingSync, runtime,
                        rotaryRelic, plasmaRelic, burstRelic, shieldRelic, thrusterRelic,
                        plasma, 24f, 0, 1f, 60, 1, steadyState: true, startFrame: 8,
                        rt, readTex, rtW, rtH, 512, 384, 1, animEventFires,
                        "focused_plasma_p24_d1_stayRight_moveE", sb);

                    Capture8Frames(pool, poolRoot, cam, followCam, playerObj, playerSr, playerRb,
                        eightDir, combat, drone, sortingSync, runtime,
                        rotaryRelic, plasmaRelic, burstRelic, shieldRelic, thrusterRelic,
                        gatling, 24f, 0, 1f, 60, 1, steadyState: true, startFrame: 8,
                        rt, readTex, rtW, rtH, 512, 384, 1, animEventFires,
                        "focused_gatling_p24_d1_stayRight_moveE", sb);

                    // 3) 480x270 (Native Pixel Art)에서도 진짜 stayRight로 0~28도 픽셀 비교!
                    int[] smallAngles = { 0, 10, 16, 20, 24, 27, 28 };
                    RenderTexture rtSmall = new RenderTexture(480, 270, 24, RenderTextureFormat.ARGB32);
                    rtSmall.filterMode = FilterMode.Point;
                    rtSmall.Create();
                    Texture2D texSmall = new Texture2D(480, 270, TextureFormat.RGBA32, false);
                    texSmall.filterMode = FilterMode.Point;
                    cam.targetTexture = rtSmall;

                    sb.AppendLine("\n[TRUE STAY-RIGHT RenderCheck 480x270 - Move=E, Dist=5, 60fps, 30f]");
                    sb.AppendLine("Build          | Sym       | Angle | FacingStayedRight | FlashFrames | NearMuzPxMin | NearMuzPxMax | NearMuzPxStd | BodyOverlapFrames | ProjOverlapMuzFrames");
                    BuildConfig[] checkBuilds = { plasma, gatling, gatPlasma, plasmaBurst, gatBurst, plasmaShield };
                    foreach (BuildConfig b in checkBuilds)
                    {
                        ApplyBuild(runtime, drone, pm, b, rotaryRelic, plasmaRelic, burstRelic, shieldRelic, thrusterRelic);
                        RefreshPoolCaches(poolRoot);
                        for (int sym = 0; sym <= 1; sym++)
                        {
                            foreach (int ang in smallAngles)
                            {
                                bool stayedRight = true;
                                int flashFrames = 0, nearMin = int.MaxValue, nearMax = 0, bodyOvFrames = 0, projOvMuzFrames = 0;
                                List<int> nearList = new List<int>();
                                RunSingleTrial(pool, poolRoot, cam, followCam, playerObj, playerSr, playerRb,
                                    eightDir, combat, drone, sortingSync, runtime,
                                    b, ang, sym, 5f, 60, 1, 30, b.Gatling, animEventFires, false, true,
                                    (frame, camera, pPos, activeFlashes) =>
                                    {
                                        if (drone.CurrentFacing != ValkyrieFacing.Right) stayedRight = false;
                                        if (activeFlashes.Count == 0) return;
                                        flashFrames++;

                                        // 투사체가 총구 반경 0.45유닛 안에 겹쳐 있는지 확인
                                        Vector3 mPos = activeFlashes[activeFlashes.Count - 1].transform.position;
                                        bool hasProjNear = false;
                                        for (int p = 0; p < cachedPoolProjs.Length; p++)
                                        {
                                            if (cachedPoolProjs[p] != null && cachedPoolProjs[p].gameObject.activeInHierarchy)
                                            {
                                                if (Vector2.Distance(cachedPoolProjs[p].transform.position, mPos) < 0.45f)
                                                {
                                                    hasProjNear = true;
                                                    break;
                                                }
                                            }
                                        }
                                        if (hasProjNear) projOvMuzFrames++;

                                        camera.Render();
                                        RenderTexture.active = rtSmall;
                                        texSmall.ReadPixels(new Rect(0, 0, 480, 270), 0, 0);
                                        texSmall.Apply(false);
                                        Color32[] withFlash = texSmall.GetPixels32();

                                        bool[] prevEn = new bool[activeFlashes.Count];
                                        for (int i = 0; i < activeFlashes.Count; i++) { var sr = activeFlashes[i].GetComponent<SpriteRenderer>(); prevEn[i] = sr.enabled; sr.enabled = false; }
                                        camera.Render();
                                        RenderTexture.active = rtSmall;
                                        texSmall.ReadPixels(new Rect(0, 0, 480, 270), 0, 0);
                                        texSmall.Apply(false);
                                        Color32[] withoutFlash = texSmall.GetPixels32();
                                        for (int i = 0; i < activeFlashes.Count; i++) activeFlashes[i].GetComponent<SpriteRenderer>().enabled = prevEn[i];

                                        Vector3 mScr = camera.WorldToScreenPoint(mPos);
                                        int nearPx = 0, ovPx = 0;
                                        Color32 bg = new Color32(36, 41, 51, 255);
                                        int x0 = Mathf.Max(0, Mathf.RoundToInt(mScr.x) - 10), x1 = Mathf.Min(479, Mathf.RoundToInt(mScr.x) + 10);
                                        int y0 = Mathf.Max(0, Mathf.RoundToInt(mScr.y) - 10), y1 = Mathf.Min(269, Mathf.RoundToInt(mScr.y) + 10);
                                        for (int y = y0; y <= y1; y++)
                                        {
                                            int row = y * 480;
                                            for (int x = x0; x <= x1; x++)
                                            {
                                                int idx = row + x;
                                                if (Mathf.Abs(withFlash[idx].r - withoutFlash[idx].r) + Mathf.Abs(withFlash[idx].g - withoutFlash[idx].g) + Mathf.Abs(withFlash[idx].b - withoutFlash[idx].b) > 12)
                                                {
                                                    float dx = x - mScr.x, dy = y - mScr.y;
                                                    if (dx * dx + dy * dy <= 36f)
                                                    {
                                                        nearPx++;
                                                        if (Mathf.Abs(withoutFlash[idx].r - bg.r) + Mathf.Abs(withoutFlash[idx].g - bg.g) + Mathf.Abs(withoutFlash[idx].b - bg.b) > 15)
                                                            ovPx++;
                                                    }
                                                }
                                            }
                                        }
                                        if (nearPx < nearMin) nearMin = nearPx;
                                        if (nearPx > nearMax) nearMax = nearPx;
                                        if (ovPx > 0) bodyOvFrames++;
                                        nearList.Add(nearPx);
                                    });
                                if (nearMin == int.MaxValue) nearMin = 0;
                                sb.AppendLine($"{b.Name,-14} | {SymmetryNames[sym],-9} | {ang,5} | {stayedRight,17} | {flashFrames,11} | {nearMin,12} | {nearMax,12} | {ComputeStd(nearList),12:0.0} | {bodyOvFrames,17} | {projOvMuzFrames,20}");
                            }
                        }
                    }

                    rtSmall.Release();
                    Object.DestroyImmediate(rtSmall);
                    Object.DestroyImmediate(texSmall);
                }
                finally
                {
                    cam.targetTexture = prevTarget;
                    RenderTexture.active = prevActive;
                    rt.Release();
                    Object.DestroyImmediate(rt);
                    Object.DestroyImmediate(readTex);
                }

                File.WriteAllText(OutputDir + "/focused_summary.txt", sb.ToString(), Encoding.UTF8);
                Debug.Log("[ValkyrieFlickerProbe] Focused 조사 완료: " + OutputDir + "/focused_summary.txt");
            }
            finally
            {
                if (playerDataCopy != null) Object.DestroyImmediate(playerDataCopy);
                if (weaponDataCopy != null) Object.DestroyImmediate(weaponDataCopy);
                if (playerObj != null)
                {
                    var rt = playerObj.GetComponent<ValkyrieRelicRuntime>();
                    if (rt != null) InvokeLifecycle(rt, "OnDestroy");
                    var vw = playerObj.GetComponentInChildren<ValkyrieWeapon>(true);
                    if (vw != null) InvokeLifecycle(vw, "OnDestroy");
                    var pmCleanup = playerObj.GetComponent<PlayerManager>();
                    if (pmCleanup != null) InvokeLifecycle(pmCleanup, "OnDestroy");
                    Object.DestroyImmediate(playerObj);
                }
                if (poolRoot != null) Object.DestroyImmediate(poolRoot);
                if (camObj != null) Object.DestroyImmediate(camObj);
                if (lightObj != null) Object.DestroyImmediate(lightObj);
                if (previousScene.IsValid()) SceneManager.SetActiveScene(previousScene);
                EditorSceneManager.CloseScene(probeScene, true);
            }
        }

        [MenuItem("Tools/Nytherion/Valkyrie/발사 이펙트 깜빡임 조사 실행")]
        public static void RunProbeAll()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("편집 모드에서 실행해 주세요 (플레이 모드 중단 금지).");
            }

            Directory.CreateDirectory(OutputDir);
            // 이전 PNG 파일 정리
            foreach (string oldPng in Directory.GetFiles(OutputDir, "*.png"))
            {
                File.Delete(oldPng);
            }

            Scene previousScene = SceneManager.GetActiveScene();
            Scene probeScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(probeScene);

            GameObject poolRoot = null;
            GameObject camObj = null;
            GameObject lightObj = null;
            GameObject playerObj = null;
            PlayerData playerDataCopy = null;
            WeaponData weaponDataCopy = null;

            try
            {
                GameObject playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
                PlayerData playerDataAsset = AssetDatabase.LoadAssetAtPath<PlayerData>(PlayerDataPath);
                GameObject valkyriePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ValkyriePrefabPath);
                WeaponData valkyrieDataAsset = AssetDatabase.LoadAssetAtPath<WeaponData>(ValkyrieDataPath);
                GameObject mainCamPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MainCameraPrefabPath);

                RelicData rotaryRelic = AssetDatabase.LoadAssetAtPath<RelicData>(RotaryRelicPath);
                RelicData plasmaRelic = AssetDatabase.LoadAssetAtPath<RelicData>(PlasmaRelicPath);
                RelicData burstRelic = AssetDatabase.LoadAssetAtPath<RelicData>(BurstRelicPath);
                RelicData shieldRelic = AssetDatabase.LoadAssetAtPath<RelicData>(ShieldRelicPath);
                RelicData thrusterRelic = AssetDatabase.LoadAssetAtPath<RelicData>(ThrusterRelicPath);

                // Global Light 2D
                lightObj = new GameObject("ProbeGlobalLight2D");
                SceneManager.MoveGameObjectToScene(lightObj, probeScene);
                Light2D globalLight = lightObj.AddComponent<Light2D>();
                globalLight.lightType = Light2D.LightType.Global;
                globalLight.intensity = 1f;
                globalLight.color = Color.white;

                // ObjectPoolManager
                poolRoot = new GameObject("ProbeObjectPoolManager");
                SceneManager.MoveGameObjectToScene(poolRoot, probeScene);
                ObjectPoolManager pool = poolRoot.AddComponent<ObjectPoolManager>();
                InvokeLifecycle(pool, "Awake");
                pool.pools = new List<ObjectPoolManager.Pool>();
                AddPoolIfAsset(pool.pools, "Assets/Prefabs/Gameplay/Combat/Proj/ValkyrieProj.prefab", 128);
                AddPoolIfAsset(pool.pools, "Assets/Prefabs/Gameplay/Combat/Proj/ValkyriePlasmaProj.prefab", 128);
                AddPoolIfAsset(pool.pools, "Assets/Prefabs/Gameplay/Combat/Proj/ValkyrieGatlingProj.prefab", 128);
                AddPoolIfAsset(pool.pools, "Assets/Prefabs/Gameplay/Combat/VFX/ValkyrieMuzzle.prefab", 24);
                AddPoolIfAsset(pool.pools, "Assets/Prefabs/Gameplay/Combat/VFX/ValkyriePlasmaMuzzle.prefab", 24);
                AddPoolIfAsset(pool.pools, "Assets/Prefabs/Gameplay/Combat/VFX/ValkyrieGatlingMuzzle.prefab", 24);
                pool.Initialize();
                EnsurePooledAwake(poolRoot);
                RefreshPoolCaches(poolRoot);

                // Main Camera (GameScene.unity 오버라이드 반영)
                camObj = (GameObject)PrefabUtility.InstantiatePrefab(mainCamPrefab, probeScene);
                camObj.name = "ProbeMainCamera";
                camObj.tag = "MainCamera";
                Camera cam = camObj.GetComponent<Camera>();
                cam.orthographic = true;
                cam.orthographicSize = 5.1041665f;
                cam.backgroundColor = new Color(0.14f, 0.16f, 0.20f, 1f);
                cam.clearFlags = CameraClearFlags.SolidColor;
                PixelPerfectCamera ppc = camObj.GetComponent<PixelPerfectCamera>();
                if (ppc != null)
                {
                    ppc.assetsPPU = 32;
                    ppc.refResolutionX = 480;
                    ppc.refResolutionY = 270;
                    ppc.cropFrame = PixelPerfectCamera.CropFrame.None;
                    ppc.gridSnapping = PixelPerfectCamera.GridSnapping.None;
                }
                FollowCamera followCam = camObj.GetComponent<FollowCamera>();
                if (followCam != null)
                {
                    followCam.smoothSpeed = 5f;
                    followCam.offset = new Vector3(0f, 0f, -10f);
                }
                AudioListener listener = camObj.GetComponent<AudioListener>();
                if (listener != null) listener.enabled = false;

                // Player 생성 및 초기화
                playerObj = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab, probeScene);
                playerObj.name = "ProbePlayer";
                playerObj.transform.position = IsolatedOrigin;
                Transform wsCanvas = playerObj.transform.Find("WorldSpaceCanvas");
                if (wsCanvas != null) wsCanvas.gameObject.SetActive(false);

                PlayerManager pm = playerObj.GetComponent<PlayerManager>();
                PlayerCombat combat = playerObj.GetComponent<PlayerCombat>();
                PlayerEightDirectionSprite eightDir = playerObj.GetComponent<PlayerEightDirectionSprite>();
                SpriteRenderer playerSr = playerObj.GetComponent<SpriteRenderer>();
                SortingGroup playerSortGroup = playerObj.GetComponent<SortingGroup>();
                Rigidbody2D playerRb = playerObj.GetComponent<Rigidbody2D>();

                playerDataCopy = Object.Instantiate(playerDataAsset);
                weaponDataCopy = Object.Instantiate(valkyrieDataAsset);
                weaponDataCopy.fireSound = null;
                weaponDataCopy.fireSoundVariants = null;

                pm.currentPlayerData = playerDataCopy;
                typeof(PlayerManager).GetProperty("PlayerCombat", AnyInstance)?.SetValue(pm, combat);
                PlayerHealth playerHealth = playerObj.GetComponent<PlayerHealth>();
                if (playerHealth != null)
                {
                    typeof(PlayerManager).GetProperty("playerHealth", AnyInstance)?.SetValue(pm, playerHealth);
                }
                InvokeLifecycle(eightDir, "Awake");
                InvokeLifecycle(combat, "Awake");

                // PlayerCombat.RotateWeaponToMouse()가 OverrideRotation 무기에서 수행하는 정확한 WeaponPoint 원점 정렬 적용!
                Transform weaponPoint = (Transform)CombatWeaponPointField?.GetValue(combat);
                Transform meleePoint = (Transform)CombatMeleePointField?.GetValue(combat);
                if (weaponPoint != null)
                {
                    weaponPoint.localPosition = Vector3.zero;
                    weaponPoint.localRotation = Quaternion.identity;
                    weaponPoint.localScale = Vector3.one;
                }
                if (meleePoint != null)
                {
                    meleePoint.localPosition = Vector3.zero;
                    meleePoint.localRotation = Quaternion.identity;
                    meleePoint.localScale = Vector3.one;
                }

                // Valkyrie 장착
                ValkyrieWeapon valkyriePrefabComp = valkyriePrefab.GetComponent<ValkyrieWeapon>();
                combat.EquipWeapon(valkyriePrefabComp, weaponDataCopy);
                ValkyrieWeapon drone = combat.currentWeapon as ValkyrieWeapon;
                InvokeLifecycle(drone, "Awake");
                drone.Initialize(weaponDataCopy);
                WeaponSortingOrderSync sortingSync = drone.GetComponent<WeaponSortingOrderSync>();
                if (sortingSync == null) sortingSync = drone.gameObject.AddComponent<WeaponSortingOrderSync>();
                InvokeLifecycle(sortingSync, "Awake");

                ValkyrieRelicRuntime runtime = ValkyrieRelicRuntime.GetOrCreate(pm);
                drone.BindRelicRuntime(runtime);

                if (followCam != null)
                {
                    FollowCamTargetField?.SetValue(followCam, playerObj.transform);
                    followCam.TeleportToPlayer();
                }

                bool animEventFiresInEditMode = CheckAnimatorEventInEditMode(pool, drone);

                List<BuildConfig> builds = BuildConfigs();
                Dictionary<float, AngleMetrics> metricsByAngle = new Dictionary<float, AngleMetrics>();
                Dictionary<string, AngleMetrics> metricsByBuildAngle = new Dictionary<string, AngleMetrics>();
                foreach (float a in TestAngles) metricsByAngle[a] = new AngleMetrics();

                List<TrialResult> notableTrials = new List<TrialResult>();
                StringBuilder summarySb = new StringBuilder();
                summarySb.AppendLine("=== VALKYRIE FLICKER PROBE SUMMARY (V2: WeaponPoint=(0,0,0), IsolatedOrigin=(20000,20000)) ===");
                summarySb.AppendLine($"EditMode Animator.Update fires AnimationFinished event: {animEventFiresInEditMode}");
                summarySb.AppendLine($"Player SortingGroup: exists={playerSortGroup != null}, order={(playerSortGroup != null ? playerSortGroup.sortingOrder : -999)}, sortAtRoot={(playerSortGroup != null && playerSortGroup.sortAtRoot)}");
                summarySb.AppendLine($"Player SpriteRenderer: order={playerSr.sortingOrder}, material={(playerSr.sharedMaterial != null ? playerSr.sharedMaterial.name : "null")}");
                summarySb.AppendLine($"WeaponPoint localPos={(weaponPoint != null ? weaponPoint.localPosition.ToString("F3") : "null")}");

                int[] tierAMoveDirs = { 1, 3, 2 }; // E, N, NE
                int totalTrialsRun = 0;

                // Tier A: 전 16 빌드 × 9 각도 × 4 대칭 × 2 거리 × 2 FPS
                foreach (BuildConfig build in builds)
                {
                    ApplyBuild(runtime, drone, pm, build, rotaryRelic, plasmaRelic, burstRelic, shieldRelic, thrusterRelic);
                    RefreshPoolCaches(poolRoot);

                    foreach (float baseAngle in TestAngles)
                    {
                        string baKey = $"{build.Name}|{baseAngle:0}";
                        if (!metricsByBuildAngle.TryGetValue(baKey, out AngleMetrics baMetrics))
                        {
                            baMetrics = new AngleMetrics();
                            metricsByBuildAngle[baKey] = baMetrics;
                        }

                        for (int sym = 0; sym < 4; sym++)
                        {
                            foreach (float dist in TestDistances)
                            {
                                foreach (int fps in TestFps)
                                {
                                    int moveIdx = tierAMoveDirs[(sym + (dist > 2f ? 1 : 0)) % tierAMoveDirs.Length];
                                    bool recordFrames = (sym == 0 && fps == 60 &&
                                        (baseAngle == 0f || baseAngle == 10f || baseAngle == 24f || baseAngle == 27f || baseAngle == 28f || baseAngle == 29f) &&
                                        (build.Name == "Plasma" || build.Name == "Gatling" || build.Name == "Gatling+Plasma" || build.Name == "Plasma+Burst" || build.Name == "Gatling+Burst"));

                                    TrialResult tr = RunSingleTrial(
                                        pool, poolRoot, cam, followCam, playerObj, playerSr, playerRb,
                                        eightDir, combat, drone, sortingSync, runtime,
                                        build, baseAngle, sym, dist, fps, moveIdx,
                                        framesToRun: fps == 144 ? 100 : 50,
                                        spinupPrewarm: build.Gatling,
                                        animEventFiresInEditMode: animEventFiresInEditMode,
                                        recordFrameLog: recordFrames,
                                        steadyStatePreCompensateCamLag: false);

                                    Accumulate(metricsByAngle[baseAngle], tr.Metrics);
                                    Accumulate(baMetrics, tr.Metrics);
                                    totalTrialsRun++;

                                    if (recordFrames || (tr.AnomalyEvents.Count > 0 && notableTrials.Count < 60))
                                    {
                                        notableTrials.Add(tr);
                                    }
                                }
                            }
                        }
                    }
                }

                // Tier B: 전체 8방향 이동(+정지) 스위프 (핵심 빌드 8종 × 9각도 × 9이동 × 2거리)
                List<BuildConfig> tierBBuilds = new List<BuildConfig>
                {
                    new BuildConfig { Name = "Base" },
                    new BuildConfig { Name = "Plasma", Plasma = true },
                    new BuildConfig { Name = "Gatling", Gatling = true },
                    new BuildConfig { Name = "Gatling+Plasma", Gatling = true, Plasma = true },
                    new BuildConfig { Name = "Plasma+Burst+Shield", Plasma = true, Burst = true, Shield = true },
                    new BuildConfig { Name = "Gatling+Burst+Shield", Gatling = true, Burst = true, Shield = true },
                    new BuildConfig { Name = "Gatling+Plasma+Burst+Shield", Gatling = true, Plasma = true, Burst = true, Shield = true },
                    new BuildConfig { Name = "Gatling+Thruster", Gatling = true, Thruster = true }
                };

                Dictionary<string, AngleMetrics> metricsByMoveAngle = new Dictionary<string, AngleMetrics>();
                foreach (BuildConfig build in tierBBuilds)
                {
                    ApplyBuild(runtime, drone, pm, build, rotaryRelic, plasmaRelic, burstRelic, shieldRelic, thrusterRelic);
                    RefreshPoolCaches(poolRoot);

                    foreach (float baseAngle in TestAngles)
                    {
                        for (int moveIdx = 0; moveIdx < MoveDirections.Length; moveIdx++)
                        {
                            string maKey = $"{MoveDirNames[moveIdx]}|{baseAngle:0}";
                            if (!metricsByMoveAngle.TryGetValue(maKey, out AngleMetrics maMetrics))
                            {
                                maMetrics = new AngleMetrics();
                                metricsByMoveAngle[maKey] = maMetrics;
                            }

                            foreach (float dist in TestDistances)
                            {
                                TrialResult tr = RunSingleTrial(
                                    pool, poolRoot, cam, followCam, playerObj, playerSr, playerRb,
                                    eightDir, combat, drone, sortingSync, runtime,
                                    build, baseAngle, symIndex: 0, dist, fps: 60, moveDirIndex: moveIdx,
                                    framesToRun: 50,
                                    spinupPrewarm: build.Gatling,
                                    animEventFiresInEditMode: animEventFiresInEditMode,
                                    recordFrameLog: false,
                                    steadyStatePreCompensateCamLag: false);

                                Accumulate(maMetrics, tr.Metrics);
                                totalTrialsRun++;
                            }
                        }
                    }
                }

                // 결과 요약 표 출력
                summarySb.AppendLine($"\nTotal trials executed: {totalTrialsRun}");
                summarySb.AppendLine("\n=== AGGREGATED BY ANGLE (Tier A: All 16 builds x 4 symmetries x 2 distances x 2 FPS) ===");
                summarySb.AppendLine("Angle | Trials | Shots | SortFlip | EqOrdYFlip | PosJump | AngJump(Max) | FlipYFlip | SameMuzOv | 2MuzSim | EarlyCut | PoolSteal | DirOsc | FaceChgInFlash | ProjDesp | BurstDrift>15 | HorizAim>15(Max)");
                foreach (float a in TestAngles)
                {
                    AngleMetrics m = metricsByAngle[a];
                    summarySb.AppendLine(
                        $"{a,5:0} | {m.Trials,6} | {m.ShotsFired,5} | {m.SortingFlipCount,8} | {m.EqualOrderYFlipCount,10} | " +
                        $"{m.PosJumpCount,7} | {m.AngleJumpCount,4}({m.MaxAngleJumpDeg,5:0.0}) | {m.FlipYFlipCount,9} | " +
                        $"{m.SameMuzzleOverlapFrames,9} | {m.TwoMuzzleSimultaneousFrames,7} | {m.EarlyCutoffCount,8} | " +
                        $"{m.PoolStealCount,9} | {m.DirectionOscillationCount,6} | {m.FacingChangeDuringFlashCount,14} | " +
                        $"{m.ProjInstantDespawnCount,8} | {m.BurstTargetDriftOver15DegCount,13} | {m.HorizontalAimOver15DegFrames,6}({m.MaxHorizontalAimDiffDeg,4:0.0})");
                }

                summarySb.AppendLine("\n=== BUILD COMPARISON: 0-10 deg vs 16-28 deg vs 29-32 deg ===");
                summarySb.AppendLine("Build                        | Band  | Shots | SortFlip | EqOrdYFlip | PosJump | AngJump(Max) | SameMuzOv | EarlyCut | DirOsc | FaceChg | BurstDrift>15");
                foreach (BuildConfig b in builds)
                {
                    AngleMetrics low = new AngleMetrics();
                    AngleMetrics mid = new AngleMetrics();
                    AngleMetrics high = new AngleMetrics();
                    foreach (float a in TestAngles)
                    {
                        AngleMetrics m = metricsByBuildAngle[$"{b.Name}|{a:0}"];
                        if (a <= 10f) Accumulate(low, m);
                        else if (a <= 28f) Accumulate(mid, m);
                        else Accumulate(high, m);
                    }
                    AppendBandLine(summarySb, b.Name, "0-10", low);
                    AppendBandLine(summarySb, b.Name, "16-28", mid);
                    AppendBandLine(summarySb, b.Name, "29-32", high);
                }

                summarySb.AppendLine("\n=== MOVE DIRECTION COMPARISON (Tier B: 0-10 vs 16-28 vs 29-32) ===");
                summarySb.AppendLine("MoveDir | Band  | Shots | SortFlip | EqOrdYFlip | PosJump | AngJump(Max) | DirOsc | FaceChg | BurstDrift>15");
                for (int mi = 0; mi < MoveDirections.Length; mi++)
                {
                    AngleMetrics low = new AngleMetrics();
                    AngleMetrics mid = new AngleMetrics();
                    AngleMetrics high = new AngleMetrics();
                    foreach (float a in TestAngles)
                    {
                        AngleMetrics m = metricsByMoveAngle[$"{MoveDirNames[mi]}|{a:0}"];
                        if (a <= 10f) Accumulate(low, m);
                        else if (a <= 28f) Accumulate(mid, m);
                        else Accumulate(high, m);
                    }
                    AppendMoveBandLine(summarySb, MoveDirNames[mi], "0-10", low);
                    AppendMoveBandLine(summarySb, MoveDirNames[mi], "16-28", mid);
                    AppendMoveBandLine(summarySb, MoveDirNames[mi], "29-32", high);
                }

                // === 실제 렌더 분석 & 8장 연속 캡처 (480x270 + 1920x1080 비교!) ===
                summarySb.AppendLine("\n=== REAL RENDER PIXEL ANALYSIS (Camera.Render via URP 2D Renderer) ===");
                RunVisualRenderAnalysisAndCapture(
                    summarySb, pool, poolRoot, cam, followCam, playerObj, playerSr, playerRb,
                    eightDir, combat, drone, sortingSync, runtime,
                    rotaryRelic, plasmaRelic, burstRelic, shieldRelic, thrusterRelic,
                    animEventFiresInEditMode);

                File.WriteAllText(OutputDir + "/probe_summary.txt", summarySb.ToString(), Encoding.UTF8);

                StringBuilder traceSb = new StringBuilder();
                foreach (TrialResult tr in notableTrials)
                {
                    if (tr.FrameRows.Count == 0 && tr.AnomalyEvents.Count == 0) continue;
                    traceSb.AppendLine($"=== TRIAL: {tr.TrialId} (Anomalies={tr.AnomalyEvents.Count}, FirstFrame={tr.FirstAnomalyFrame}) ===");
                    for (int i = 0; i < Math.Min(30, tr.AnomalyEvents.Count); i++)
                    {
                        traceSb.AppendLine("  EVENT: " + tr.AnomalyEvents[i]);
                    }
                    for (int i = 0; i < tr.FrameRows.Count; i++)
                    {
                        traceSb.AppendLine(tr.FrameRows[i]);
                    }
                }
                File.WriteAllText(OutputDir + "/frame_traces.txt", traceSb.ToString(), Encoding.UTF8);

                Debug.Log("[ValkyrieFlickerProbe] V2 조사 완료: " + OutputDir + "/probe_summary.txt");
            }
            finally
            {
                if (playerDataCopy != null) Object.DestroyImmediate(playerDataCopy);
                if (weaponDataCopy != null) Object.DestroyImmediate(weaponDataCopy);
                if (playerObj != null)
                {
                    var rt = playerObj.GetComponent<ValkyrieRelicRuntime>();
                    if (rt != null) InvokeLifecycle(rt, "OnDestroy");
                    var vw = playerObj.GetComponentInChildren<ValkyrieWeapon>(true);
                    if (vw != null) InvokeLifecycle(vw, "OnDestroy");
                    var pmCleanup = playerObj.GetComponent<PlayerManager>();
                    if (pmCleanup != null) InvokeLifecycle(pmCleanup, "OnDestroy");
                    Object.DestroyImmediate(playerObj);
                }
                if (poolRoot != null) Object.DestroyImmediate(poolRoot);
                if (camObj != null) Object.DestroyImmediate(camObj);
                if (lightObj != null) Object.DestroyImmediate(lightObj);
                if (previousScene.IsValid()) SceneManager.SetActiveScene(previousScene);
                EditorSceneManager.CloseScene(probeScene, true);
            }
        }

        private static void RunVisualRenderAnalysisAndCapture(
            StringBuilder summarySb,
            ObjectPoolManager pool,
            GameObject poolRoot,
            Camera cam,
            FollowCamera followCam,
            GameObject playerObj,
            SpriteRenderer playerSr,
            Rigidbody2D playerRb,
            PlayerEightDirectionSprite eightDir,
            PlayerCombat combat,
            ValkyrieWeapon drone,
            WeaponSortingOrderSync sortingSync,
            ValkyrieRelicRuntime runtime,
            RelicData rotaryRelic,
            RelicData plasmaRelic,
            RelicData burstRelic,
            RelicData shieldRelic,
            RelicData thrusterRelic,
            bool animEventFiresInEditMode)
        {
            // (1) 480x270 (1x 픽셀아트 해상도) & (2) 1920x1080 (실제 GameView 4x 해상도)
            int[] widths = { 480, 1920 };
            int[] heights = { 270, 1080 };

            // 시나리오 A: 몸이 아직 Right(수평)인 채로 이동(steady-state 카메라 지연 보정으로 실제 조준각이 24도/27도 유지!)
            // 시나리오 B: 실제 고정 마우스 화면 좌표로 이동 시작 시 27도 -> 28.5도 초과하며 Right -> UpRight 전환!
            // 시나리오 C: 비교군 0도 (수평)

            BuildConfig plasmaBuild = new BuildConfig { Name = "Plasma", Plasma = true };
            BuildConfig gatlingBuild = new BuildConfig { Name = "Gatling", Gatling = true };
            BuildConfig gatPlasmaBuild = new BuildConfig { Name = "Gatling+Plasma", Gatling = true, Plasma = true };
            BuildConfig gatPlasmaBurstBuild = new BuildConfig { Name = "Gatling+Plasma+Burst", Gatling = true, Plasma = true, Burst = true };
            BuildConfig gatBurstBuild = new BuildConfig { Name = "Gatling+Burst", Gatling = true, Burst = true };
            BuildConfig plasmaBurstBuild = new BuildConfig { Name = "Plasma+Burst", Plasma = true, Burst = true };

            // 1920x1080에서 실제 Game View와 완전히 동일한 화질로 크롭 캡처 + 픽셀 측정!
            for (int rIdx = 0; rIdx < widths.Length; rIdx++)
            {
                int rtW = widths[rIdx];
                int rtH = heights[rIdx];
                int cropW = rIdx == 0 ? 128 : 512;
                int cropH = rIdx == 0 ? 96 : 384;
                int zoomScale = rIdx == 0 ? 4 : 1;
                string resTag = $"{rtW}x{rtH}";

                RenderTexture rt = new RenderTexture(rtW, rtH, 24, RenderTextureFormat.ARGB32);
                rt.filterMode = FilterMode.Point;
                rt.Create();
                Texture2D readTex = new Texture2D(rtW, rtH, TextureFormat.RGBA32, false);
                readTex.filterMode = FilterMode.Point;

                RenderTexture prevActive = RenderTexture.active;
                RenderTexture prevTarget = cam.targetTexture;
                cam.targetTexture = rt;

                try
                {
                    if (rIdx == 0)
                    {
                        // 480x270 정량 픽셀 분석: 몸이 수평(Right)을 유지한 채 이동(Move=E, steadyState=true)할 때 0~10도 vs 16~28도 비교!
                        summarySb.AppendLine($"\n[RenderCheck {resTag} - Body STAYS Right while Moving E, Dist=5, 60fps, 30f]");
                        summarySb.AppendLine("Build                | Angle | FlashFrames | NearMuzPxMin | NearMuzPxMax | NearMuzPxStd | NearMuzPxZeroFrames | BodyOverlapFrames | FlashPxSwingMax");

                        BuildConfig[] scanBuilds = { plasmaBuild, gatlingBuild, gatPlasmaBuild, plasmaBurstBuild, gatBurstBuild };
                        float[] scanAngles = { 0f, 10f, 16f, 20f, 24f, 27f, 28f };

                        foreach (BuildConfig b in scanBuilds)
                        {
                            ApplyBuild(runtime, drone, playerObj.GetComponent<PlayerManager>(), b, rotaryRelic, plasmaRelic, burstRelic, shieldRelic, thrusterRelic);
                            RefreshPoolCaches(poolRoot);

                            foreach (float ang in scanAngles)
                            {
                                int flashFrames = 0;
                                int nearMin = int.MaxValue;
                                int nearMax = 0;
                                int nearZero = 0;
                                int bodyOverlapFrames = 0;
                                int prevFlashPx = -1;
                                int maxSwing = 0;
                                List<int> nearCounts = new List<int>();

                                RunSingleTrial(
                                    pool, poolRoot, cam, followCam, playerObj, playerSr, playerRb,
                                    eightDir, combat, drone, sortingSync, runtime,
                                    b, ang, symIndex: 0, distance: 5f, fps: 60, moveDirIndex: 1, // Move=E
                                    framesToRun: 30,
                                    spinupPrewarm: b.Gatling,
                                    animEventFiresInEditMode: animEventFiresInEditMode,
                                    recordFrameLog: false,
                                    steadyStatePreCompensateCamLag: true,
                                    onFrameRendered: (frame, camera, pPos, activeFlashes) =>
                                    {
                                        if (activeFlashes.Count == 0) { prevFlashPx = 0; return; }
                                        flashFrames++;

                                        camera.Render();
                                        RenderTexture.active = rt;
                                        readTex.ReadPixels(new Rect(0, 0, rtW, rtH), 0, 0);
                                        readTex.Apply(false);
                                        Color32[] withFlash = readTex.GetPixels32();

                                        bool[] prevEn = new bool[activeFlashes.Count];
                                        for (int i = 0; i < activeFlashes.Count; i++)
                                        {
                                            var sr = activeFlashes[i].GetComponent<SpriteRenderer>();
                                            prevEn[i] = sr.enabled;
                                            sr.enabled = false;
                                        }
                                        camera.Render();
                                        RenderTexture.active = rt;
                                        readTex.ReadPixels(new Rect(0, 0, rtW, rtH), 0, 0);
                                        readTex.Apply(false);
                                        Color32[] withoutFlash = readTex.GetPixels32();
                                        for (int i = 0; i < activeFlashes.Count; i++)
                                        {
                                            activeFlashes[i].GetComponent<SpriteRenderer>().enabled = prevEn[i];
                                        }

                                        Vector3 mScreen = camera.WorldToScreenPoint(activeFlashes[activeFlashes.Count - 1].transform.position);
                                        int flashPx = 0;
                                        int nearPx = 0;
                                        int overlapPx = 0;
                                        Color32 bg = new Color32(36, 41, 51, 255);

                                        int minX = Mathf.Max(0, Mathf.RoundToInt(mScreen.x) - 40);
                                        int maxX = Mathf.Min(rtW - 1, Mathf.RoundToInt(mScreen.x) + 40);
                                        int minY = Mathf.Max(0, Mathf.RoundToInt(mScreen.y) - 40);
                                        int maxY = Mathf.Min(rtH - 1, Mathf.RoundToInt(mScreen.y) + 40);

                                        for (int y = minY; y <= maxY; y++)
                                        {
                                            int row = y * rtW;
                                            for (int x = minX; x <= maxX; x++)
                                            {
                                                int idx = row + x;
                                                int diff = Mathf.Abs(withFlash[idx].r - withoutFlash[idx].r) +
                                                           Mathf.Abs(withFlash[idx].g - withoutFlash[idx].g) +
                                                           Mathf.Abs(withFlash[idx].b - withoutFlash[idx].b);
                                                if (diff > 12)
                                                {
                                                    flashPx++;
                                                    float dx = x - mScreen.x;
                                                    float dy = y - mScreen.y;
                                                    if (dx * dx + dy * dy <= 36f) // 반경 6px = 무기에 가장 가까운 부분
                                                    {
                                                        nearPx++;
                                                        int bgDiff = Mathf.Abs(withoutFlash[idx].r - bg.r) +
                                                                     Mathf.Abs(withoutFlash[idx].g - bg.g) +
                                                                     Mathf.Abs(withoutFlash[idx].b - bg.b);
                                                        if (bgDiff > 15) overlapPx++;
                                                    }
                                                }
                                            }
                                        }

                                        if (nearPx < nearMin) nearMin = nearPx;
                                        if (nearPx > nearMax) nearMax = nearPx;
                                        if (nearPx == 0) nearZero++;
                                        if (overlapPx > 0) bodyOverlapFrames++;
                                        nearCounts.Add(nearPx);
                                        if (prevFlashPx >= 0)
                                        {
                                            int sw = Mathf.Abs(flashPx - prevFlashPx);
                                            if (sw > maxSwing) maxSwing = sw;
                                        }
                                        prevFlashPx = flashPx;
                                    });

                                if (nearMin == int.MaxValue) nearMin = 0;
                                float std = ComputeStd(nearCounts);
                                summarySb.AppendLine(
                                    $"{b.Name,-20} | {ang,5:0} | {flashFrames,11} | {nearMin,12} | {nearMax,12} | {std,12:0.0} | {nearZero,19} | {bodyOverlapFrames,17} | {maxSwing,15}");
                            }
                        }
                    }

                    // 1920x1080 (실제 GameView 화질)에서 핵심 8장 연속 캡처 저장!
                    if (rIdx == 1)
                    {
                        // 캡처 1: Plasma, 몸체 Right 유지, 조준 27도, Move=E (steady-state), 60fps
                        Capture8Frames(pool, poolRoot, cam, followCam, playerObj, playerSr, playerRb,
                            eightDir, combat, drone, sortingSync, runtime,
                            rotaryRelic, plasmaRelic, burstRelic, shieldRelic, thrusterRelic,
                            plasmaBuild, 27f, 0, 5f, 60, 1, steadyState: true, startFrame: 8,
                            rt, readTex, rtW, rtH, cropW, cropH, zoomScale, animEventFiresInEditMode,
                            "cap_plasma_27deg_stayRight_moveE", summarySb);

                        // 캡처 2: Plasma, 비교군 0도, Move=E (steady-state), 60fps
                        Capture8Frames(pool, poolRoot, cam, followCam, playerObj, playerSr, playerRb,
                            eightDir, combat, drone, sortingSync, runtime,
                            rotaryRelic, plasmaRelic, burstRelic, shieldRelic, thrusterRelic,
                            plasmaBuild, 0f, 0, 5f, 60, 1, steadyState: true, startFrame: 8,
                            rt, readTex, rtW, rtH, cropW, cropH, zoomScale, animEventFiresInEditMode,
                            "cap_plasma_0deg_stayRight_moveE", summarySb);

                        // 캡처 3: Gatling, 몸체 Right 유지, 조준 27도, Move=E (steady-state), 60fps
                        Capture8Frames(pool, poolRoot, cam, followCam, playerObj, playerSr, playerRb,
                            eightDir, combat, drone, sortingSync, runtime,
                            rotaryRelic, plasmaRelic, burstRelic, shieldRelic, thrusterRelic,
                            gatlingBuild, 27f, 0, 5f, 60, 1, steadyState: true, startFrame: 8,
                            rt, readTex, rtW, rtH, cropW, cropH, zoomScale, animEventFiresInEditMode,
                            "cap_gatling_27deg_stayRight_moveE", summarySb);

                        // 캡처 4: Gatling, 실제 고정 마우스 화면 좌표로 Move=E 시작 시 27도 -> 28.5도 초과 전환 순간 (Right -> UpRight 정렬/위치 튐!)
                        Capture8Frames(pool, poolRoot, cam, followCam, playerObj, playerSr, playerRb,
                            eightDir, combat, drone, sortingSync, runtime,
                            rotaryRelic, plasmaRelic, burstRelic, shieldRelic, thrusterRelic,
                            gatlingBuild, 27f, 0, 5f, 60, 1, steadyState: false, startFrame: 2,
                            rt, readTex, rtW, rtH, cropW, cropH, zoomScale, animEventFiresInEditMode,
                            "cap_gatling_27deg_transition_moveE", summarySb);

                        // 캡처 5: Plasma, 실제 고정 마우스 화면 좌표로 Move=E 시작 시 27도 -> 28.5도 초과 전환 순간 (Right -> UpRight 위치 튐!)
                        Capture8Frames(pool, poolRoot, cam, followCam, playerObj, playerSr, playerRb,
                            eightDir, combat, drone, sortingSync, runtime,
                            rotaryRelic, plasmaRelic, burstRelic, shieldRelic, thrusterRelic,
                            plasmaBuild, 27f, 0, 5f, 60, 1, steadyState: false, startFrame: 2,
                            rt, readTex, rtW, rtH, cropW, cropH, zoomScale, animEventFiresInEditMode,
                            "cap_plasma_27deg_transition_moveE", summarySb);

                        // 캡처 6: Gatling+Plasma+Burst, 몸체 Right 유지, 조준 27도, Move=E, 60fps
                        Capture8Frames(pool, poolRoot, cam, followCam, playerObj, playerSr, playerRb,
                            eightDir, combat, drone, sortingSync, runtime,
                            rotaryRelic, plasmaRelic, burstRelic, shieldRelic, thrusterRelic,
                            gatPlasmaBurstBuild, 27f, 0, 5f, 60, 1, steadyState: true, startFrame: 8,
                            rt, readTex, rtW, rtH, cropW, cropH, zoomScale, animEventFiresInEditMode,
                            "cap_gatplasma_burst_27deg_stayRight_moveE", summarySb);
                    }
                }
                finally
                {
                    cam.targetTexture = prevTarget;
                    RenderTexture.active = prevActive;
                    rt.Release();
                    Object.DestroyImmediate(rt);
                    Object.DestroyImmediate(readTex);
                }
            }
        }

        private static void Capture8Frames(
            ObjectPoolManager pool, GameObject poolRoot, Camera cam, FollowCamera followCam,
            GameObject playerObj, SpriteRenderer playerSr, Rigidbody2D playerRb,
            PlayerEightDirectionSprite eightDir, PlayerCombat combat, ValkyrieWeapon drone,
            WeaponSortingOrderSync sortingSync, ValkyrieRelicRuntime runtime,
            RelicData rotaryRelic, RelicData plasmaRelic, RelicData burstRelic, RelicData shieldRelic, RelicData thrusterRelic,
            BuildConfig build, float baseAngle, int symIndex, float dist, int fps, int moveDirIdx,
            bool steadyState, int startFrame,
            RenderTexture rt, Texture2D readTex, int rtW, int rtH, int cropW, int cropH, int zoomScale,
            bool animEventFiresInEditMode, string prefix, StringBuilder summarySb)
        {
            ApplyBuild(runtime, drone, playerObj.GetComponent<PlayerManager>(), build, rotaryRelic, plasmaRelic, burstRelic, shieldRelic, thrusterRelic);
            RefreshPoolCaches(poolRoot);

            int saved = 0;
            TrialResult tr = RunSingleTrial(
                pool, poolRoot, cam, followCam, playerObj, playerSr, playerRb,
                eightDir, combat, drone, sortingSync, runtime,
                build, baseAngle, symIndex, dist, fps, moveDirIdx,
                framesToRun: startFrame + 10,
                spinupPrewarm: build.Gatling,
                animEventFiresInEditMode: animEventFiresInEditMode,
                recordFrameLog: true,
                steadyStatePreCompensateCamLag: steadyState,
                onFrameRendered: (frame, camera, pPos, activeFlashes) =>
                {
                    if (frame >= startFrame && saved < 8)
                    {
                        camera.Render();
                        RenderTexture.active = rt;
                        readTex.ReadPixels(new Rect(0, 0, rtW, rtH), 0, 0);
                        readTex.Apply(false);
                        Color32[] pixels = readTex.GetPixels32();
                        Vector3 pScreen = camera.WorldToScreenPoint(pPos);
                        SaveZoomedCropPng(pixels, rtW, rtH, Mathf.RoundToInt(pScreen.x), Mathf.RoundToInt(pScreen.y),
                            cropW, cropH, zoomScale, Path.Combine(OutputDir, $"{prefix}_f{saved:00}_frame{frame:00}.png"));
                        saved++;
                    }
                });

            summarySb.AppendLine($"\n[Capture {prefix}] anomalies={tr.AnomalyEvents.Count}");
            foreach (string ev in tr.AnomalyEvents.Take(10)) summarySb.AppendLine("  " + ev);
            for (int i = Math.Max(0, startFrame); i < Math.Min(tr.FrameRows.Count, startFrame + 9); i++)
            {
                // header is row 0, frame f is row f+1
                int rowIdx = i + 1;
                if (rowIdx < tr.FrameRows.Count) summarySb.AppendLine("  " + tr.FrameRows[rowIdx]);
            }
        }

        private static TrialResult RunSingleTrial(
            ObjectPoolManager pool,
            GameObject poolRoot,
            Camera cam,
            FollowCamera followCam,
            GameObject playerObj,
            SpriteRenderer playerSr,
            Rigidbody2D playerRb,
            PlayerEightDirectionSprite eightDir,
            PlayerCombat combat,
            ValkyrieWeapon drone,
            WeaponSortingOrderSync sortingSync,
            ValkyrieRelicRuntime runtime,
            BuildConfig build,
            float baseAngle,
            int symIndex,
            float distance,
            int fps,
            int moveDirIndex,
            int framesToRun,
            bool spinupPrewarm,
            bool animEventFiresInEditMode,
            bool recordFrameLog,
            bool steadyStatePreCompensateCamLag,
            Action<int, Camera, Vector3, List<SpriteMuzzleFlashEffect>> onFrameRendered = null)
        {
            CleanupActivePooledObjects();
            drone.ClearCasings();

            float dt = 1f / fps;
            const float fixedDt = 0.02f;
            float moveSpeed = 5f;
            Vector2 moveDir = MoveDirections[moveDirIndex];
            Vector2 playerVel = moveDir * moveSpeed;
            float targetAngleDeg = ResolveSymmetryAngle(baseAngle, symIndex);
            bool startLeft = symIndex >= 2;

            // 플레이어/카메라 원점(20000,20000) 초기화
            Vector3 playerPos = IsolatedOrigin;
            Vector3 prevPhysPos = IsolatedOrigin;
            Vector3 currPhysPos = IsolatedOrigin;
            playerObj.transform.position = playerPos;
            playerRb.position = new Vector2(IsolatedOrigin.x, IsolatedOrigin.y);
            playerRb.velocity = playerVel;
            playerSr.flipX = startLeft;

            // WeaponPoint 원점 보장 (PlayerCombat.RotateWeaponToMouse 동작과 동일)
            Transform wp = (Transform)CombatWeaponPointField?.GetValue(combat);
            if (wp != null)
            {
                wp.localPosition = Vector3.zero;
                wp.localRotation = Quaternion.identity;
                wp.localScale = Vector3.one;
            }

            // 수평(Right=2 / Left=6)에서 시작해 6도 히스테리시스 진입
            Vector2 startHorizontalAim = startLeft ? Vector2.left : Vector2.right;
            eightDir.SetAimOverrideForVerification(startHorizontalAim);
            eightDir.SyncDirectionNow();
            eightDir.StepMountPose(0f, false);
            drone.SyncPoseAndVisuals(0f);

            // 카메라 초기화
            if (steadyStatePreCompensateCamLag && followCam != null && playerVel.sqrMagnitude > 0.01f)
            {
                // Vector3.SmoothDamp(smoothTime)의 정속 이동 정상상태 지연은 정확히 v * smoothTime!
                float smoothTime = 1f / followCam.smoothSpeed;
                Vector3 steadyLag = new Vector3(playerVel.x, playerVel.y, 0f) * smoothTime;
                cam.transform.position = new Vector3(playerPos.x - steadyLag.x, playerPos.y - steadyLag.y, -10f);
                FollowCamVelocityField?.SetValue(followCam, new Vector3(playerVel.x, playerVel.y, 0f));
            }
            else
            {
                cam.transform.position = new Vector3(playerPos.x, playerPos.y, -10f);
                if (followCam != null) FollowCamVelocityField?.SetValue(followCam, Vector3.zero);
            }

            float rad = targetAngleDeg * Mathf.Deg2Rad;
            Vector3 initialMouseWorld = playerPos + new Vector3(Mathf.Cos(rad) * distance, Mathf.Sin(rad) * distance, 0f);
            Vector3 fixedMouseScreen = cam.WorldToScreenPoint(initialMouseWorld);
            fixedMouseScreen.z = 0f;

            // 드론 상태 초기화
            drone.ResetRotaryBarrelState();
            ValkyrieBurstShotsField?.SetValue(drone, 0);
            ValkyrieBurstTimerField?.SetValue(drone, 0f);
            ValkyrieNextFireLeftField?.SetValue(drone, true);
            ValkyrieLastFiredLeftField?.SetValue(drone, false);
            if (spinupPrewarm && build.Gatling)
            {
                ValkyrieRotarySpinProgressField?.SetValue(drone, 1f);
                ValkyrieTimeSinceRotaryField?.SetValue(drone, 0f);
            }
            else
            {
                ValkyrieTimeSinceRotaryField?.SetValue(drone, float.PositiveInfinity);
            }

            if (pool.HasPendingPrewarm)
            {
                while (pool.HasPendingPrewarm) pool.StepPrewarm(32);
                EnsurePooledAwake(poolRoot);
                RefreshPoolCaches(poolRoot);
            }

            TrialResult result = new TrialResult
            {
                TrialId = $"{build.Name}_ang{baseAngle:0}_{SymmetryNames[symIndex]}_d{distance:0}_fps{fps}_{MoveDirNames[moveDirIndex]}{(steadyStatePreCompensateCamLag ? "_steady" : "")}"
            };
            result.Metrics.Trials = 1;

            if (recordFrameLog)
            {
                result.FrameRows.Add(
                    "Frame,SimTime,AimDeg,DirIdx,Facing,FlipX,FiredMuzzle,LMuzPos,LMuzAng,RMuzPos,RMuzAng,ActiveFlashes,NewProj,BackSp,FrontSp,CamPos,PlayerPos,BobY");
            }

            float simTime = 0f;
            float lastSimAttackTime = -10f;
            float fixedAccum = 0f;
            int prevDirIdx = eightDir.DirectionIndex;
            List<int> dirHistory = new List<int> { prevDirIdx };

            Dictionary<int, FlashTrack> flashTracks = new Dictionary<int, FlashTrack>(16);
            List<ProjTrack> projTracks = new List<ProjTrack>(32);
            Dictionary<string, int> prevPairOrderSign = new Dictionary<string, int>(16);
            HashSet<int> preShotFlashIds = new HashSet<int>();
            HashSet<int> preShotProjIds = new HashSet<int>();

            for (int frame = 0; frame < framesToRun; frame++)
            {
                simTime += dt;
                result.Metrics.Frames++;

                // 1. FixedUpdate + Player Rigidbody2D Interpolate
                fixedAccum += dt;
                while (fixedAccum >= fixedDt)
                {
                    fixedAccum -= fixedDt;
                    prevPhysPos = currPhysPos;
                    currPhysPos += (Vector3)(playerVel * fixedDt);

                    for (int p = projTracks.Count - 1; p >= 0; p--)
                    {
                        ProjTrack pt = projTracks[p];
                        if (pt.Obj == null || !pt.Obj.activeInHierarchy)
                        {
                            projTracks.RemoveAt(p);
                            continue;
                        }
                        pt.PrevPhysPos = pt.PhysPos;
                        pt.PhysPos += pt.Velocity * fixedDt;
                        if (!pt.Interpolate)
                        {
                            pt.Obj.transform.position = new Vector3(pt.PhysPos.x, pt.PhysPos.y, 0f);
                        }
                    }
                }
                float interpAlpha = fixedAccum / fixedDt;
                for (int p = 0; p < projTracks.Count; p++)
                {
                    ProjTrack pt = projTracks[p];
                    if (pt.Interpolate && pt.Obj != null && pt.Obj.activeInHierarchy)
                    {
                        Vector2 interpPos = Vector2.Lerp(pt.PrevPhysPos, pt.PhysPos, interpAlpha);
                        pt.Obj.transform.position = new Vector3(interpPos.x, interpPos.y, 0f);
                    }
                }
                Vector3 prevPlayerPos = playerPos;
                playerPos = Vector3.Lerp(prevPhysPos, currPhysPos, interpAlpha);
                Vector3 playerFrameDelta = playerPos - prevPlayerPos;
                playerObj.transform.position = playerPos;
                playerRb.position = new Vector2(currPhysPos.x, currPhysPos.y);
                playerRb.velocity = playerVel;

                // 투사체 수명/애니메이션 진행
                for (int p = projTracks.Count - 1; p >= 0; p--)
                {
                    ProjTrack pt = projTracks[p];
                    if (pt.Obj == null || !pt.Obj.activeInHierarchy)
                    {
                        projTracks.RemoveAt(p);
                        continue;
                    }
                    pt.Age += dt;
                    if (!pt.CheckedNextFrame && frame > pt.SpawnSimFrame)
                    {
                        pt.CheckedNextFrame = true;
                        if (!pt.Obj.activeInHierarchy)
                        {
                            result.Metrics.ProjInstantDespawnCount++;
                            RecordAnomaly(result, frame, $"ProjInstantDespawn id={pt.InstanceId}");
                        }
                    }
                    if (pt.Age >= 2f)
                    {
                        if (pt.Col != null)
                        {
                            pt.Col.ReturnToPool();
                            CollisionReturnedField?.SetValue(pt.Col, false);
                        }
                        else pt.Obj.SetActive(false);
                        projTracks.RemoveAt(p);
                    }
                    else if (pt.Anim != null && pt.Anim.runtimeAnimatorController != null)
                    {
                        pt.Anim.Update(dt);
                    }
                }

                // Update 시점 마우스 월드 좌표 (FollowCamera LateUpdate 전 -> 직전 프레임 카메라 기준)
                Vector3 mouseWorldUpdate = cam.ScreenToWorldPoint(fixedMouseScreen);
                mouseWorldUpdate.z = 0f;
                Vector2 aimUpdate = (Vector2)(mouseWorldUpdate - playerPos);
                float aimDegUpdate = Mathf.Atan2(aimUpdate.y, aimUpdate.x) * Mathf.Rad2Deg;

                preShotFlashIds.Clear();
                for (int i = 0; i < cachedPoolFlashes.Length; i++)
                {
                    if (cachedPoolFlashes[i] != null && cachedPoolFlashes[i].gameObject.activeInHierarchy)
                        preShotFlashIds.Add(cachedPoolFlashes[i].GetInstanceID());
                }
                preShotProjIds.Clear();
                for (int i = 0; i < cachedPoolProjs.Length; i++)
                {
                    if (cachedPoolProjs[i] != null && cachedPoolProjs[i].gameObject.activeInHierarchy)
                        preShotProjIds.Add(cachedPoolProjs[i].gameObject.GetInstanceID());
                }

                string firedMuzzle = "None";

                // 2. ValkyrieWeapon.Update() (-90)
                // 플레이 모드에서는 Update 시점에도 현재 마우스 좌표로 SyncDirectionNow()가 동작합니다.
                eightDir.SetAimOverrideForVerification(aimUpdate);
                drone.StepRotaryBarrel(dt);
                int burstBefore = drone.PendingBurstShots;
                Vector3 burstTargetBefore = (Vector3)ValkyrieBurstTargetField.GetValue(drone);
                drone.StepBurst(dt);
                int burstAfter = drone.PendingBurstShots;
                if (burstAfter < burstBefore)
                {
                    result.Metrics.ShotsFired += (burstBefore - burstAfter);
                    firedMuzzle = drone.LastFiredLeft ? "Left(Burst)" : "Right(Burst)";
                    Vector2 toBurstTarget = (Vector2)(burstTargetBefore - playerPos);
                    if (toBurstTarget.sqrMagnitude > 0.0001f && aimUpdate.sqrMagnitude > 0.0001f)
                    {
                        float drift = Mathf.Abs(Vector2.SignedAngle(aimUpdate, toBurstTarget));
                        if (drift > 15f)
                        {
                            result.Metrics.BurstTargetDriftOver15DegCount++;
                            RecordAnomaly(result, frame, $"BurstTargetDrift={drift:0.0}deg aim={aimDegUpdate:0.0}");
                        }
                    }
                }

                // 3. PlayerController.Update() (0): HandleSpriteFlip
                if (mouseWorldUpdate.x > playerPos.x && playerSr.flipX) playerSr.flipX = false;
                else if (mouseWorldUpdate.x < playerPos.x && !playerSr.flipX) playerSr.flipX = true;

                // 4. PlayerCombat.Update() (0): Attack
                float effCd = drone.CurrentEffectiveCooldown;
                if (simTime - lastSimAttackTime >= effCd - 0.00001f)
                {
                    float elapsedSinceLast = simTime - lastSimAttackTime;
                    WeaponLastAttackTimeField.SetValue(drone, Time.time - elapsedSinceLast);

                    Vector2 fireDir = aimUpdate.sqrMagnitude > 0.0001f ? aimUpdate.normalized : (startLeft ? Vector2.left : Vector2.right);
                    drone.Attack(fireDir, mouseWorldUpdate);

                    if (build.Gatling)
                    {
                        float overrun = elapsedSinceLast - effCd;
                        float holdWindow = Mathf.Max(0.25f, effCd * 1.5f);
                        float tsr = (float)ValkyrieTimeSinceRotaryField.GetValue(drone);
                        float carry = (overrun > 0f && tsr <= holdWindow)
                            ? Mathf.Min(overrun, Mathf.Min(dt, effCd * 0.99f))
                            : 0f;
                        lastSimAttackTime = simTime - carry;
                    }
                    else
                    {
                        lastSimAttackTime = simTime;
                    }

                    result.Metrics.ShotsFired++;
                    string mainSide = drone.LastFiredLeft ? "Left" : "Right";
                    firedMuzzle = firedMuzzle == "None" ? mainSide : firedMuzzle + "+" + mainSide;
                }

                // 5. ValkyrieRelicRuntime.Update() (0)
                runtime.StepSimulation(dt);

                // 신규 불꽃 등록 & 풀 가로채기 검사
                int activeFlashesPreLateCount = 0;
                for (int i = 0; i < cachedPoolFlashes.Length; i++)
                {
                    SpriteMuzzleFlashEffect fl = cachedPoolFlashes[i];
                    if (fl == null || !fl.gameObject.activeInHierarchy) continue;
                    bool isPlaying = (bool)FlashPlayingField.GetValue(fl);
                    if (!isPlaying) continue;
                    activeFlashesPreLateCount++;

                    int id = fl.GetInstanceID();
                    Transform m = (Transform)FlashMuzzleField.GetValue(fl);
                    string side = m == drone.LeftMuzzle ? "Left" : (m == drone.RightMuzzle ? "Right" : "Other");

                    if (!preShotFlashIds.Contains(id))
                    {
                        SpriteRenderer fsr = fl.GetComponent<SpriteRenderer>();
                        flashTracks[id] = new FlashTrack
                        {
                            Effect = fl,
                            Renderer = fsr,
                            Animator = (Animator)FlashAnimatorField.GetValue(fl),
                            InstanceId = id,
                            SpawnSimFrame = frame,
                            MuzzleSide = side,
                            PrevPos = fl.transform.position,
                            PrevAngle = NormalizeAngle(fl.transform.eulerAngles.z),
                            PrevFlipY = fsr.flipY,
                            PrevOrder = fsr.sortingOrder,
                            LastElapsed = 0f
                        };
                    }
                    else if (flashTracks.TryGetValue(id, out FlashTrack existing))
                    {
                        float el = (float)FlashElapsedField.GetValue(fl);
                        if (existing.LastElapsed > 0.001f && el <= 0.0001f)
                        {
                            result.Metrics.PoolStealCount++;
                            RecordAnomaly(result, frame, $"PoolSteal flashId={id} side={side} prevEl={existing.LastElapsed:0.000}");
                            existing.SpawnSimFrame = frame;
                            existing.MuzzleSide = side;
                        }
                    }
                }

                // 신규 투사체 등록
                List<string> newProjSummaries = recordFrameLog ? new List<string>(4) : null;
                for (int i = 0; i < cachedPoolProjs.Length; i++)
                {
                    CollisionObject col = cachedPoolProjs[i];
                    if (col == null || !col.gameObject.activeInHierarchy) continue;
                    int id = col.gameObject.GetInstanceID();
                    if (!preShotProjIds.Contains(id))
                    {
                        Rigidbody2D prb = col.GetComponent<Rigidbody2D>();
                        projTracks.Add(new ProjTrack
                        {
                            Obj = col.gameObject,
                            Col = col,
                            Anim = col.GetComponent<Animator>(),
                            SortingOrderCtrl = col.GetComponent<ValkyrieProjectileSortingOrder>(),
                            InstanceId = id,
                            SpawnSimFrame = frame,
                            Age = 0f,
                            Velocity = prb != null ? prb.velocity : Vector2.zero,
                            PrevPhysPos = col.transform.position,
                            PhysPos = col.transform.position,
                            Interpolate = prb != null && prb.interpolation == RigidbodyInterpolation2D.Interpolate,
                            CheckedNextFrame = false
                        });
                        if (newProjSummaries != null)
                        {
                            SpriteRenderer psr = col.GetComponent<SpriteRenderer>();
                            newProjSummaries.Add($"id{id}@({col.transform.position.x - IsolatedOrigin.x:0.00},{col.transform.position.y - IsolatedOrigin.y:0.00})o{(psr != null ? psr.sortingOrder : -1)}a{col.gameObject.activeInHierarchy}");
                        }
                    }
                }

                // 6. PlayerEightDirectionSprite.LateUpdate() (-100)
                for (int p = 0; p < projTracks.Count; p++)
                {
                    if (projTracks[p].Obj != null && projTracks[p].Obj.activeInHierarchy)
                    {
                        projTracks[p].SortingOrderCtrl?.StepSortingCheck();
                    }
                }
                Vector3 mouseWorldLate = cam.ScreenToWorldPoint(fixedMouseScreen);
                mouseWorldLate.z = 0f;
                Vector2 aimLate = (Vector2)(mouseWorldLate - playerPos);
                eightDir.SetAimOverrideForVerification(aimLate);
                eightDir.SyncDirectionNow();
                eightDir.StepMountPose(dt, false);

                int currDirIdx = eightDir.DirectionIndex;
                if (currDirIdx != prevDirIdx)
                {
                    if (dirHistory.Count >= 2 && dirHistory[dirHistory.Count - 2] == currDirIdx)
                    {
                        result.Metrics.DirectionOscillationCount++;
                        RecordAnomaly(result, frame, $"DirectionOscillation {dirHistory[dirHistory.Count - 2]}->{prevDirIdx}->{currDirIdx} aim={aimDegUpdate:0.0}");
                    }
                    dirHistory.Add(currDirIdx);

                    if (activeFlashesPreLateCount > 0)
                    {
                        result.Metrics.FacingChangeDuringFlashCount++;
                        RecordAnomaly(result, frame, $"FacingChangeDuringFlash dir {prevDirIdx}->{currDirIdx} activeFlashes={activeFlashesPreLateCount} aim={aimDegUpdate:0.0}");
                    }
                    prevDirIdx = currDirIdx;
                }

                // 7. ValkyrieWeapon.LateUpdate() (-90)
                float prevBob = drone.CurrentVerticalOffset;
                drone.SyncPoseAndVisuals(dt);
                float bobDelta = drone.CurrentVerticalOffset - prevBob;

                // 8. PlayerCombat.LateUpdate() (0)
                CombatUpdateSortingMethod?.Invoke(combat, null);

                // 9. FollowCamera.LateUpdate() (0)
                if (followCam != null)
                {
                    Vector3 camVel = (Vector3)FollowCamVelocityField.GetValue(followCam);
                    Vector3 targetCamPos = new Vector3(playerPos.x + followCam.offset.x, playerPos.y + followCam.offset.y, followCam.offset.z);
                    cam.transform.position = Vector3.SmoothDamp(cam.transform.position, targetCamPos, ref camVel, 1f / followCam.smoothSpeed, Mathf.Infinity, dt);
                    FollowCamVelocityField.SetValue(followCam, camVel);
                }

                // 10. ValkyrieRelicRuntime.LateUpdate() (0)
                RuntimeSyncShieldMethod?.Invoke(runtime, null);

                // 11. WeaponSortingOrderSync.LateUpdate() (1000)
                SortingSyncLateUpdateMethod?.Invoke(sortingSync, null);

                // 12. SpriteMuzzleFlashEffect.LateUpdate() (1100)
                activeFlashBuf.Clear();
                for (int i = 0; i < cachedPoolFlashes.Length; i++)
                {
                    SpriteMuzzleFlashEffect fl = cachedPoolFlashes[i];
                    if (fl == null || !fl.gameObject.activeInHierarchy) continue;
                    int id = fl.GetInstanceID();
                    if (!flashTracks.TryGetValue(id, out FlashTrack track)) continue;
                    bool playing = (bool)FlashPlayingField.GetValue(fl);
                    if (!playing) continue;

                    Transform m = (Transform)FlashMuzzleField.GetValue(fl);
                    bool hasM = (bool)FlashHasMuzzleField.GetValue(fl);
                    if (hasM && (m == null || !m.gameObject.activeInHierarchy))
                    {
                        FlashReturnEffectMethod.Invoke(fl, null);
                        flashTracks.Remove(id);
                        continue;
                    }

                    if (frame != track.SpawnSimFrame)
                    {
                        float el = (float)FlashElapsedField.GetValue(fl) + dt;
                        FlashElapsedField.SetValue(fl, el);
                        if (track.Animator != null) track.Animator.Update(dt);

                        bool stillPlaying = (bool)FlashPlayingField.GetValue(fl);
                        float clipEventTime = fl.Duration > 0.1f ? 0.14f : 0.07f;
                        if (stillPlaying && !animEventFiresInEditMode && el >= clipEventTime - 0.0001f)
                        {
                            fl.AnimationFinished();
                            stillPlaying = false;
                        }
                        if (stillPlaying && el >= fl.Duration + 0.05f)
                        {
                            FlashReturnEffectMethod.Invoke(fl, null);
                            stillPlaying = false;
                        }
                        if (!stillPlaying)
                        {
                            float expectedMin = fl.Duration > 0.1f ? 0.12f : 0.055f;
                            if (el < expectedMin)
                            {
                                result.Metrics.EarlyCutoffCount++;
                                RecordAnomaly(result, frame, $"EarlyCutoff id={id} side={track.MuzzleSide} el={el:0.000}");
                            }
                            flashTracks.Remove(id);
                            continue;
                        }
                    }

                    if ((bool)FlashPlayingField.GetValue(fl))
                    {
                        FlashFollowMuzzleMethod.Invoke(fl, null);
                        activeFlashBuf.Add(fl);
                    }
                }

                // 13. 프레임 말 계측
                int leftCount = 0;
                int rightCount = 0;
                List<string> flashDescList = recordFrameLog ? new List<string>(4) : null;

                for (int i = 0; i < activeFlashBuf.Count; i++)
                {
                    SpriteMuzzleFlashEffect fl = activeFlashBuf[i];
                    int id = fl.GetInstanceID();
                    if (!flashTracks.TryGetValue(id, out FlashTrack track)) continue;

                    SpriteRenderer sr = track.Renderer;
                    float el = (float)FlashElapsedField.GetValue(fl);
                    Vector3 currPos = fl.transform.position;
                    float currAng = NormalizeAngle(fl.transform.eulerAngles.z);
                    bool currFlipY = sr.flipY;
                    int currOrder = sr.sortingOrder;

                    if (track.MuzzleSide == "Left") leftCount++;
                    else if (track.MuzzleSide == "Right") rightCount++;

                    if (frame > track.SpawnSimFrame)
                    {
                        Vector3 expectedPos = track.PrevPos + playerFrameDelta + new Vector3(0f, bobDelta, 0f);
                        float posErr = Vector3.Distance(currPos, expectedPos);
                        float angDiff = Mathf.Abs(Mathf.DeltaAngle(track.PrevAngle, currAng));

                        if (posErr > 0.03f)
                        {
                            result.Metrics.PosJumpCount++;
                            if (posErr > result.Metrics.MaxPosJumpUnits) result.Metrics.MaxPosJumpUnits = posErr;
                            RecordAnomaly(result, frame, $"PosJump id={id} side={track.MuzzleSide} err={posErr:0.000}");
                        }
                        if (angDiff > 3f)
                        {
                            result.Metrics.AngleJumpCount++;
                            if (angDiff > result.Metrics.MaxAngleJumpDeg) result.Metrics.MaxAngleJumpDeg = angDiff;
                            RecordAnomaly(result, frame, $"AngleJump id={id} side={track.MuzzleSide} dAng={angDiff:0.0} prev={track.PrevAngle:0.0} curr={currAng:0.0}");
                        }
                        if (currFlipY != track.PrevFlipY)
                        {
                            result.Metrics.FlipYFlipCount++;
                            RecordAnomaly(result, frame, $"FlipYFlip id={id} side={track.MuzzleSide} {track.PrevFlipY}->{currFlipY}");
                        }
                        if (currOrder != track.PrevOrder)
                        {
                            result.Metrics.SortingFlipCount++;
                            RecordAnomaly(result, frame, $"SortingOrderFlip id={id} side={track.MuzzleSide} {track.PrevOrder}->{currOrder} facing={drone.CurrentFacing}");
                        }
                    }

                    if (drone.CurrentFacing == ValkyrieFacing.Right)
                    {
                        float barrelAngle = drone.CurrentFlipX ? 180f : 0f;
                        float mismatch = Mathf.Abs(Mathf.DeltaAngle(barrelAngle, currAng));
                        if (mismatch > result.Metrics.MaxHorizontalAimDiffDeg)
                            result.Metrics.MaxHorizontalAimDiffDeg = mismatch;
                        if (mismatch > 15f)
                            result.Metrics.HorizontalAimOver15DegFrames++;
                    }

                    track.PrevPos = currPos;
                    track.PrevAngle = currAng;
                    track.PrevFlipY = currFlipY;
                    track.PrevOrder = currOrder;
                    track.LastElapsed = el;

                    if (flashDescList != null)
                    {
                        string spName = sr.sprite != null ? sr.sprite.name : "null";
                        flashDescList.Add($"id{id}:{track.MuzzleSide}:{spName}@({currPos.x - IsolatedOrigin.x:0.00},{currPos.y - IsolatedOrigin.y:0.00})a{currAng:0.0}fY{(currFlipY ? 1 : 0)}o{currOrder}t{el:0.000}");
                    }
                }

                if (leftCount >= 2 || rightCount >= 2) result.Metrics.SameMuzzleOverlapFrames++;
                if (leftCount >= 1 && rightCount >= 1) result.Metrics.TwoMuzzleSimultaneousFrames++;

                for (int i = 0; i < activeFlashBuf.Count; i++)
                {
                    for (int j = i + 1; j < activeFlashBuf.Count; j++)
                    {
                        SpriteRenderer sri = activeFlashBuf[i].GetComponent<SpriteRenderer>();
                        SpriteRenderer srj = activeFlashBuf[j].GetComponent<SpriteRenderer>();
                        if (sri.sortingOrder != srj.sortingOrder) continue;
                        int idA = activeFlashBuf[i].GetInstanceID();
                        int idB = activeFlashBuf[j].GetInstanceID();
                        string pairKey = idA < idB ? $"{idA}_{idB}" : $"{idB}_{idA}";
                        float yDiff = idA < idB
                            ? (activeFlashBuf[i].transform.position.y - activeFlashBuf[j].transform.position.y)
                            : (activeFlashBuf[j].transform.position.y - activeFlashBuf[i].transform.position.y);
                        int sign = yDiff > 0.00001f ? 1 : (yDiff < -0.00001f ? -1 : 0);
                        if (prevPairOrderSign.TryGetValue(pairKey, out int prevSign) && prevSign != 0 && sign != 0 && prevSign != sign)
                        {
                            result.Metrics.EqualOrderYFlipCount++;
                            RecordAnomaly(result, frame, $"EqualOrderYFlip pair={pairKey} order={sri.sortingOrder}");
                        }
                        if (sign != 0) prevPairOrderSign[pairKey] = sign;
                    }
                }

                if (recordFrameLog)
                {
                    string backSp = drone.BackRenderer != null && drone.BackRenderer.sprite != null ? drone.BackRenderer.sprite.name : "null";
                    string frontSp = drone.FrontRenderer != null && drone.FrontRenderer.sprite != null ? drone.FrontRenderer.sprite.name : "null";
                    string glowSp = drone.ShieldGlowFrontRenderer != null && drone.ShieldGlowFrontRenderer.enabled && drone.ShieldGlowFrontRenderer.sprite != null
                        ? drone.ShieldGlowFrontRenderer.sprite.name : "off";
                    result.FrameRows.Add(string.Format(
                        CultureInfo.InvariantCulture,
                        "{0},{1:0.0000},{2:0.00},{3},{4},{5},{6},({7:0.000},{8:0.000}),{9:0.0},({10:0.000},{11:0.000}),{12:0.0},[{13}],[{14}],{15},{16}/{17},({18:0.00},{19:0.00}),({20:0.00},{21:0.00}),{22:0.0000}",
                        frame, simTime, aimDegUpdate, currDirIdx, drone.CurrentFacing, drone.CurrentFlipX ? 1 : 0, firedMuzzle,
                        drone.LeftMuzzle.position.x - IsolatedOrigin.x, drone.LeftMuzzle.position.y - IsolatedOrigin.y, NormalizeAngle(drone.LeftMuzzle.eulerAngles.z),
                        drone.RightMuzzle.position.x - IsolatedOrigin.x, drone.RightMuzzle.position.y - IsolatedOrigin.y, NormalizeAngle(drone.RightMuzzle.eulerAngles.z),
                        string.Join(";", flashDescList),
                        string.Join(";", newProjSummaries),
                        backSp, frontSp, glowSp,
                        cam.transform.position.x - IsolatedOrigin.x, cam.transform.position.y - IsolatedOrigin.y,
                        playerPos.x - IsolatedOrigin.x, playerPos.y - IsolatedOrigin.y, drone.CurrentVerticalOffset));
                }

                onFrameRendered?.Invoke(frame, cam, playerPos, activeFlashBuf);
            }

            return result;
        }

        private static bool CheckAnimatorEventInEditMode(ObjectPoolManager pool, ValkyrieWeapon drone)
        {
            GameObject muzzlePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Gameplay/Combat/VFX/ValkyrieMuzzle.prefab");
            if (muzzlePrefab == null) return false;
            GameObject inst = pool.SpawnFromPool(muzzlePrefab, IsolatedOrigin, Quaternion.identity);
            SpriteMuzzleFlashEffect flash = inst.GetComponent<SpriteMuzzleFlashEffect>();
            flash.Play(pool, drone.LeftMuzzle, muzzlePrefab.transform.localPosition);
            Animator anim = (Animator)FlashAnimatorField.GetValue(flash);
            bool returnedByEvent = false;
            for (int i = 0; i < 12; i++)
            {
                anim.Update(0.0166667f);
                if (!(bool)FlashPlayingField.GetValue(flash))
                {
                    returnedByEvent = true;
                    break;
                }
            }
            if (inst.activeSelf) FlashReturnEffectMethod.Invoke(flash, null);
            return returnedByEvent;
        }

        private static List<BuildConfig> BuildConfigs()
        {
            List<BuildConfig> list = new List<BuildConfig>();
            bool[] bools = { false, true };
            foreach (bool gat in bools)
            foreach (bool pla in bools)
            foreach (bool bst in bools)
            foreach (bool shd in bools)
            {
                List<string> parts = new List<string>();
                if (gat) parts.Add("Gatling");
                if (pla) parts.Add("Plasma");
                if (parts.Count == 0) parts.Add("Base");
                if (bst) parts.Add("Burst");
                if (shd) parts.Add("Shield");
                list.Add(new BuildConfig { Name = string.Join("+", parts), Gatling = gat, Plasma = pla, Burst = bst, Shield = shd });
            }
            return list;
        }

        private static void ApplyBuild(
            ValkyrieRelicRuntime runtime, ValkyrieWeapon drone, PlayerManager pm, BuildConfig build,
            RelicData rotaryRelic, RelicData plasmaRelic, RelicData burstRelic, RelicData shieldRelic, RelicData thrusterRelic)
        {
            RemoveRelicIfPresent(rotaryRelic, pm);
            RemoveRelicIfPresent(plasmaRelic, pm);
            RemoveRelicIfPresent(burstRelic, pm);
            RemoveRelicIfPresent(shieldRelic, pm);
            RemoveRelicIfPresent(thrusterRelic, pm);
            runtime.FlushPendingRemovals();
            drone.ResetRotaryBarrelState();

            if (build.Gatling) ApplyRelicIfPresent(rotaryRelic, pm, 1);
            if (build.Plasma) ApplyRelicIfPresent(plasmaRelic, pm, 1);
            if (build.Burst) ApplyRelicIfPresent(burstRelic, pm, 1);
            if (build.Shield)
            {
                ApplyRelicIfPresent(shieldRelic, pm, 1);
                runtime.StepSimulation(8f);
                runtime.StepSimulation(0.5f);
            }
            if (build.Thruster) ApplyRelicIfPresent(thrusterRelic, pm, 1);

            runtime.FlushPendingRemovals();
            drone.BindRelicRuntime(runtime);
            drone.RequestPoolPrewarm();
        }

        private static void ApplyRelicIfPresent(RelicData relic, PlayerManager pm, int level)
        {
            if (relic == null || relic.effectModules == null) return;
            foreach (var mod in relic.effectModules)
            {
                if (mod.effects == null) continue;
                foreach (var eff in mod.effects) eff?.ApplyEffect(pm, level);
            }
        }

        private static void RemoveRelicIfPresent(RelicData relic, PlayerManager pm)
        {
            if (relic == null || relic.effectModules == null) return;
            foreach (var mod in relic.effectModules)
            {
                if (mod.effects == null) continue;
                foreach (var eff in mod.effects) eff?.RemoveEffect(pm, 1);
            }
        }

        private static float ResolveSymmetryAngle(float baseAngle, int symIndex)
        {
            switch (symIndex)
            {
                case 0: return baseAngle;
                case 1: return -baseAngle;
                case 2: return 180f - baseAngle;
                default: return -(180f - baseAngle);
            }
        }

        private static void RefreshPoolCaches(GameObject poolRoot)
        {
            if (poolRoot == null) return;
            cachedPoolFlashes = poolRoot.GetComponentsInChildren<SpriteMuzzleFlashEffect>(true);
            cachedPoolProjs = poolRoot.GetComponentsInChildren<CollisionObject>(true);
        }

        private static void CleanupActivePooledObjects()
        {
            for (int i = 0; i < cachedPoolFlashes.Length; i++)
            {
                if (cachedPoolFlashes[i] != null && cachedPoolFlashes[i].gameObject.activeInHierarchy)
                    FlashReturnEffectMethod.Invoke(cachedPoolFlashes[i], null);
            }
            for (int i = 0; i < cachedPoolProjs.Length; i++)
            {
                if (cachedPoolProjs[i] != null && cachedPoolProjs[i].gameObject.activeInHierarchy)
                {
                    cachedPoolProjs[i].ReturnToPool();
                    CollisionReturnedField?.SetValue(cachedPoolProjs[i], false);
                }
            }
        }

        private static void SaveZoomedCropPng(
            Color32[] src, int srcW, int srcH, int centerX, int centerY,
            int cropW, int cropH, int scale, string path)
        {
            int startX = Mathf.Clamp(centerX - cropW / 2, 0, Mathf.Max(0, srcW - cropW));
            int startY = Mathf.Clamp(centerY - cropH / 2, 0, Mathf.Max(0, srcH - cropH));
            int outW = cropW * scale;
            int outH = cropH * scale;
            Color32[] dst = new Color32[outW * outH];

            for (int cy = 0; cy < cropH; cy++)
            {
                int sy = Mathf.Clamp(startY + cy, 0, srcH - 1);
                for (int cx = 0; cx < cropW; cx++)
                {
                    int sx = Mathf.Clamp(startX + cx, 0, srcW - 1);
                    Color32 col = src[sy * srcW + sx];
                    for (int dy = 0; dy < scale; dy++)
                    {
                        int outRow = (cy * scale + dy) * outW + cx * scale;
                        for (int dx = 0; dx < scale; dx++) dst[outRow + dx] = col;
                    }
                }
            }

            Texture2D outTex = new Texture2D(outW, outH, TextureFormat.RGBA32, false);
            outTex.SetPixels32(dst);
            outTex.Apply(false);
            File.WriteAllBytes(path, outTex.EncodeToPNG());
            Object.DestroyImmediate(outTex);
        }

        private static float ComputeStd(List<int> vals)
        {
            if (vals == null || vals.Count == 0) return 0f;
            float mean = 0f;
            for (int i = 0; i < vals.Count; i++) mean += vals[i];
            mean /= vals.Count;
            float sumSq = 0f;
            for (int i = 0; i < vals.Count; i++)
            {
                float d = vals[i] - mean;
                sumSq += d * d;
            }
            return Mathf.Sqrt(sumSq / vals.Count);
        }

        private static void RecordAnomaly(TrialResult tr, int frame, string msg)
        {
            if (tr.FirstAnomalyFrame < 0) tr.FirstAnomalyFrame = frame;
            if (tr.AnomalyEvents.Count < 80) tr.AnomalyEvents.Add($"f{frame}: {msg}");
        }

        private static void Accumulate(AngleMetrics dst, AngleMetrics src)
        {
            dst.Trials += src.Trials;
            dst.Frames += src.Frames;
            dst.ShotsFired += src.ShotsFired;
            dst.SortingFlipCount += src.SortingFlipCount;
            dst.EqualOrderYFlipCount += src.EqualOrderYFlipCount;
            dst.PosJumpCount += src.PosJumpCount;
            dst.AngleJumpCount += src.AngleJumpCount;
            dst.FlipYFlipCount += src.FlipYFlipCount;
            dst.SameMuzzleOverlapFrames += src.SameMuzzleOverlapFrames;
            dst.TwoMuzzleSimultaneousFrames += src.TwoMuzzleSimultaneousFrames;
            dst.EarlyCutoffCount += src.EarlyCutoffCount;
            dst.PoolStealCount += src.PoolStealCount;
            dst.DirectionOscillationCount += src.DirectionOscillationCount;
            dst.FacingChangeDuringFlashCount += src.FacingChangeDuringFlashCount;
            dst.ProjInstantDespawnCount += src.ProjInstantDespawnCount;
            dst.BurstTargetDriftOver15DegCount += src.BurstTargetDriftOver15DegCount;
            dst.HorizontalAimOver15DegFrames += src.HorizontalAimOver15DegFrames;
            if (src.MaxAngleJumpDeg > dst.MaxAngleJumpDeg) dst.MaxAngleJumpDeg = src.MaxAngleJumpDeg;
            if (src.MaxPosJumpUnits > dst.MaxPosJumpUnits) dst.MaxPosJumpUnits = src.MaxPosJumpUnits;
            if (src.MaxHorizontalAimDiffDeg > dst.MaxHorizontalAimDiffDeg) dst.MaxHorizontalAimDiffDeg = src.MaxHorizontalAimDiffDeg;
        }

        private static void AppendBandLine(StringBuilder sb, string buildName, string band, AngleMetrics m)
        {
            sb.AppendLine(
                $"{buildName,-28} | {band,-5} | {m.ShotsFired,5} | {m.SortingFlipCount,8} | {m.EqualOrderYFlipCount,10} | " +
                $"{m.PosJumpCount,7} | {m.AngleJumpCount,4}({m.MaxAngleJumpDeg,5:0.0}) | {m.SameMuzzleOverlapFrames,9} | " +
                $"{m.EarlyCutoffCount,8} | {m.DirectionOscillationCount,6} | {m.FacingChangeDuringFlashCount,7} | {m.BurstTargetDriftOver15DegCount,13}");
        }

        private static void AppendMoveBandLine(StringBuilder sb, string moveName, string band, AngleMetrics m)
        {
            sb.AppendLine(
                $"{moveName,-7} | {band,-5} | {m.ShotsFired,5} | {m.SortingFlipCount,8} | {m.EqualOrderYFlipCount,10} | " +
                $"{m.PosJumpCount,7} | {m.AngleJumpCount,4}({m.MaxAngleJumpDeg,5:0.0}) | " +
                $"{m.DirectionOscillationCount,6} | {m.FacingChangeDuringFlashCount,7} | {m.BurstTargetDriftOver15DegCount,13}");
        }

        private static float NormalizeAngle(float deg)
        {
            deg %= 360f;
            if (deg > 180f) deg -= 360f;
            if (deg < -180f) deg += 360f;
            return deg;
        }

        private static void InvokeLifecycle(Component comp, string methodName)
        {
            if (comp == null) return;
            MethodInfo m = comp.GetType().GetMethod(methodName, AnyInstance);
            m?.Invoke(comp, null);
        }

        private static void AddPoolIfAsset(List<ObjectPoolManager.Pool> list, string assetPath, int size)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (prefab == null) return;
            list.Add(new ObjectPoolManager.Pool { tag = prefab.name, prefab = prefab, size = size });
        }

        private static void EnsurePooledAwake(GameObject poolRoot)
        {
            if (poolRoot == null) return;
            foreach (CollisionObject col in poolRoot.GetComponentsInChildren<CollisionObject>(true))
            {
                if (CollisionPiercingField?.GetValue(col) == null || CollisionBounceField?.GetValue(col) == null)
                    InvokeLifecycle(col, "Awake");
            }
            foreach (PlasmaExplosionModifier mod in poolRoot.GetComponentsInChildren<PlasmaExplosionModifier>(true))
            {
                InvokeLifecycle(mod, "Awake");
            }
        }
    }
}
