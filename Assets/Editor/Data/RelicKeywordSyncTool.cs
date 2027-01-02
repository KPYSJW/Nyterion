using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Nytherion.Core.Data;
using Nytherion.Core.Enums;
using Nytherion.Core.Managers;
using Nytherion.Core.Utils;
using Nytherion.Data.ScriptableObjects.Relics;
using Nytherion.GamePlay.Relics;
using Nytherion.UI.RelicBoard;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using VContainer;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    /// <summary>
    /// 확정 분류표(Assets/Editor/Data/RelicKeywordsTable.json)를 읽어 유물 에셋의 keywords 필드만 동기화하고 검증한다.
    /// </summary>
    public static class RelicKeywordSyncTool
    {
        public const string TableAssetPath = "Assets/Editor/Data/RelicKeywordsTable.json";
        private const string RelicsDataRoot = "Assets/Nytherion/Data/ScriptableObjects/Relics";

        [Serializable]
        private sealed class KeywordTableEntry
        {
            public string asset;
            public string name;
            public string[] keywords;
        }

        public static Dictionary<string, RelicKeyword> LoadKeywordTable()
        {
            if (!File.Exists(TableAssetPath))
            {
                throw new FileNotFoundException("유물 효과 분류표 JSON을 찾을 수 없습니다.", TableAssetPath);
            }

            string json = File.ReadAllText(TableAssetPath);
            List<KeywordTableEntry> entries = JsonConvert.DeserializeObject<List<KeywordTableEntry>>(json);
            if (entries == null || entries.Count == 0)
            {
                throw new InvalidOperationException("유물 효과 분류표가 비어 있습니다.");
            }

            var table = new Dictionary<string, RelicKeyword>(StringComparer.OrdinalIgnoreCase);
            foreach (KeywordTableEntry entry in entries)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.asset))
                {
                    throw new InvalidOperationException("유물 효과 분류표에 경로가 비어 있는 항목이 있습니다.");
                }

                string normalizedPath = NormalizePath(entry.asset);
                if (table.ContainsKey(normalizedPath))
                {
                    throw new InvalidOperationException($"유물 효과 분류표에 중복된 에셋 경로가 있습니다: {normalizedPath}");
                }

                RelicKeyword flags = RelicKeyword.None;
                if (entry.keywords != null)
                {
                    foreach (string keywordName in entry.keywords)
                    {
                        if (!Enum.TryParse(keywordName, false, out RelicKeyword parsed) || parsed == RelicKeyword.None)
                        {
                            throw new InvalidOperationException(
                                $"유물 '{normalizedPath}'에 알 수 없는 효과 키워드가 있습니다: '{keywordName}'");
                        }
                        flags |= parsed;
                    }
                }

                table.Add(normalizedPath, flags);
            }

            return table;
        }

        [MenuItem("Tools/Nytherion/유물/효과 분류 동기화")]
        public static void SyncKeywordsMenu()
        {
            int changed = SyncKeywordsFromTable(out int totalRelics, out int mappedCount);
            Debug.Log($"[RelicKeywordSync] 동기화 완료: 전체={totalRelics}, 표 매핑={mappedCount}, 변경={changed}");
        }

        /// <summary>
        /// 분류표 기준으로 모든 RelicData 에셋의 keywords 필드만 갱신한다.
        /// 표에 없는 유물(비활성 등)은 None으로 설정하며, 값이 이미 같으면 Dirty 처리하지 않는다.
        /// </summary>
        public static int SyncKeywordsFromTable(out int totalRelics, out int mappedCount)
        {
            Dictionary<string, RelicKeyword> table = LoadKeywordTable();
            string[] guids = AssetDatabase.FindAssets("t:RelicData", new[] { RelicsDataRoot });

            var foundPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int changed = 0;
            mappedCount = 0;
            totalRelics = 0;

            foreach (string guid in guids)
            {
                string path = NormalizePath(AssetDatabase.GUIDToAssetPath(guid));
                RelicData relic = AssetDatabase.LoadAssetAtPath<RelicData>(path);
                if (relic == null) continue;

                totalRelics++;
                foundPaths.Add(path);

                bool inTable = table.TryGetValue(path, out RelicKeyword target);
                if (inTable)
                {
                    mappedCount++;
                }
                else
                {
                    target = RelicKeyword.None;
                }

                if (relic.keywords != target)
                {
                    relic.keywords = target;
                    EditorUtility.SetDirty(relic);
                    changed++;
                }
            }

            List<string> missingInProject = table.Keys.Where(p => !foundPaths.Contains(p)).ToList();
            if (missingInProject.Count > 0)
            {
                throw new InvalidOperationException(
                    $"분류표에 있지만 프로젝트에 없는 유물 에셋({missingInProject.Count}): {string.Join(", ", missingInProject.Take(10))}");
            }

            if (changed > 0)
            {
                AssetDatabase.SaveAssets();
            }

            return changed;
        }

        private static string NormalizePath(string path) => path.Replace('\\', '/');

    }
}
