using System;
using System.IO;
using System.Reflection;
using System.Collections.Generic;
using Nytherion.Data.ScriptableObjects;
using Nytherion.GamePlay.Combat;
using UnityEditor;
using UnityEngine;

namespace Nytherion.Editor
{
    public static class ChillSnowEffectSetup
    {
        private const string FirstVariantPath = "Assets/Nytherion/Art/Combat/VFX/Sprites/StatusEffects/ChillCrystalA.png";
        private const string SecondVariantPath = "Assets/Nytherion/Art/Combat/VFX/Sprites/StatusEffects/ChillCrystalB.png";
        private const string SheetPath = "Assets/Nytherion/Art/Combat/VFX/Sprites/StatusEffects/ChillCrystalVariants.png";
        private const string PrefabPath = "Assets/Prefabs/Gameplay/Combat/VFX/ChillSnowVFX.prefab";
        private const string DataPath = "Assets/Nytherion/Data/StatusEffectDatabase.asset";

        [MenuItem("Tools/Nytherion/상태이상/냉기 눈 결정 이펙트 연결")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");
            BuildAnimationSheet();
            Texture2D sheet = AssetDatabase.LoadAssetAtPath<Texture2D>(SheetPath);
            StatusEffectDatabase data = AssetDatabase.LoadAssetAtPath<StatusEffectDatabase>(DataPath);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (sheet == null || data == null || prefab == null || prefab.GetComponent<ChillSnowVFX>() == null)
                throw new InvalidOperationException("냉기 시트, 프리팹과 상태이상 데이터베이스를 확인해 주세요.");
            GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                ChillSnowVFX effect = root.GetComponent<ChillSnowVFX>();
                SerializedObject serialized = new SerializedObject(effect);
                serialized.FindProperty("animationSheet").objectReferenceValue = sheet;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                foreach (SpriteRenderer oldRenderer in root.GetComponentsInChildren<SpriteRenderer>(true)) oldRenderer.enabled = false;
                effect.enabled = false;
                GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                ChillSnowVFX savedEffect = saved.GetComponent<ChillSnowVFX>();
                if (data.chillSnowPrefab != savedEffect)
                {
                    data.chillSnowPrefab = savedEffect;
                    EditorUtility.SetDirty(data);
                    AssetDatabase.SaveAssetIfDirty(data);
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            Debug.Log("[ChillSnowEffectSetup] 냉기 애니메이션 2종을 무작위 행 파티클로 연결했습니다.", data);
        }

        private static void BuildAnimationSheet()
        {
            // 원본의 위쪽 행부터 왼쪽→오른쪽 순서로 읽어 종류마다 한 행으로 배치합니다.
            Texture2D atlas = new Texture2D(320, 64, TextureFormat.RGBA32, false);
            try
            {
                string[] paths = { FirstVariantPath, SecondVariantPath };
                for (int variant = 0; variant < paths.Length; variant++)
                {
                    Texture2D source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    try
                    {
                        if (!source.LoadImage(File.ReadAllBytes(paths[variant])) || source.width != 160 || source.height != 64)
                            throw new InvalidOperationException("냉기 원본은 160×64, 32×32 프레임 10장이어야 합니다: " + paths[variant]);
                        for (int frame = 0; frame < 10; frame++)
                            atlas.SetPixels(frame * 32, (1 - variant) * 32, 32, 32,
                                source.GetPixels(frame % 5 * 32, (1 - frame / 5) * 32, 32, 32));
                    }
                    finally { UnityEngine.Object.DestroyImmediate(source); }
                }
                atlas.Apply();
                File.WriteAllBytes(SheetPath, atlas.EncodeToPNG());
            }
            finally { UnityEngine.Object.DestroyImmediate(atlas); }
            AssetDatabase.ImportAsset(SheetPath, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(SheetPath);
            importer.textureType = TextureImporterType.Default;
            importer.filterMode = FilterMode.Point;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }

    }
}

