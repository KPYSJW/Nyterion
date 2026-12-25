using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using Nytherion.Core.Enums;
using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.Data.ScriptableObjects.Gacha;
using Nytherion.GamePlay.Characters.Companions;
using Nytherion.GamePlay.Combat;
using Nytherion.Gameplay.Relics.Modules;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    /// <summary>첨부된 위습·파동 시트를 소환 유물로 구성합니다.</summary>
    [InitializeOnLoad]
    public static class WispCompanionSetup
    {
        private const string Root = "Assets/Nytherion/Art/Characters/Companions/Wisp";
        private const string AnimationRoot = Root + "/Animations";
        private const string PrefabPath = "Assets/Prefabs/Gameplay/Characters/Companions/WispCompanion.prefab";
        private const string EffectPath = "Assets/Prefabs/Gameplay/Combat/VFX/WispPulse.prefab";
        private const string RelicPath = "Assets/Nytherion/Data/ScriptableObjects/Relics/SkillRelics/Wisp.asset";
        private const string Output = "output/wisp";
        private const float FrameRate = 10f;

        static WispCompanionSetup() => EditorApplication.update += ProcessRequest;

        private static void ProcessRequest()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists(Output + "/setup.request")) return;
            File.Delete(Output + "/setup.request");
            try { Setup(); }
            catch (Exception error)
            {
                Directory.CreateDirectory(Output);
                File.WriteAllText(Output + "/verification.txt", "FAIL " + error);
                Debug.LogException(error);
            }
        }

        [MenuItem("Nytherion/Setup Wisp Companion")]
        public static void Setup()
        {
            Directory.CreateDirectory(Output);
            EnsureFolder(AnimationRoot);
            Sprite[] frames = ConfigureFrames("Wisp", 48, 48);
            Sprite[] pulses = ConfigureFrames("Wisp_Pulse", 80, 80);
            AnimationClip idleClip = CreateClip(frames);
            string controllerPath = AnimationRoot + "/Wisp.controller";
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
                AnimatorStateMachine machine = controller.layers[0].stateMachine;
                AnimatorState idle = machine.AddState("Idle");
                idle.motion = idleClip;
                machine.defaultState = idle;
                EditorUtility.SetDirty(controller);
            }

            GameObject effect = AssetDatabase.LoadAssetAtPath<GameObject>(EffectPath);
            if (effect == null)
            {
                GameObject instance = new GameObject("WispPulse");
                try
                {
                    instance.AddComponent<SpriteRenderer>().sprite = pulses[0];
                    SerializedObject settings = new SerializedObject(instance.AddComponent<WispPulseVisual>());
                    SerializedProperty array = settings.FindProperty("frames");
                    array.arraySize = pulses.Length;
                    for (int i = 0; i < pulses.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = pulses[i];
                    settings.ApplyModifiedPropertiesWithoutUndo();
                    effect = PrefabUtility.SaveAsPrefabAsset(instance, EffectPath);
                }
                finally { Object.DestroyImmediate(instance); }
            }

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null)
            {
                GameObject instance = new GameObject("WispCompanion");
                try
                {
                    instance.AddComponent<SpriteRenderer>().sprite = frames[0];
                    Animator animator = instance.AddComponent<Animator>();
                    animator.runtimeAnimatorController = controller;
                    animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    Rigidbody2D body = instance.AddComponent<Rigidbody2D>();
                    body.bodyType = RigidbodyType2D.Kinematic;
                    body.gravityScale = 0f;
                    body.constraints = RigidbodyConstraints2D.FreezeRotation;
                    body.interpolation = RigidbodyInterpolation2D.Interpolate;
                    SerializedObject settings = new SerializedObject(instance.AddComponent<WispCompanion>());
                    settings.FindProperty("attackInterval").floatValue = 2f;
                    settings.FindProperty("attackFreezeDuration").floatValue = 0f;
                    settings.FindProperty("weaponDamageRatio").floatValue = 0.6f;
                    settings.FindProperty("damageRatioPerLevel").floatValue = 0.15f;
                    settings.FindProperty("walkingBoolParam").stringValue = string.Empty;
                    settings.FindProperty("attackTriggerParam").stringValue = string.Empty;
                    settings.FindProperty("alternateAttackTriggerParam").stringValue = string.Empty;
                    settings.FindProperty("projectilePoolTag").stringValue = string.Empty;
                    settings.FindProperty("pulseEffectPrefab").objectReferenceValue = effect;
                    settings.ApplyModifiedPropertiesWithoutUndo();
                    prefab = PrefabUtility.SaveAsPrefabAsset(instance, PrefabPath);
                }
                finally { Object.DestroyImmediate(instance); }
            }

            RelicData relic = AssetDatabase.LoadAssetAtPath<RelicData>(RelicPath);
            if (relic == null)
            {
                relic = ScriptableObject.CreateInstance<RelicData>();
                relic.relicName = "Wisp";
                relic.koreanName = "정령의 오카리나";
                relic.englishName = "Spirit Ocarina";
                relic.description_KR = "주기적으로 가까운 적을 타격하는 위습을 소환합니다.";
                relic.description_EN = "Summons a wisp that periodically strikes a nearby enemy.";
                relic.rarity = Rarity.Epic;
                relic.level = 1;
                relic.Image = frames[0];
                relic.shape = new List<Vector2Int> { Vector2Int.zero };
                relic.synergySeriesId = "SummonedCreatureSeries";
                relic.synergySetBonusData = AssetDatabase.LoadAssetAtPath<RelicSetBonusData>(
                    "Assets/Nytherion/Data/ScriptableObjects/Relics/SummonedCreatureSet.asset");
                relic.effectModules = new List<RelicEffectModule>
                {
                    new RelicEffectModule
                    {
                        description_KR = relic.description_KR,
                        description_EN = relic.description_EN,
                        condition = new AlwaysTrueCondition(),
                        effects = new List<RelicEffectBase>
                        {
                            new SummonedCompanionRelicEffect { companionPrefab = prefab }
                        }
                    }
                };
                RelicInfluencePolicy.Normalize(relic);
                AssetDatabase.CreateAsset(relic, RelicPath);
            }
            GameObject contents = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                SerializedObject settings = new SerializedObject(contents.GetComponent<WispCompanion>());
                settings.FindProperty("hitEffectScale").floatValue = 0.5f;
                settings.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(contents, PrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(contents); }
            relic.description_KR = "주기적으로 가까운 적을 타격하는 위습을 소환합니다.";
            relic.description_EN = "Summons a wisp that periodically strikes a nearby enemy.";
            foreach (RelicEffectModule module in relic.effectModules)
            {
                module.description_KR = relic.description_KR;
                module.description_EN = relic.description_EN;
            }
            EditorUtility.SetDirty(relic);
            RelicDatabaseSO database = AssetDatabase.LoadAssetAtPath<RelicDatabaseSO>(
                "Assets/Nytherion/Data/ScriptableObjects/Relics/RelicDatabase.asset");
            if (database.allRelics == null) database.allRelics = new List<RelicData>();
            if (!database.allRelics.Contains(relic))
            {
                database.allRelics.Add(relic);
                EditorUtility.SetDirty(database);
            }
            GachaPoolSO pool = AssetDatabase.LoadAssetAtPath<GachaPoolSO>(
                "Assets/Nytherion/Data/ScriptableObjects/Gacha/GachaPool/Relic/Epic_Relic.asset");
            if (!pool.items.Any(item => item.item == relic))
            {
                pool.items.Add(new GachaItemRate { item = relic, weight = 100 });
                EditorUtility.SetDirty(pool);
            }
            AssetDatabase.SaveAssets();
            if (frames.Length != 8 || pulses.Length != 8 ||
                !(relic.effectModules[0].effects[0] is SummonedCompanionRelicEffect summon) ||
                summon.companionPrefab != prefab || prefab.GetComponent<WispCompanion>() == null ||
                new SerializedObject(prefab.GetComponent<WispCompanion>()).FindProperty("pulseEffectPrefab").objectReferenceValue != effect)
                throw new InvalidOperationException("위습 시트 또는 소환·공격 프리팹 연결 실패");
            File.WriteAllText(Output + "/verification.txt", "PASS 소환수 48×48 8프레임·파동 80×80 8프레임\nPASS 소환·파동 프리팹 연결·유물 DB 및 에픽 가챠 등록\n");
            WispCompanionVerification.Verify(prefab);
            Debug.Log("[WispCompanionSetup] 위습 유물 생성 및 검증 완료", relic);
        }

        private static Sprite[] ConfigureFrames(string name, int width, int height)
        {
            string path = Root + "/Sprites/" + name + ".png";
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (importer == null || texture == null || texture.width != width * 4 || texture.height != height * 2)
                throw new MissingReferenceException("위습 4×2 시트를 확인하세요: " + path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = 32f;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
            SpriteDataProviderFactories factories = new SpriteDataProviderFactories();
            factories.Init();
            ISpriteEditorDataProvider provider = factories.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            SpriteRect[] existing = provider.GetSpriteRects();
            SpriteRect[] rects = new SpriteRect[8];
            for (int i = 0; i < rects.Length; i++)
            {
                string frameName = name + "_" + i.ToString("00");
                SpriteRect previous = existing.FirstOrDefault(rect => rect.name == frameName);
                rects[i] = new SpriteRect
                {
                    name = frameName,
                    rect = new Rect(i % 4 * width, texture.height - (i / 4 + 1) * height, width, height),
                    alignment = SpriteAlignment.Center,
                    pivot = new Vector2(0.5f, 0.5f),
                    spriteID = previous != null ? previous.spriteID : GUID.Generate()
                };
            }
            provider.SetSpriteRects(rects);
            provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(
                rects.Select(rect => new SpriteNameFileIdPair(rect.name, rect.spriteID)));
            provider.Apply();
            importer.SaveAndReimport();
            return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().OrderBy(sprite => sprite.name).ToArray();
        }

        private static AnimationClip CreateClip(Sprite[] frames)
        {
            string path = AnimationRoot + "/Wisp_Idle.anim";
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null) { clip = new AnimationClip(); AssetDatabase.CreateAsset(clip, path); }
            clip.frameRate = FrameRate;
            ObjectReferenceKeyframe[] keys = new ObjectReferenceKeyframe[frames.Length];
            for (int i = 0; i < keys.Length; i++) keys[i] = new ObjectReferenceKeyframe { time = i / FrameRate, value = frames[i] };
            AnimationUtility.SetObjectReferenceCurve(clip,
                EditorCurveBinding.PPtrCurve(string.Empty, typeof(SpriteRenderer), "m_Sprite"), keys);
            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            settings.stopTime = frames.Length / FrameRate;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            EditorUtility.SetDirty(clip);
            return clip;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int slash = path.LastIndexOf('/');
            string parent = path.Substring(0, slash);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, path.Substring(slash + 1));
        }
    }
}
