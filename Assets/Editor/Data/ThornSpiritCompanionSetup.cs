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
    /// <summary>가시령 시트·애니메이션·프리팹·유물 등록을 구성합니다.</summary>
    [InitializeOnLoad]
    public static class ThornSpiritCompanionSetup
    {
        private const string Root = "Assets/Nytherion/Art/Characters/Companions/ThornSpirit";
        private const string SpriteRoot = Root + "/Sprites";
        private const string AnimationRoot = Root + "/Animations";
        private const string PrefabPath = "Assets/Prefabs/Gameplay/Characters/Companions/ThornSpiritCompanion.prefab";
        private const string EffectPath = "Assets/Prefabs/Gameplay/Combat/VFX/ThornSpiritSpikes.prefab";
        private const string RelicPath = "Assets/Nytherion/Data/ScriptableObjects/Relics/SkillRelics/ThornSpirit.asset";
        private const string IconPath = "Assets/Nytherion/Art/Relics/Sprites/SkillRelicS/ThornSpirit.png";
        private const string Output = "output/thorn-spirit";
        private const float FrameRate = 10f;
        static ThornSpiritCompanionSetup() => EditorApplication.update += ProcessRequest;

        private static void ProcessRequest()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (File.Exists(Output + "/presentation.request"))
            {
                File.Delete(Output + "/presentation.request");
                try { UpdatePresentation(); }
                catch (Exception error)
                {
                    File.WriteAllText(Output + "/presentation.txt", "FAIL " + error);
                    Debug.LogException(error);
                }
                return;
            }
            if (!File.Exists(Output + "/setup.request")) return;
            File.Delete(Output + "/setup.request");
            try { Setup(); }
            catch (Exception error)
            {
                File.WriteAllText(Output + "/verification.txt", "FAIL " + error);
                Debug.LogException(error);
            }
        }

        [MenuItem("Nytherion/Setup Thorn Spirit Companion")]
        public static void Setup()
        {
            Directory.CreateDirectory(Output);
            EnsureFolder(AnimationRoot);
            Sprite[] frames = ConfigureFrames("ThornSpirit", 44, 67, new Vector2(0.5f, 0.5f));
            // 64px 프레임의 아래쪽 7.5px 지점을 적의 발 위치에 고정합니다.
            Sprite[] spikes = ConfigureFrames("ThornSpirit_Spikes", 136, 64, new Vector2(0.5f, 7.5f / 64f));
            AnimationClip idleClip = CreateClip("ThornSpirit_Idle", frames.Take(6).ToArray(), true);
            AnimationClip attackClip = CreateClip("ThornSpirit_Attack", frames.Skip(6).Take(4).ToArray(), false);
            AnimationUtility.SetAnimationEvents(attackClip, new[]
            {
                new AnimationEvent { time = 1f / FrameRate, functionName = "ReleaseSpikes" }
            });
            EditorUtility.SetDirty(attackClip);
            string controllerPath = AnimationRoot + "/ThornSpirit.controller";
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
                controller.AddParameter("Attack1", AnimatorControllerParameterType.Trigger);
                AnimatorStateMachine machine = controller.layers[0].stateMachine;
                AnimatorState idle = machine.AddState("Idle");
                idle.motion = idleClip;
                AnimatorState attack = machine.AddState("Attack");
                attack.motion = attackClip;
                machine.defaultState = idle;
                AnimatorStateTransition start = idle.AddTransition(attack);
                start.hasExitTime = false;
                start.duration = 0f;
                start.AddCondition(AnimatorConditionMode.If, 0f, "Attack1");
                AnimatorStateTransition end = attack.AddTransition(idle);
                end.hasExitTime = true;
                end.exitTime = 1f;
                end.duration = 0f;
                EditorUtility.SetDirty(controller);
            }
            if (AssetDatabase.LoadAssetAtPath<GameObject>(EffectPath) == null)
            {
                GameObject instance = new GameObject("ThornSpiritSpikes");
                try
                {
                    instance.transform.localScale = Vector3.one * 0.5f;
                    instance.AddComponent<SpriteRenderer>().sprite = spikes[0];
                    SerializedObject settings = new SerializedObject(instance.AddComponent<ThornSpiritSpikeVisual>());
                    SerializedProperty array = settings.FindProperty("frames");
                    array.arraySize = spikes.Length;
                    for (int i = 0; i < spikes.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = spikes[i];
                    settings.ApplyModifiedPropertiesWithoutUndo();
                    PrefabUtility.SaveAsPrefabAsset(instance, EffectPath);
                }
                finally { Object.DestroyImmediate(instance); }
            }
            UpdateEffectGroundAnchor(spikes);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null)
            {
                GameObject instance = new GameObject("ThornSpiritCompanion");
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
                    SerializedObject settings = new SerializedObject(instance.AddComponent<ThornSpiritCompanion>());
                    settings.FindProperty("attackInterval").floatValue = 3f;
                    settings.FindProperty("attackFreezeDuration").floatValue = 4f / FrameRate;
                    settings.FindProperty("weaponDamageRatio").floatValue = 0.8f;
                    settings.FindProperty("damageRatioPerLevel").floatValue = 0.2f;
                    settings.FindProperty("walkingBoolParam").stringValue = string.Empty;
                    settings.FindProperty("alternateAttackTriggerParam").stringValue = string.Empty;
                    settings.FindProperty("projectilePoolTag").stringValue = string.Empty;
                    settings.FindProperty("spikeEffectPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(EffectPath);
                    settings.ApplyModifiedPropertiesWithoutUndo();
                    prefab = PrefabUtility.SaveAsPrefabAsset(instance, PrefabPath);
                }
                finally { Object.DestroyImmediate(instance); }
            }
            RelicData relic = AssetDatabase.LoadAssetAtPath<RelicData>(RelicPath);
            if (relic == null)
            {
                relic = ScriptableObject.CreateInstance<RelicData>();
                relic.relicName = "ThornSpirit";
                relic.koreanName = "가시령";
                relic.englishName = "Thorn Spirit";
                relic.description_KR = "주변 적의 발밑에 가시를 솟게 해 범위 피해를 주는 가시령을 소환합니다.";
                relic.description_EN = "Summons a thorn spirit that raises spikes beneath nearby enemies to deal area damage.";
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
            relic.description_KR = "주변 적의 발밑에 가시를 솟게 해 범위 피해를 주는 가시령을 소환합니다.";
            relic.description_EN = "Summons a thorn spirit that raises spikes beneath nearby enemies to deal area damage.";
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
            // 기존 풀의 다른 항목과 가중치는 그대로 유지합니다.
            GachaPoolSO pool = AssetDatabase.LoadAssetAtPath<GachaPoolSO>(
                "Assets/Nytherion/Data/ScriptableObjects/Gacha/GachaPool/Relic/Epic_Relic.asset");
            if (!pool.items.Any(item => item.item == relic))
            {
                pool.items.Add(new GachaItemRate { item = relic, weight = 100 });
                EditorUtility.SetDirty(pool);
            }
            AssetDatabase.SaveAssets();
            UpdatePresentation();
            Verify(prefab, relic, idleClip, attackClip, spikes);
            ThornSpiritCompanionVerification.Verify(prefab);
            Debug.Log("[ThornSpiritCompanionSetup] 가시령 유물 생성 및 검증 완료", relic);
        }

        private static void UpdatePresentation()
        {
            AssetDatabase.ImportAsset(IconPath, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter importer = AssetImporter.GetAtPath(IconPath) as TextureImporter;
            if (importer == null) throw new MissingReferenceException("가시령 아이콘이 없습니다.");
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 32f;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
            RelicData relic = AssetDatabase.LoadAssetAtPath<RelicData>(RelicPath);
            if (relic == null) throw new MissingReferenceException("가시령 유물 데이터가 없습니다.");
            relic.Image = AssetDatabase.LoadAssetAtPath<Sprite>(IconPath);
            EditorUtility.SetDirty(relic);
            GameObject contents = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                contents.transform.localScale = Vector3.one * 0.7f;
                PrefabUtility.SaveAsPrefabAsset(contents, PrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(contents); }
            AssetDatabase.SaveAssets();
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (relic.Image == null || prefab.transform.localScale != Vector3.one * 0.7f)
                throw new InvalidOperationException("가시령 아이콘 및 소환 크기 적용 실패");
            File.WriteAllText(Output + "/presentation.txt", "PASS 첨부 아이콘 참조·Point 필터·소환수 배율 0.7\n");
            Debug.Log("[ThornSpiritCompanionSetup] 가시령 아이콘 교체 및 소환 크기 30% 축소 완료", relic);
        }

        private static void UpdateEffectGroundAnchor(Sprite[] frames)
        {
            Texture2D source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            GameObject contents = PrefabUtility.LoadPrefabContents(EffectPath);
            try
            {
                if (!source.LoadImage(File.ReadAllBytes(SpriteRoot + "/ThornSpirit_Spikes.png")))
                    throw new InvalidOperationException("가시 원본 이미지를 읽지 못했습니다.");
                Color32[] pixels = source.GetPixels32();
                Vector2 min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
                Vector2 max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
                // 프레임별 위치는 그대로 두고, 펼쳐진 가시의 실제 이미지 영역만 피해 범위로 저장합니다.
                foreach (Sprite frame in frames)
                {
                    Rect rect = frame.rect;
                    for (int y = 0; y < (int)rect.height; y++)
                    for (int x = 0; x < (int)rect.width; x++)
                    {
                        if (pixels[((int)rect.y + y) * source.width + (int)rect.x + x].a == 0) continue;
                        min = Vector2.Min(min, (new Vector2(x, y) - frame.pivot) / frame.pixelsPerUnit);
                        max = Vector2.Max(max, (new Vector2(x + 1, y + 1) - frame.pivot) / frame.pixelsPerUnit);
                    }
                }
                if (float.IsInfinity(min.x)) throw new InvalidOperationException("가시의 피해 영역을 찾지 못했습니다.");
                SerializedObject settings = new SerializedObject(contents.GetComponent<ThornSpiritSpikeVisual>());
                settings.FindProperty("damageArea").rectValue = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
                settings.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(contents, EffectPath);
            }
            finally
            {
                Object.DestroyImmediate(source);
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        private static void Verify(GameObject prefab, RelicData relic, AnimationClip idle, AnimationClip attack, Sprite[] spikes)
        {
            Action<bool, string> check = (valid, message) =>
            {
                if (!valid) throw new InvalidOperationException(message);
            };
            var binding = EditorCurveBinding.PPtrCurve(string.Empty, typeof(SpriteRenderer), "m_Sprite");
            check(AnimationUtility.GetObjectReferenceCurve(idle, binding).Length == 6, "기본 6프레임");
            check(AnimationUtility.GetObjectReferenceCurve(attack, binding).Length == 4, "공격 4프레임");
            check(AnimationUtility.GetAnimationEvents(attack).Single().functionName == "ReleaseSpikes", "공격 이벤트");
            check(spikes.Length == 10 && spikes.All(sprite => sprite.rect.size == new Vector2(136, 64)), "가시 10프레임");
            ThornSpiritCompanion companion = prefab.GetComponent<ThornSpiritCompanion>();
            check(companion.GetTargetCount(1) == 1 && companion.GetTargetCount(2) == 1 &&
                companion.GetTargetCount(3) == 2 && companion.GetTargetCount(5) == 3 && companion.GetTargetCount(7) == 4, "대상 수 성장");
            check(relic.effectModules[0].effects[0] is SummonedCompanionRelicEffect summon && summon.companionPrefab == prefab,
                "소환 프리팹 연결");
            SerializedObject settings = new SerializedObject(companion);
            check(settings.FindProperty("spikeEffectPrefab").objectReferenceValue != null &&
                settings.FindProperty("damageRatioPerLevel").floatValue > 0f, "가시 프리팹 및 레벨 피해 증가");
            File.WriteAllText(Output + "/verification.txt",
                "PASS 기본 1~6·공격 7~10프레임 및 공격 이벤트\nPASS 가시 10프레임·하단 7.5px 고정 피벗\nPASS 1/3/5/7레벨 대상 수 1/2/3/4\nPASS 소환·이펙트 프리팹 연결 및 레벨 피해 증가\n");
        }

        private static Sprite[] ConfigureFrames(string name, int width, int height, Vector2 pivot)
        {
            string path = SpriteRoot + "/" + name + ".png";
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (importer == null || texture == null)
            {
                throw new MissingReferenceException("가시령 원본 이미지를 찾을 수 없습니다: " + path);
            }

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
            int columns = texture.width / width;
            int count = columns * (texture.height / height);
            if (columns == 0 || count != 10)
            {
                throw new UnityException("가시령 프레임 수가 원본 시트 크기를 초과합니다: " + path);
            }
            SpriteRect[] rects = new SpriteRect[count];
            for (int i = 0; i < count; i++)
            {
                string frameName = name + "_" + i.ToString("00");
                SpriteRect previous = existing.FirstOrDefault(rect => rect.name == frameName);
                rects[i] = new SpriteRect
                {
                    name = frameName,
                    rect = new Rect(i % columns * width, texture.height - (i / columns + 1) * height, width, height),
                    alignment = SpriteAlignment.Custom,
                    pivot = pivot,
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

        private static AnimationClip CreateClip(string name, Sprite[] frames, bool loop)
        {
            string path = AnimationRoot + "/" + name + ".anim";
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null)
            {
                clip = new AnimationClip();
                AssetDatabase.CreateAsset(clip, path);
            }
            clip.frameRate = FrameRate;
            // Unity가 마지막 키 뒤의 한 프레임을 포함하므로 끝에 중복 키를 추가하지 않습니다.
            ObjectReferenceKeyframe[] keys = new ObjectReferenceKeyframe[frames.Length];
            for (int i = 0; i < keys.Length; i++)
            {
                keys[i] = new ObjectReferenceKeyframe
                {
                    time = i / FrameRate,
                    value = frames[i]
                };
            }
            AnimationUtility.SetObjectReferenceCurve(clip,
                EditorCurveBinding.PPtrCurve(string.Empty, typeof(SpriteRenderer), "m_Sprite"), keys);
            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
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
