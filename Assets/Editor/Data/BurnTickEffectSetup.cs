using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using Nytherion.Data.ScriptableObjects;
using Nytherion.GamePlay.Combat;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    public static class BurnTickEffectSetup
    {
        private const string SparkSheetPath = "Assets/Nytherion/Art/Combat/VFX/Sprites/StatusEffects/BurnSparkSheet.png";
        private const string TongueSheetPath = "Assets/Nytherion/Art/Combat/VFX/Sprites/StatusEffects/BurnTongueSheet.png";
        private const string PrefabPath = "Assets/Prefabs/Gameplay/Combat/VFX/BurnTickVFX.prefab";
        private const string DataPath = "Assets/Nytherion/Data/StatusEffectDatabase.asset";

        [MenuItem("Tools/Nytherion/상태이상/화상 피해 이펙트 연결")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("편집 모드에서 실행해 주세요.");

            ConfigureSheetImporter(SparkSheetPath);
            ConfigureSheetImporter(TongueSheetPath);

            Texture2D sparkSheet = AssetDatabase.LoadAssetAtPath<Texture2D>(SparkSheetPath);
            Texture2D tongueSheet = AssetDatabase.LoadAssetAtPath<Texture2D>(TongueSheetPath);
            StatusEffectDatabase data = AssetDatabase.LoadAssetAtPath<StatusEffectDatabase>(DataPath);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);

            if (sparkSheet == null || tongueSheet == null || data == null || prefab == null || prefab.GetComponent<BurnTickVFX>() == null)
                throw new InvalidOperationException("화상 시트 2장, 프리팹 또는 상태이상 데이터베이스를 확인해 주세요.");

            GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                BurnTickVFX effect = root.GetComponent<BurnTickVFX>();
                SerializedObject so = new SerializedObject(effect);

                // 불똥(주 입자)
                so.FindProperty("animationSheet").objectReferenceValue = sparkSheet;
                so.FindProperty("emissionPerSecond").floatValue = 13f;
                so.FindProperty("maxParticles").intValue = 48;
                so.FindProperty("minLifetime").floatValue = 0.6f;
                so.FindProperty("maxLifetime").floatValue = 0.9f;
                so.FindProperty("minRiseSpeed").floatValue = 0.8f;
                so.FindProperty("maxRiseSpeed").floatValue = 1.3f;
                so.FindProperty("horizontalDrift").floatValue = 0.08f;

                // 화상 전용 확장 옵션 (저주/어둠 프리팹은 기본값 false 유지)
                so.FindProperty("disableSizeOverLifetime").boolValue = true;
                so.FindProperty("disableFadeOverLifetime").boolValue = true;
                so.FindProperty("scaleEmissionByBodyWidth").boolValue = true;
                so.FindProperty("minBodyWidthEmissionScale").floatValue = 1f;
                so.FindProperty("maxBodyWidthEmissionScale").floatValue = 2.5f;

                // 작은 불꽃(보조 입자)
                so.FindProperty("secondaryAnimationSheet").objectReferenceValue = tongueSheet;
                so.FindProperty("secondaryEmissionPerSecond").floatValue = 3f;
                so.FindProperty("secondaryMaxParticles").intValue = 48;
                so.FindProperty("secondaryMinLifetime").floatValue = 0.45f;
                so.FindProperty("secondaryMaxLifetime").floatValue = 0.6f;
                so.FindProperty("secondaryMinRiseSpeed").floatValue = 0.6f;
                so.FindProperty("secondaryMaxRiseSpeed").floatValue = 0.9f;
                so.FindProperty("secondaryHorizontalDrift").floatValue = 0.08f;
                so.FindProperty("secondaryCenterBiasedX").boolValue = true;

                so.ApplyModifiedPropertiesWithoutUndo();

                foreach (SpriteRenderer oldFlame in root.GetComponentsInChildren<SpriteRenderer>(true))
                    oldFlame.enabled = false;
                effect.enabled = false;

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                BurnTickVFX savedEffect = saved.GetComponent<BurnTickVFX>();
                if (data.burnTickPrefab != savedEffect)
                {
                    data.burnTickPrefab = savedEffect;
                    EditorUtility.SetDirty(data);
                    AssetDatabase.SaveAssetIfDirty(data);
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            Debug.Log("[BurnTickEffectSetup] 화상 V2(불똥 + 작은 불꽃) 설정 및 검증을 완료했습니다.", data);
        }

        private static void ConfigureSheetImporter(string sheetPath)
        {
            if (!File.Exists(sheetPath))
                throw new FileNotFoundException("화상 시트 PNG 누락", sheetPath);

            AssetDatabase.ImportAsset(sheetPath, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(sheetPath) as TextureImporter;
            if (importer == null)
                throw new InvalidOperationException("TextureImporter를 찾을 수 없습니다: " + sheetPath);

            bool dirty = importer.textureType != TextureImporterType.Default ||
                         importer.filterMode != FilterMode.Point ||
                         importer.wrapMode != TextureWrapMode.Clamp ||
                         importer.mipmapEnabled ||
                         !importer.alphaIsTransparency ||
                         importer.textureCompression != TextureImporterCompression.Uncompressed;
            if (dirty)
            {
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
}
