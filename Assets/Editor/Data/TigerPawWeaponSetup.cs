using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Nytherion.Core.Enums;
using Nytherion.Data.ScriptableObjects.Items;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.GamePlay.Combat;
using UnityEditor;
using UnityEngine;
using Nytherion.Core.Interfaces;
using Nytherion.Core.Managers;
using Nytherion.Data.ScriptableObjects.Player;
using Nytherion.GamePlay.Characters.Player;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    /// <summary>
    /// 산군(호랑이 앞발, 전설 전용 단일 무기)의 프리팹과 데이터를 만듭니다.
    /// 재질·소리·정렬·쿨타임은 건틀릿과 같게 두고 동작의 그림, 자세, 판정만 바꿉니다.
    /// </summary>
    [InitializeOnLoad]
    public static class TigerPawWeaponSetup
    {
        public const string DataPath = "Assets/Nytherion/Data/ScriptableObjects/Weapons/TigerPaw.asset";
        public const string WeaponPrefabPath = "Assets/Prefabs/Gameplay/Combat/Weapons/Generated/TigerPaw.prefab";

        private const string SpritePath = "Assets/Nytherion/Art/Combat/Weapons/Sprites/TigerPaw/TigerPaw.png";
        private const string BodyPath = "Assets/Nytherion/Art/Combat/Weapons/Sprites/TigerPaw/TigerPawBody.png";
        private const string IconPath = "Assets/Nytherion/Art/Combat/Weapons/Icons/TigerPaw/TigerPaw_Icon.png";
        private const string AttackPath = "Assets/Nytherion/Art/Combat/VFX/Sprites/Weapons/TigerPaw/TigerPawAttack.png";
        private const string SpecialPath = "Assets/Nytherion/Art/Combat/VFX/Sprites/Weapons/TigerPaw/TigerPawSpecial.png";
        public const string ElementEffectsPath = "Assets/Nytherion/Data/ScriptableObjects/Weapons/ElementEffects/TigerPawElementEffects.asset";
        private const string ItemDatabasePath = "Assets/Nytherion/Data/ScriptableObjects/Items/ItemDatabaseSO.asset";
        private const string OutputDir = "output/tiger-paw";
        private const string RequestFile = OutputDir + "/setup.request";
        private const string LogPath = OutputDir + "/setup.txt";
        private const string UniqueId = "c2f0a4d6-7b1e-4a83-9d35-5e8f6b7a1c29";
        private const int RarityCount = 5;
        // 이 틱 동안에는 호랑이가 주먹을 대신하므로 무기 그림을 숨깁니다.
        private const int BiteStart = 10;
        private const int BiteEnd = 19;
        private const int BiteHitTick = 15;
        // 시안은 20PPU 기준 수치이고 표시 크기만 줄인 배율. 바꾸면 ArtDrafts의 pack.py PPU도 맞춥니다.
        private const float EffectPixelsPerUnit = 28f;
        private const float EffectScale = 20f / EffectPixelsPerUnit;
        // 대시 할퀴기가 나오는 거리와 두 번째 자국이 겹치는 거리(픽셀)
        private const float ClawDistance = 88f * EffectScale;
        // 포효 파동이 첫 틱에 닿는 거리와 한 틱에 나아가는 거리(픽셀)
        private const float WaveStart = 60f * EffectScale;
        private const float WaveSpeed = 21f * EffectScale;
        // 허상이 비스듬히 뻗는 각도를 구할 때 쓰는 앞쪽 거리(픽셀)
        private const float GhostTravel = 62f;

        // 난타 아홉 발: 맞는 높이, 출발 높이, 뻗는 거리 차이. 매번 달라 정해진 길이 보이지 않게 합니다.
        private static readonly Vector3[] BarrageLanes =
        {
            new Vector3(4f, -6f, 0f), new Vector3(-24f, -6f, 5f), new Vector3(0f, 14f, -7f),
            new Vector3(26f, 8f, 3f), new Vector3(-12f, 8f, 7f), new Vector3(14f, -8f, -5f),
            new Vector3(-27f, -14f, 0f), new Vector3(-3f, -18f, 6f), new Vector3(21f, 2f, -3f)
        };

        static TigerPawWeaponSetup()
        {
            EditorApplication.update += Update;
        }

        private static void Update()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists(RequestFile)) return;
            bool tornWave = File.ReadAllText(RequestFile).Contains("waveB");
            File.Delete(RequestFile);
            try
            {
                CreateAssets(tornWave);
            }
            catch (Exception error)
            {
                File.WriteAllText(LogPath, "FAIL " + error, Encoding.UTF8);
                Debug.LogException(error);
            }
        }

        [MenuItem("Tools/Nytherion/TigerPaw/생성 및 갱신 - 포효 파동 D (호랑이 얼굴)")]
        public static void CreateAssets() => CreateAssets(false);

        [MenuItem("Tools/Nytherion/TigerPaw/생성 및 갱신 - 포효 파동 B (찢긴 빛 결)")]
        public static void CreateAssetsWithTornWave() => CreateAssets(true);

        private static void CreateAssets(bool tornWave)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("호랑이 앞발 에셋은 편집 모드에서 생성해 주세요.");
            Directory.CreateDirectory(OutputDir);

            WeaponData gauntlet = Load<WeaponData>(GauntletWeaponSetup.DataPath);
            ItemDatabaseSO database = Load<ItemDatabaseSO>(ItemDatabasePath);
            Sprite held = Load<Sprite>(SpritePath);
            Sprite icon = Load<Sprite>(IconPath);
            Dictionary<string, Sprite> body = LoadSheet(BodyPath);
            Dictionary<string, Sprite> attack = LoadSheet(AttackPath);
            foreach (KeyValuePair<string, Sprite> pair in LoadSheet(SpecialPath)) attack.Add(pair.Key, pair.Value);
            MeleeElementEffectData elements = Load<MeleeElementEffectData>(ElementEffectsPath);
            ComboMeleeWeapon original = (ComboMeleeWeapon)gauntlet.weaponPrefab;

            // 1. 프리팹: 건틀릿을 한 번 복사한 뒤 동작만 바꿉니다. 다시 실행해도 GUID가 유지됩니다.
            if (AssetDatabase.LoadAssetAtPath<GameObject>(WeaponPrefabPath) == null &&
                !AssetDatabase.CopyAsset(GauntletWeaponSetup.WeaponPrefabPath, WeaponPrefabPath))
                throw new InvalidOperationException("건틀릿 프리팹을 복사하지 못했습니다.");
            GameObject root = PrefabUtility.LoadPrefabContents(WeaponPrefabPath);
            try
            {
                root.name = "TigerPaw";
                root.GetComponent<SpriteRenderer>().sprite = held;
                ComboMeleeWeapon combo = root.GetComponent<ComboMeleeWeapon>();
                ComboMeleeWeapon.Step[] source = Get<ComboMeleeWeapon.Step[]>(combo, "comboSteps");
                if (source == null || source.Length != 4) throw new InvalidOperationException("건틀릿 동작 수가 4개가 아닙니다.");
                Set(combo, "comboSteps", new[]
                {
                    BuildPunch(source[0], "Punch1", "Hit1", 5, 4.8f, 96f, 46f,
                        new Dictionary<int, float> { [0] = 4f, [1] = -9f, [2] = -17f, [3] = -21f, [4] = 2f, [7] = 14f }, body, attack),
                    BuildPunch(source[1], "Punch2", "Hit2", 2, -4.8f, 100f, 54f,
                        new Dictionary<int, float> { [0] = -16f, [1] = 6f, [5] = 32f, [6] = 18f }, body, attack),
                    BuildBarrage(source[2], body, attack),
                    BuildBite(source[3], body, attack)
                });
                Set(combo, "dashStep", BuildClaws(Copy(Get<ComboMeleeWeapon.Step>(original, "dashStep")), body, attack));
                Set(combo, "chargedAttack", BuildRoar(Copy(Get<ComboMeleeWeapon.ChargedAttack>(original, "chargedAttack").step), tornWave, body, attack));
                Set(combo, "elementEffects", elements);
                // 전설 전용 단일 무기이므로 등급별 추가 확대 없이 그대로 표시합니다.
                Set(combo, "raritySizeMultipliers", new[] { 1f, 1f, 1f, 1f, 1f });
                EditorUtility.SetDirty(combo);
                PrefabUtility.SaveAsPrefabAsset(root, WeaponPrefabPath, out bool saved);
                if (!saved) throw new InvalidOperationException("호랑이 앞발 프리팹 저장 실패");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            // 2. 무기 데이터
            if (AssetDatabase.LoadAssetAtPath<WeaponData>(DataPath) == null &&
                !AssetDatabase.CopyAsset(GauntletWeaponSetup.DataPath, DataPath))
                throw new InvalidOperationException("건틀릿 데이터를 복사하지 못했습니다.");
            WeaponData data = Load<WeaponData>(DataPath);
            data.itemName_KR = "산군";
            data.itemName_EN = "Mountain Lord";
            data.description_KR = "앞발로 난타한 뒤 호랑이가 달려들어 적을 물어뜯습니다.";
            data.description_EN = "After a flurry of claws, a tiger lunges forward and bites enemies.";
            data.icon = icon;
            data.weaponSprite = held;
            data.minimumRarity = Rarity.Legendary;
            data.tierVisuals = new[] { new WeaponTierVisual { rarity = Rarity.Legendary, weaponSprite = held, icon = icon } };
            data.damage = gauntlet.damage;
            data.cooldown = gauntlet.cooldown;
            data.rarityCooldownMultipliers = (float[])gauntlet.rarityCooldownMultipliers.Clone();
            data.hitEffectPrefab = gauntlet.hitEffectPrefab;
            data.weaponPrefab = Load<GameObject>(WeaponPrefabPath).GetComponent<ComboMeleeWeapon>();
            SerializedObject serialized = new SerializedObject(data);
            serialized.FindProperty("uniqueID").stringValue = UniqueId;
            serialized.FindProperty("_rarity").enumValueIndex = (int)Rarity.Legendary;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssetIfDirty(data);

            // 3. 아이템 목록에 한 번만 등록
            if (!database.allItems.Contains(data))
            {
                database.allItems.Add(data);
                EditorUtility.SetDirty(database);
                AssetDatabase.SaveAssetIfDirty(database);
            }
            Verify(data, database, gauntlet);
        }

        private static ComboMeleeWeapon.Step BuildPunch(ComboMeleeWeapon.Step source, string effect, string hitEffect, int tick,
            float side, float range, float width, Dictionary<int, float> reach,
            Dictionary<string, Sprite> body, Dictionary<string, Sprite> attack)
        {
            Prepare(source, reach, body, index => false);
            source.effects = new[] { Effect(tick, new Vector2(60f * EffectScale, side), 0f, Frames(attack, effect), false) };
            // 가장 밝은 앞발이 적을 파고드는 다음 틱에 맞습니다.
            source.hits = new[] { Hit(source.hits[0], tick + 1, range, width, Frames(attack, hitEffect)) };
            return source;
        }

        private static ComboMeleeWeapon.Step BuildBarrage(ComboMeleeWeapon.Step source,
            Dictionary<string, Sprite> body, Dictionary<string, Sprite> attack)
        {
            Prepare(source, new Dictionary<int, float>(), body, index => false);
            source.raritySideScale = Array.Empty<float>();
            source.effects = BarrageLanes.Select((lane, i) => Effect(i * 2, new Vector2((70f + lane.z) * EffectScale, lane.x * EffectScale),
                Mathf.Atan2(lane.x - lane.y, GhostTravel) * Mathf.Rad2Deg, Frames(attack, "Ghost" + (i * 5 + i / 3) % 6), false)).ToArray();
            source.hits = source.hits.Select((hit, i) => Hit(hit, i * 2 + 1, 100f, 84f, Frames(attack, "HitSmall" + i % 3))).ToArray();
            return source;
        }

        private static ComboMeleeWeapon.Step BuildBite(ComboMeleeWeapon.Step source,
            Dictionary<string, Sprite> body, Dictionary<string, Sprite> attack)
        {
            // 달려들기 전에 주먹을 몸 뒤까지 깊게 당깁니다.
            Dictionary<int, float> pull = Enumerable.Range(0, BiteStart)
                .ToDictionary(i => i, i => -8f - 28f * (1f - Mathf.Pow(1f - (i + 1) / 10f, 2f)));
            Prepare(source, pull, body, index => index >= BiteStart && index < BiteEnd);
            source.effects = new[]
            {
                Effect(0, new Vector2(-28f, 3.2f), 0f, Frames(attack, "Gather"), false),
                // 플레이어를 가리지 않게 호랑이는 캐릭터 뒤에 그립니다.
                Effect(BiteStart, new Vector2(-8f * EffectScale, 0f), 0f, Frames(attack, "Bite"), true)
            };
            source.hits = new[] { Hit(source.hits[0], BiteHitTick, 160f, 72f, Frames(attack, "HitBig")) };
            return source;
        }

        /// <summary>대시로 파고들며 위아래로 한 번씩 할퀴어 X자를 남깁니다.</summary>
        private static ComboMeleeWeapon.Step BuildClaws(ComboMeleeWeapon.Step source,
            Dictionary<string, Sprite> body, Dictionary<string, Sprite> attack)
        {
            source.name = "CrossClaw";
            // 치켜든 자리에서 아래로 긋고, 아래에서 당겼다가 위로 긋습니다: 틱, 뻗는 거리, 높이, 각도
            Vector4[] keys =
            {
                new Vector4(-1f, -10f, 24f * EffectScale, 35f), new Vector4(1f, 36f, 26f * EffectScale, -20f), new Vector4(3f, 40f, -26f * EffectScale, -50f),
                new Vector4(5f, 4f, -26f * EffectScale, -25f), new Vector4(6f, 0f, -24f * EffectScale, -20f), new Vector4(7f, 38f, -24f * EffectScale, 25f),
                new Vector4(9f, 44f, 28f * EffectScale, 50f), new Vector4(13f, 24f, 10f * EffectScale, 20f), new Vector4(17f, 9f, -3.2f, 0f)
            };
            for (int tick = 0; tick < source.poses.Length; tick++)
            {
                int next = Array.FindIndex(keys, key => key.x > tick);
                Vector4 from = keys[Mathf.Max(0, next - 1)];
                Vector4 pose = next < 1 ? keys[keys.Length - 1] : Vector4.Lerp(from, keys[next], (tick - from.x) / (keys[next].x - from.x));
                source.poses[tick].reach = pose.y;
                source.poses[tick].side = pose.z;
                source.poses[tick].angle = pose.w;
            }
            Prepare(source, new Dictionary<int, float>(), body, index => false);
            source.raritySideScale = Array.Empty<float>();
            source.effects = new[]
            {
                Effect(1, new Vector2(ClawDistance, 0f), 0f, Frames(attack, "Claw1", "Special"), false),
                Effect(7, new Vector2(ClawDistance - 4f * EffectScale, 0f), 0f, Frames(attack, "Claw2", "Special"), false)
            };
            source.hits = new[]
            {
                Hit(source.hits[0], 2, 118f, 88f, Frames(attack, "HitSmall0")),
                Hit(source.hits[1], 8, 118f, 88f, Frames(attack, "HitSmall1"))
            };
            return source;
        }

        /// <summary>마나 차저로 끝까지 모으면 등 뒤의 호랑이가 포효해 파동을 두 번 밀어냅니다.</summary>
        private static ComboMeleeWeapon.ChargedAttack BuildRoar(ComboMeleeWeapon.Step source, bool tornWave,
            Dictionary<string, Sprite> body, Dictionary<string, Sprite> attack)
        {
            source.name = "Roar";
            Dictionary<int, float> reach = Enumerable.Range(0, source.poses.Length)
                .ToDictionary(i => i, i => i == 0 ? 5f : i < 10 ? 34f : Mathf.Lerp(34f, 9f, (i - 10) / 8f));
            Prepare(source, reach, body, index => false);
            List<ComboMeleeWeapon.EffectCue> effects = new List<ComboMeleeWeapon.EffectCue>
            {
                Effect(0, Vector2.zero, 0f, Frames(attack, "Roar", "Special"), true)
            };
            string[] waves = tornWave ? new[] { "WaveB0", "WaveB1", "WaveB2", "WaveB3" } : new[] { "WaveD0", null, "WaveD2" };
            for (int i = 0; i < waves.Length; i++)
            {
                if (waves[i] == null) continue;
                // 파동은 얼굴 뒤에서 나와 포효하는 입을 가리지 않습니다.
                ComboMeleeWeapon.EffectCue wave = Effect(1 + i * 3, Vector2.zero, 0f, Frames(attack, waves[i], "Special"), true);
                wave.orderOffset = -1;
                wave.travelStart = WaveStart;
                wave.travelSpeed = WaveSpeed;
                effects.Add(wave);
            }
            source.effects = effects.ToArray();
            ComboMeleeWeapon.HitCue first = Hit(source.hits[0], 1, 120f, 92f, Frames(attack, "HitSmall0"));
            first.activeTicks = 6;
            first.damageRatio = 1f;
            first.followsBeam = true;
            ComboMeleeWeapon.HitCue second = Hit(Copy(first), 7, 120f, 92f, Frames(attack, "HitSmall1"));
            second.activeTicks = 11;
            second.damageRatio = 1.5f;
            source.hits = new[] { first, second };
            return new ComboMeleeWeapon.ChargedAttack
            {
                step = source,
                minCharge = 0.99f,
                gatherFrames = Repeat(Frames(attack, "Pull", "Special")),
                auraFrames = Repeat(Frames(attack, "Aura", "Special")),
                shake = 1.6f,
                pull = 24f,
                // 레이저 그림은 없고, 파동의 앞 끝이 닿는 거리만 씁니다.
                beam = new ComboMeleeWeapon.BeamCue { tick = 1, headStart = WaveStart - 20f, headLength = 20f, headSpeed = WaveSpeed }
            };
        }

        private static T Copy<T>(T value) => JsonUtility.FromJson<T>(JsonUtility.ToJson(value));

        private static void Prepare(ComboMeleeWeapon.Step step, Dictionary<int, float> reach,
            Dictionary<string, Sprite> body, Func<int, bool> hidden)
        {
            foreach (KeyValuePair<int, float> pair in reach) step.poses[pair.Key].reach = pair.Value;
            Sprite[] frames = Enumerable.Range(0, step.poses.Length)
                .Select(i => body[hidden(i) ? "TigerPawBody_Hidden" : "TigerPawBody_Idle"]).ToArray();
            step.bodyFrames = Repeat(frames);
        }

        private static ComboMeleeWeapon.EffectCue Effect(int tick, Vector2 offset, float angle, Sprite[] frames, bool behind)
        {
            return new ComboMeleeWeapon.EffectCue
            {
                tick = tick,
                offset = offset,
                angle = angle,
                frames = Array.Empty<Sprite>(),
                epicFrames = Array.Empty<Sprite>(),
                legendaryFrames = Array.Empty<Sprite>(),
                keepPlaying = true,
                behindOwner = behind,
                aboveWeapon = !behind,
                rarityFrames = Repeat(frames)
            };
        }

        private static ComboMeleeWeapon.HitCue Hit(ComboMeleeWeapon.HitCue hit, int tick, float range, float width, Sprite[] frames)
        {
            hit.tick = tick;
            hit.range = range * EffectScale;
            hit.lineWidth = width * EffectScale;
            hit.hitEffectRarityFrames = Repeat(frames);
            return hit;
        }

        private static ComboMeleeWeapon.BodyFrameSet[] Repeat(Sprite[] frames)
        {
            return Enumerable.Range(0, RarityCount).Select(_ => new ComboMeleeWeapon.BodyFrameSet { frames = frames }).ToArray();
        }

        private static Sprite[] Frames(Dictionary<string, Sprite> sheet, string key, string kind = "Attack")
        {
            List<Sprite> frames = new List<Sprite>();
            while (sheet.TryGetValue($"TigerPaw{kind}_{key}_{frames.Count}", out Sprite sprite)) frames.Add(sprite);
            if (frames.Count == 0) throw new InvalidOperationException("그림을 찾지 못했습니다: " + key);
            return frames.ToArray();
        }

        private static Dictionary<string, Sprite> LoadSheet(string path)
        {
            Dictionary<string, Sprite> sheet = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToDictionary(sprite => sprite.name);
            if (sheet.Count == 0) throw new InvalidOperationException("시트를 찾지 못했습니다: " + path);
            return sheet;
        }

        private static T Load<T>(string path) where T : Object
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null) throw new InvalidOperationException("에셋을 찾지 못했습니다: " + path);
            return asset;
        }

        private static FieldInfo Field(string name)
        {
            for (Type type = typeof(ComboMeleeWeapon); type != null; type = type.BaseType)
            {
                FieldInfo field = type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly);
                if (field != null) return field;
            }
            throw new MissingFieldException(nameof(ComboMeleeWeapon), name);
        }

        private static void Set(ComboMeleeWeapon combo, string name, object value) => Field(name).SetValue(combo, value);
        private static T Get<T>(ComboMeleeWeapon combo, string name) => (T)Field(name).GetValue(combo);

        private static void Verify(WeaponData data, ItemDatabaseSO database, WeaponData gauntlet)
        {
            List<string> failures = new List<string>();
            void Check(bool condition, string message) { if (!condition) failures.Add(message); }

            Check(database.allItems.Count(item => item == data) == 1, "아이템 목록 등록 수가 1이 아님");
            Check(database.allItems.Count(item => item != null && item.ID == data.ID) == 1, "uniqueID 중복");
            Check(data.ID != gauntlet.ID, "건틀릿과 ID가 같음");
            Check(data.ClampRarity(Rarity.Common) == Rarity.Legendary && !data.SupportsRarity(Rarity.Epic) &&
                data.rarity == Rarity.Legendary && data.tierVisuals.Length == 1, "전설 전용이 아님");
            foreach (Object asset in new Object[] { data, data.weaponPrefab })
            {
                SerializedProperty property = new SerializedObject(asset).GetIterator();
                while (property.Next(true))
                {
                    if (property.propertyType == SerializedPropertyType.ObjectReference &&
                        property.objectReferenceValue == null && property.objectReferenceInstanceIDValue != 0)
                        failures.Add($"{asset.name} 참조 끊김: {property.propertyPath}");
                }
            }

            ComboMeleeWeapon combo = (ComboMeleeWeapon)data.weaponPrefab;
            ComboMeleeWeapon.Step[] steps = Get<ComboMeleeWeapon.Step[]>(combo, "comboSteps");
            ComboMeleeWeapon.Step[] original = Get<ComboMeleeWeapon.Step[]>((ComboMeleeWeapon)gauntlet.weaponPrefab, "comboSteps");
            for (int i = 0; i < steps.Length; i++)
            {
                Check(steps[i].poses.Length == original[i].poses.Length, $"{steps[i].name} 길이가 건틀릿과 다름");
                Check(steps[i].hits.Length == original[i].hits.Length &&
                    Mathf.Approximately(steps[i].hits.Sum(hit => hit.damageRatio), original[i].hits.Sum(hit => hit.damageRatio)),
                    $"{steps[i].name} 타격 수 또는 피해가 건틀릿과 다름");
                Check(steps[i].hits.All(hit => hit.tick < steps[i].poses.Length && hit.hitEffectRarityFrames.All(set => set.frames.All(sprite => sprite != null))),
                    $"{steps[i].name} 타격 오류");
                Check(steps[i].effects.All(cue => cue.rarityFrames.All(set => set.frames.All(sprite => sprite != null))), $"{steps[i].name} 이펙트 누락");
                Check(steps[i].bodyFrames.All(set => set.frames.Length == steps[i].poses.Length), $"{steps[i].name} 본체 그림 수 오류");
            }
            ComboMeleeWeapon.Step claws = Get<ComboMeleeWeapon.Step>(combo, "dashStep");
            ComboMeleeWeapon.ChargedAttack roar = Get<ComboMeleeWeapon.ChargedAttack>(combo, "chargedAttack");
            ComboMeleeWeapon gauntletCombo = (ComboMeleeWeapon)gauntlet.weaponPrefab;
            Check(Mathf.Approximately(claws.hits.Sum(hit => hit.damageRatio), Get<ComboMeleeWeapon.Step>(gauntletCombo, "dashStep").hits.Sum(hit => hit.damageRatio)),
                "대시 피해가 건틀릿과 다름");
            Check(Mathf.Approximately(roar.step.hits.Sum(hit => hit.damageRatio), Get<ComboMeleeWeapon.ChargedAttack>(gauntletCombo, "chargedAttack").step.hits.Sum(hit => hit.damageRatio)),
                "차징 피해가 건틀릿과 다름");
            Check(Get<ComboMeleeWeapon.Step>(gauntletCombo, "dashStep").effects[0].rarityFrames[0].frames[0].name.StartsWith("Gauntlet"), "건틀릿 대시 원본이 바뀜");
            VerifyElements(combo, steps.Concat(new[] { claws, roar.step }), roar, failures);
            VerifyRuntime(data, failures);
            // 원본 건틀릿이 바뀌지 않았는지 확인합니다.
            Check(original[0].effects[0].rarityFrames[0].frames[0].name.StartsWith("GauntletAttack"), "건틀릿 원본이 바뀜");
            File.WriteAllText(LogPath, (failures.Count == 0 ? "PASS" : "FAIL " + string.Join("\n- ", failures)) +
                $"\nID={data.ID}, 동작={steps.Length}, 타격={steps.Sum(step => step.hits.Length)}\n", Encoding.UTF8);
        }

        private static readonly EquipmentTrait[] Elements =
        {
            EquipmentTrait.Fire, EquipmentTrait.Ice, EquipmentTrait.Lightning, EquipmentTrait.Poison,
            EquipmentTrait.Curse, EquipmentTrait.Holy, EquipmentTrait.Demonic
        };

        /// <summary>모든 그림에 속성 그림이 있고 장수와 PPU가 맞는지 확인합니다.</summary>
        private static void VerifyElements(ComboMeleeWeapon combo, IEnumerable<ComboMeleeWeapon.Step> steps,
            ComboMeleeWeapon.ChargedAttack roar, List<string> failures)
        {
            MeleeElementEffectData elements = Get<MeleeElementEffectData>(combo, "elementEffects");
            List<Sprite[]> clips = steps.SelectMany(step => step.effects.Select(cue => cue.rarityFrames[0].frames)
                .Concat(step.hits.Select(hit => hit.hitEffectRarityFrames[0].frames))).ToList();
            clips.Add(roar.gatherFrames[0].frames);
            clips.Add(roar.auraFrames[0].frames);
            foreach (Sprite[] clip in clips)
            {
                if (clip.Any(sprite => sprite == null || !Mathf.Approximately(sprite.pixelsPerUnit, EffectPixelsPerUnit)))
                    failures.Add($"PPU 오류({EffectPixelsPerUnit} 아님): {clip[0]?.name}");
            }
            foreach (EquipmentTrait trait in Elements)
            {
                foreach (Sprite[] clip in clips)
                {
                    Sprite[] changed = elements.GetFrames(trait, clip);
                    if (changed == clip || changed.Length != clip.Length || changed.Any(sprite => sprite == null || !sprite.name.Contains("_" + trait + "_")))
                        failures.Add($"{trait} 그림 오류: {clip[0].name}");
                    else if (changed.Any(sprite => !Mathf.Approximately(sprite.pixelsPerUnit, EffectPixelsPerUnit)))
                        failures.Add($"{trait} PPU 오류({EffectPixelsPerUnit} 아님): {clip[0].name}");
                }
            }
        }

        private sealed class DummyTarget : MonoBehaviour, IDamageable
        {
            public int hits;
            public float damage;

            public void TakeDamage(float amount, bool isCritical = false)
            {
                hits++;
                damage += amount;
            }
        }

        private static object Call(object target, string name, params object[] args)
        {
            for (Type type = target.GetType(); type != null; type = type.BaseType)
            {
                MethodInfo method = type.GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly,
                    null, args.Select(arg => arg.GetType()).ToArray(), null);
                if (method != null) return method.Invoke(target, args);
            }
            return null;
        }

        private static void SetField(object target, string name, object value)
        {
            for (Type type = target.GetType(); type != null; type = type.BaseType)
            {
                FieldInfo field = type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly);
                if (field == null) continue;
                field.SetValue(target, value);
                return;
            }
            throw new MissingFieldException(target.GetType().Name, name);
        }

        /// <summary>실제 무기를 임시로 들려 적중 수와 화면을 확인합니다. 만든 오브젝트는 모두 치웁니다.</summary>
        private static void VerifyRuntime(WeaponData source, List<string> failures)
        {
            using var sceneCleanup = new EditorSceneCleanupScope();
            List<Object> cleanup = new List<Object>();
            try
            {
                GameObject root = new GameObject("TigerPawValidationRoot") { hideFlags = HideFlags.HideAndDontSave };
                cleanup.Add(root);
                root.transform.position = new Vector3(1500f, 0f, 0f);
                SpriteRenderer body = root.AddComponent<SpriteRenderer>();
                body.sprite = AssetDatabase.LoadAllAssetsAtPath("Assets/Nytherion/Art/Characters/Player/BoxCharacter/BoxCharacterSheet.png").OfType<Sprite>().FirstOrDefault();
                Transform point = new GameObject("WeaponPoint").transform;
                Transform meleePoint = new GameObject("MeleeWeaponPoint").transform;
                point.SetParent(root.transform, false);
                meleePoint.SetParent(root.transform, false);
                PlayerCombat combat = root.AddComponent<PlayerCombat>();
                SetField(combat, "weaponPoint", point);
                SetField(combat, "meleeWeaponPoint", meleePoint);
                Call(combat, "Awake");
                Call(root.AddComponent<PlayerRelicManager>(), "Awake");
                PlayerManager manager = root.AddComponent<PlayerManager>();
                PlayerData player = ScriptableObject.CreateInstance<PlayerData>();
                cleanup.Add(player);
                player.maxHealth = player.maxMana = 100f;
                player.rangedDamage = 10f;
                player.rangedSpeed = player.critDamageMultiplier = 1f;
                player.skillDamageMultiplier = player.skillCooldownMultiplier = player.projectileSizeMultiplier = 1f;
                player.critChance = 0f;
                SetField(manager, "basePlayerData", player);
                manager.Initialize();
                if (manager.currentPlayerData != null) cleanup.Add(manager.currentPlayerData);

                GameObject enemyObject = new GameObject("TigerPawDummy") { hideFlags = HideFlags.HideAndDontSave, tag = "Enemy" };
                cleanup.Add(enemyObject);
                enemyObject.AddComponent<CircleCollider2D>().radius = 0.1f;
                DummyTarget enemy = enemyObject.AddComponent<DummyTarget>();

                WeaponData data = Object.Instantiate(source);
                data.hideFlags = HideFlags.HideAndDontSave;
                cleanup.Add(data);
                data.ApplyRarityStats(Rarity.Legendary);
                combat.EquipWeapon(data.weaponPrefab, data);
                ComboMeleeWeapon weapon = combat.currentWeapon as ComboMeleeWeapon;
                if (weapon == null)
                {
                    failures.Add("장착 실패");
                    return;
                }
                weapon.gameObject.hideFlags = HideFlags.HideAndDontSave;
                Call(weapon, "Awake");
                Call(weapon, "OnEnable");
                Set(weapon, "swingSounds", Array.Empty<ComboMeleeWeapon.SoundSet>());

                foreach (Vector2 aim in new[] { Vector2.right, Vector2.left, Vector2.up })
                {
                    // 86픽셀은 시안의 적 거리, 150픽셀은 호랑이만 닿는 거리입니다.
                    foreach ((float distance, int expected) in new[] { (86f * EffectScale, 12), (150f * EffectScale, 1) })
                    {
                        enemyObject.transform.position = root.transform.position + (Vector3)(aim * (distance / 32f));
                        Physics2D.SyncTransforms();
                        enemy.hits = 0;
                        SetField(weapon, "nextStepIndex", 0);
                        for (int step = 0; step < 4; step++)
                        {
                            weapon.Attack(aim);
                            for (int tick = 0; tick < 80 && Get<object>(weapon, "currentStep") != null; tick++)
                            {
                                Call(weapon, "AdvanceStep", 1f / 30f);
                                Call(weapon, "DrawWeapon");
                                Call(weapon, "DrawStabEffects", 1f / 30f);
                                if (distance < 100f * EffectScale && aim != Vector2.up && Array.IndexOf(CaptureTicks[step], tick) >= 0)
                                    Capture(root, $"{(aim.x > 0f ? "right" : "left")}-{step}-{tick}");
                            }
                        }
                        if (enemy.hits != expected) failures.Add($"[{aim}] {distance}픽셀 적중={enemy.hits} (기대 {expected})");
                    }
                }
                VerifySpecials(root, combat, weapon, data, enemyObject, enemy, cleanup, failures);
            }
            finally
            {
                foreach (Object item in cleanup)
                {
                    if (item != null) Object.DestroyImmediate(item);
                }
            }
        }

        private static void Play(ComboMeleeWeapon weapon, Action<int> onTick)
        {
            for (int tick = 0; tick < 45; tick++)
            {
                if (Get<object>(weapon, "currentStep") != null) Call(weapon, "AdvanceStep", 1f / 30f);
                Call(weapon, "UpdateChargeState", 1f / 30f);
                Call(weapon, "DrawWeapon");
                Call(weapon, "DrawChargedAttack", 1f / 30f, 1f / 30f);
                Call(weapon, "DrawStabEffects", 1f / 30f);
                onTick(tick);
            }
        }

        /// <summary>대시 할퀴기와 포효의 적중 수, 벽 막힘, 모으기 그림, 속성 화면을 확인합니다.</summary>
        private static void VerifySpecials(GameObject root, PlayerCombat combat, ComboMeleeWeapon weapon, WeaponData data,
            GameObject enemyObject, DummyTarget enemy, List<Object> cleanup, List<string> failures)
        {
            void Place(Vector2 offset)
            {
                enemyObject.transform.position = root.transform.position + (Vector3)offset;
                Physics2D.SyncTransforms();
                enemy.hits = 0;
            }
            bool AnyShown(string prefix) => root.GetComponentsInChildren<SpriteRenderer>(true).Any(item => item.enabled && item.name.StartsWith(prefix));

            ComboMeleeWeapon.Step dash = Get<ComboMeleeWeapon.Step>(weapon, "dashStep");
            foreach (Vector2 aim in new[] { Vector2.right, Vector2.left, Vector2.up })
            {
                Place(aim * (ClawDistance / 32f));
                Call(weapon, "BeginStep", dash, aim);
                Play(weapon, tick => { });
                if (enemy.hits != 2) failures.Add($"[대시 {aim}] 적중={enemy.hits} (기대 2)");
                // 위쪽 240픽셀(배율 적용)은 카메라(위아래 5칸) 밖이므로 건틀릿 레이저처럼 맞지 않습니다.
                foreach ((float distance, int expected) in new[] { (100f * EffectScale, 2), (150f * EffectScale, 2), (240f * EffectScale, aim == Vector2.up ? 0 : 1) })
                {
                    Place(aim * (distance / 32f));
                    weapon.AttackWithGenericCharge(aim, default, 1f);
                    Play(weapon, tick => { });
                    if (enemy.hits != expected) failures.Add($"[포효 {aim}] {distance}픽셀 적중={enemy.hits} (기대 {expected})");
                }
            }

            // 벽 뒤의 적은 맞지 않고, 파동 그림도 벽에서 사라집니다.
            GameObject wall = new GameObject("TigerPawWall") { hideFlags = HideFlags.HideAndDontSave, layer = LayerMask.NameToLayer("Wall") };
            cleanup.Add(wall);
            wall.AddComponent<BoxCollider2D>().size = new Vector2(1f, 6f);
            wall.transform.position = root.transform.position + new Vector3(3.5f, 0f, 0f);
            Place(new Vector2(5f, 0f));
            int waves = 0;
            weapon.AttackWithGenericCharge(Vector2.right, default, 1f);
            Play(weapon, tick => waves = Mathf.Max(waves, tick >= 3 ? root.GetComponentsInChildren<SpriteRenderer>(true)
                .Count(item => item.enabled && item.sprite != null && item.sprite.name.Contains("_Wave") &&
                    // 벽은 96픽셀 앞에 있고 파동은 k번째 그림에서 약 43+15k픽셀이므로 다섯 번째 그림(약 103픽셀)부터는 보이면 안 됩니다.
                    int.Parse(item.sprite.name.Substring(item.sprite.name.LastIndexOf('_') + 1)) >= 4) : 0));
            if (enemy.hits != 0 || waves != 0) failures.Add($"[포효] 벽 뒤 적중={enemy.hits}, 벽을 넘은 파동={waves}");
            Object.DestroyImmediate(wall);
            Place(new Vector2(100f, 0f));
            // 앞선 검사의 타격 이펙트가 겹치지 않는 자리에서 찍습니다.
            root.transform.position += new Vector3(0f, 500f, 0f);

            foreach (EquipmentTrait element in new[] { EquipmentTrait.None }.Concat(Elements))
            {
                data.traits = element == EquipmentTrait.None ? new List<EquipmentTrait>() : new List<EquipmentTrait> { element };
                Vector2 aim = element == EquipmentTrait.Ice ? Vector2.left : Vector2.right;
                SetField(combat, "isGenericCharging", true);
                SetField(combat, "genericChargeTime", 100f);
                for (int i = 0; i < 4; i++)
                {
                    Call(weapon, "UpdateChargeState", 1f / 30f);
                    Call(weapon, "DrawWeapon");
                    Call(weapon, "DrawChargedAttack", 1f / 30f, 1f / 30f);
                }
                if (!AnyShown("ChargeAura") || !AnyShown("ChargeGather")) failures.Add($"[{element}] 모으기 그림이 나오지 않음");
                Capture(root, $"{element}-charge");
                SetField(combat, "isGenericCharging", false);
                SetField(combat, "genericChargeTime", 0f);
                weapon.AttackWithGenericCharge(aim, default, 1f);
                Play(weapon, tick =>
                {
                    if (tick != 6) return;
                    Capture(root, $"{element}-roar");
                    string shown = string.Join(",", root.GetComponentsInChildren<SpriteRenderer>(true)
                        .Where(item => item.enabled && item.sprite != null && item.sprite.name.StartsWith("TigerPawSpecial")).Select(item => item.sprite.name));
                    if (element != EquipmentTrait.None && !shown.Contains("_" + element + "_")) failures.Add($"[{element}] 속성 그림이 아님: {shown}");
                });
                if (AnyShown("Charge") || AnyShown("Beam") || AnyShown("Stab")) failures.Add($"[{element}] 포효가 끝난 뒤 그림이 남음");
                Call(weapon, "BeginStep", dash, aim);
                Play(weapon, tick => { if (tick == 8) Capture(root, $"{element}-dash"); });
            }
        }

        private static readonly int[][] CaptureTicks = { new[] { 3, 7 }, new[] { 3 }, new[] { 4, 9 }, new[] { 9, 13, 16 } };

        private static void Capture(GameObject root, string name)
        {
            GameObject cameraObject = new GameObject("TigerPawCamera") { hideFlags = HideFlags.HideAndDontSave };
            RenderTexture target = new RenderTexture(960, 540, 24);
            Texture2D image = new Texture2D(960, 540, TextureFormat.RGB24, false);
            RenderTexture previous = RenderTexture.active;
            Material unlit = new Material(Shader.Find("Sprites/Default"));
            SpriteRenderer[] renderers = root.GetComponentsInChildren<SpriteRenderer>(true);
            Material[] materials = renderers.Select(item => item.sharedMaterial).ToArray();
            try
            {
                foreach (SpriteRenderer item in renderers) item.sharedMaterial = unlit;
                Camera camera = cameraObject.AddComponent<Camera>();
                camera.transform.position = root.transform.position + new Vector3(0f, 0f, -10f);
                camera.orthographic = true;
                camera.orthographicSize = 4.94f;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color32(58, 70, 62, 255);
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, 960, 540), 0, 0);
                image.Apply();
                File.WriteAllBytes($"{OutputDir}/capture-{name}.png", image.EncodeToPNG());
            }
            finally
            {
                for (int i = 0; i < renderers.Length; i++) renderers[i].sharedMaterial = materials[i];
                RenderTexture.active = previous;
                Object.DestroyImmediate(cameraObject);
                Object.DestroyImmediate(image);
                Object.DestroyImmediate(unlit);
                target.Release();
                Object.DestroyImmediate(target);
            }
        }
    }
}
