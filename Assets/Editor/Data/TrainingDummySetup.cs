using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Nytherion.Core.Interfaces;
using Nytherion.Core.Managers;
using Nytherion.Data.ScriptableObjects.Enemy;
using Nytherion.GamePlay.Characters.Enemy;
using Nytherion.GamePlay.Combat;
using Nytherion.UI.Test;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    /// <summary>허수아비 자산 생성과 실제 디버그 패널의 플레이 모드 검증 도구입니다.</summary>
    public static class TrainingDummySetup
    {
        public const string PrefabPath = "Assets/Prefabs/Debug/TrainingDummy.prefab";
        public const string DataPath = "Assets/Nytherion/Data/ScriptableObjects/Enemy/TrainingDummy.asset";
        private const string Output = "output/training-dummy";

        [MenuItem("Tools/Nytherion/Training Dummy/Create Assets And Connect Panel")]
        public static void CreateAssets()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            GameObject playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Prefabs/Gameplay/Characters/Player/Player.prefab");
            SpriteRenderer playerSprite = playerPrefab.GetComponent<SpriteRenderer>();
            CapsuleCollider2D playerBody = playerPrefab.GetComponent<CapsuleCollider2D>();
            EnemyData data = AssetDatabase.LoadAssetAtPath<EnemyData>(DataPath);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<EnemyData>();
                data.enemyName = "허수아비";
                // 체력 소모는 TrainingDummy가 생략하므로 큰 수나 Infinity를 저장하지 않습니다.
                data.maxHealth = 1f;
                data.moveSpeed = 0f;
                data.damageAmount = 0;
                data.detectRange = 0f;
                data.dropChance = 0f;
                AssetDatabase.CreateAsset(data, DataPath);
            }

            GameObject root = new GameObject("TrainingDummy");
            try
            {
                root.tag = "Enemy";
                root.layer = LayerMask.NameToLayer("Enemy");
                root.transform.localScale = playerPrefab.transform.localScale;
                SpriteRenderer sprite = root.AddComponent<SpriteRenderer>();
                EditorUtility.CopySerialized(playerSprite, sprite);
                CapsuleCollider2D body = root.AddComponent<CapsuleCollider2D>();
                body.size = playerBody.size;
                body.offset = playerBody.offset;
                body.direction = playerBody.direction;
                Rigidbody2D rigidbody = root.AddComponent<Rigidbody2D>();
                rigidbody.bodyType = RigidbodyType2D.Kinematic;
                rigidbody.gravityScale = 0f;
                rigidbody.constraints = RigidbodyConstraints2D.FreezeAll;
                root.AddComponent<StatusEffectManager>();
                TrainingDummy dummy = root.AddComponent<TrainingDummy>();
                dummy.enemyData = data;
                SerializedObject dummyObject = new SerializedObject(dummy);
                dummyObject.FindProperty("spriteRenderer").objectReferenceValue = sprite;
                dummyObject.FindProperty("groundBodyCollider").objectReferenceValue = body;
                dummyObject.ApplyModifiedPropertiesWithoutUndo();
                EnemyHitAreaSetup.FitToSprite(dummy);
                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                data.enemyPrefab = prefab;
                EditorUtility.SetDirty(data);
            }
            finally { Object.DestroyImmediate(root); }

            TrainingDummy source = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath).GetComponent<TrainingDummy>();
            int connected = 0;
            Directory.CreateDirectory(Output);
            foreach (DebugPanelUI debugPanel in Object.FindObjectsOfType<DebugPanelUI>(true))
            {
                if (debugPanel.gameObject.scene.path != "Assets/Scenes/GameScene.unity") continue;
                string backup = Output + "/GameScene-before-training-dummy.unity";
                if (!File.Exists(backup)) EditorSceneManager.SaveScene(debugPanel.gameObject.scene, backup, true);
                SerializedObject serializedPanel = new SerializedObject(debugPanel);
                serializedPanel.FindProperty("trainingDummyPrefab").objectReferenceValue = source;
                serializedPanel.ApplyModifiedProperties();
                EditorSceneManager.MarkSceneDirty(debugPanel.gameObject.scene);
                EditorSceneManager.SaveScene(debugPanel.gameObject.scene);
                connected++;
            }
            AssetDatabase.SaveAssets();
        }

    }
}
