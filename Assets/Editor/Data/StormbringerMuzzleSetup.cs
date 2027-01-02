using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Nytherion.Core.Enums;
using Nytherion.Core.Managers;
using Nytherion.Data.ScriptableObjects.Weapons;
using Nytherion.GamePlay.Combat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    public static class StormbringerMuzzleSetup
    {

        private const string SpriteFolder = "Assets/Nytherion/Art/Combat/VFX/Sprites/Weapons/Stormbringer/TierMuzzle";
        private const string AnimFolder = "Assets/Nytherion/Art/Combat/VFX/Animations/Weapons/StormbringerTierMuzzle";
        private const string PrefabFolder = "Assets/Prefabs/Gameplay/Combat/VFX";
        private const string StormbringerAssetPath = "Assets/Nytherion/Data/ScriptableObjects/Weapons/Stormbringer.asset";

        private const float PixelsPerUnit = 32f;
        private const float ClipFps = 25f;
        private static readonly Vector2Int CellSize = new Vector2Int(128, 96);
        private static readonly Vector2 Pivot = new Vector2(0.475f, 0.4933f);
        private const int NormalFrameCount = 6;
        private const int ChargedFrameCount = 7;

        [MenuItem("Tools/Nytherion/발사 연출/번개부르미 등급별 발사 이펙트 적용")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");
            }

            IgnitionMuzzleSetup.EnsureFolder(AnimFolder);
            IgnitionMuzzleSetup.EnsureFolder(PrefabFolder);

            WeaponData stormbringer = AssetDatabase.LoadAssetAtPath<WeaponData>(StormbringerAssetPath);
            if (stormbringer == null)
            {
                throw new InvalidOperationException("Stormbringer.asset을 찾을 수 없습니다: " + StormbringerAssetPath);
            }

            string[] tierNames = IgnitionMuzzleSetup.TierNames;
            var normalPrefabs = new GameObject[tierNames.Length];
            var chargedPrefabs = new GameObject[tierNames.Length];
            var log = new List<string>();

            for (int i = 0; i < tierNames.Length; i++)
            {
                string tier = tierNames[i];

                string normalName = "StormbringerMuzzle_" + tier;
                string normalSheetPath = SpriteFolder + "/" + normalName + ".png";
                IgnitionMuzzleSetup.SliceSheet(normalSheetPath, CellSize, NormalFrameCount, Pivot, PixelsPerUnit);
                Sprite[] normalFrames = IgnitionMuzzleSetup.LoadFrames(normalSheetPath);
                if (normalFrames.Length != NormalFrameCount)
                {
                    throw new InvalidOperationException($"{normalName} 프레임 수 불일치: {normalFrames.Length}");
                }
                normalPrefabs[i] = IgnitionMuzzleSetup.CreateOrUpdateEffectAssets(AnimFolder, PrefabFolder, normalName, normalFrames, ClipFps);
                log.Add($"PASS {normalName}: {normalFrames.Length}f, {ClipFps}fps, pivot {Pivot}");

                string chargedName = "StormbringerCharged_" + tier;
                string chargedSheetPath = SpriteFolder + "/" + chargedName + ".png";
                IgnitionMuzzleSetup.SliceSheet(chargedSheetPath, CellSize, ChargedFrameCount, Pivot, PixelsPerUnit);
                Sprite[] chargedFrames = IgnitionMuzzleSetup.LoadFrames(chargedSheetPath);
                if (chargedFrames.Length != ChargedFrameCount)
                {
                    throw new InvalidOperationException($"{chargedName} 프레임 수 불일치: {chargedFrames.Length}");
                }
                chargedPrefabs[i] = IgnitionMuzzleSetup.CreateOrUpdateEffectAssets(AnimFolder, PrefabFolder, chargedName, chargedFrames, ClipFps);
                log.Add($"PASS {chargedName}: {chargedFrames.Length}f, {ClipFps}fps, pivot {Pivot}");
            }

            var serialized = new SerializedObject(stormbringer);
            IgnitionMuzzleSetup.AssignObjectArray(serialized.FindProperty("rarityFireEffectPrefabs"), normalPrefabs);
            IgnitionMuzzleSetup.AssignObjectArray(serialized.FindProperty("rarityChargedFireEffectPrefabs"), chargedPrefabs);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(stormbringer);
            AssetDatabase.SaveAssets();

            Debug.Log("[StormbringerMuzzleSetup] 번개부르미 등급별 발사 이펙트 10종 적용 완료");
        }

    }
}
