using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Nytherion.Core.Enums;
using Nytherion.GamePlay.Combat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    public static class SpiritsGuidanceLeafTrailSetup
    {

        private const string SpriteFolder = "Assets/Nytherion/Art/Combat/VFX/Sprites/Weapons/SpiritsGuidance/TailLeaf";
        private const string ProjPrefabPath = "Assets/Prefabs/Gameplay/Combat/Proj/Spirits'GuidanceProj.prefab";

        private static readonly string[] TierNames = { "Common", "Uncommon", "Rare", "Epic", "Legendary" };
        private static readonly string[] ColorNames = { "Green", "Violet", "Amber" };
        private static readonly Vector2Int CellSize = new Vector2Int(14, 14);
        private static readonly Vector2 CenterPivot = new Vector2(0.5f, 0.5f);
        private const int FrameCount = 6;
        private const float PixelsPerUnit = 32f;

        [MenuItem("Tools/Nytherion/발사 연출/24번 정령의 인도 잎 꼬리 적용")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");
            }

            var log = new List<string>();
            var framesTable = new Sprite[TierNames.Length, ColorNames.Length][];

            for (int t = 0; t < TierNames.Length; t++)
            {
                for (int c = 0; c < ColorNames.Length; c++)
                {
                    string path = $"{SpriteFolder}/SpiritsGuidanceTailLeaf_{TierNames[t]}_{ColorNames[c]}.png";
                    IgnitionMuzzleSetup.SliceSheet(path, CellSize, FrameCount, CenterPivot, PixelsPerUnit);
                    Sprite[] frames = IgnitionMuzzleSetup.LoadFrames(path);
                    if (frames.Length != FrameCount)
                    {
                        throw new InvalidOperationException($"{path} 프레임 수 불일치: {frames.Length}");
                    }
                    framesTable[t, c] = frames;
                }
            }
            log.Add("PASS 15장 시트 슬라이스 완료 (84x14, 14x14 x 6, 32PPU, Point, 무압축, 가운데 피벗)");

            GameObject root = PrefabUtility.LoadPrefabContents(ProjPrefabPath);
            try
            {
                SpiritsGuidanceTrail oldTrail = root.GetComponent<SpiritsGuidanceTrail>();
                if (oldTrail != null)
                {
                    Object.DestroyImmediate(oldTrail, true);
                    log.Add("PASS Spirits'GuidanceProj.prefab에서 기존 SpiritsGuidanceTrail 제거");
                }

                SpiritsGuidanceLeafTrail leafTrail = root.GetComponent<SpiritsGuidanceLeafTrail>()
                    ?? root.AddComponent<SpiritsGuidanceLeafTrail>();

                var so = new SerializedObject(leafTrail);
                SerializedProperty setsProp = so.FindProperty("tierLeafSets");
                setsProp.arraySize = TierNames.Length;

                for (int t = 0; t < TierNames.Length; t++)
                {
                    SerializedProperty setProp = setsProp.GetArrayElementAtIndex(t);
                    AssignSpriteArray(setProp.FindPropertyRelative("greenFrames"), framesTable[t, 0]);
                    AssignSpriteArray(setProp.FindPropertyRelative("violetFrames"), framesTable[t, 1]);
                    AssignSpriteArray(setProp.FindPropertyRelative("amberFrames"), framesTable[t, 2]);
                }

                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, ProjPrefabPath);
                log.Add("PASS Spirits'GuidanceProj.prefab SpiritsGuidanceLeafTrail 15종(5등급x3색x6프레임) 연결 완료");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[SpiritsGuidanceLeafTrailSetup] 24번 정령의 인도 투사체 꼬리 적용 완료");
        }

        private static void AssignSpriteArray(SerializedProperty prop, Sprite[] sprites)
        {
            prop.arraySize = sprites.Length;
            for (int i = 0; i < sprites.Length; i++)
            {
                prop.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
            }
        }
    }
}
