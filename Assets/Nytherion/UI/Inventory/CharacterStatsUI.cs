using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Nytherion.Data.ScriptableObjects.Player;
using Nytherion.Core.Managers;
using VContainer;
using VContainer.Unity;
using Nytherion.Core.Utils;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

namespace Nytherion.UI.Inventory
{
    public class CharacterStatsUI : MonoBehaviour, IInitializable
    {
        public readonly struct StatDefinition
        {
            public readonly int GroupIndex;
            public readonly int RowIndexInGroup;
            public readonly string FieldName;

            public StatDefinition(int groupIndex, int rowIndexInGroup, string fieldName)
            {
                GroupIndex = groupIndex;
                RowIndexInGroup = rowIndexInGroup;
                FieldName = fieldName;
            }
        }

        [System.Serializable]
        public struct FixedStatRow
        {
            public string fieldName;
            public TextMeshProUGUI labelText;
            public TextMeshProUGUI valueText;
        }

        public static readonly StatDefinition[] FixedStatDefinitions =
        {
            // 공격 (6종)
            new StatDefinition(0, 1, "rangedDamage"),
            new StatDefinition(0, 2, "rangedSpeed"),
            new StatDefinition(0, 3, "critChance"),
            new StatDefinition(0, 4, "critDamageMultiplier"),
            new StatDefinition(0, 5, "projectileSizeMultiplier"),
            new StatDefinition(0, 6, "extraProjectiles"),
            // 생존 (4종)
            new StatDefinition(1, 1, "maxHealth"),
            new StatDefinition(1, 2, "defense"),
            new StatDefinition(1, 3, "moveSpeed"),
            new StatDefinition(1, 4, "lifesteal"),
            // 스킬 (5종)
            new StatDefinition(2, 1, "skillDamageMultiplier"),
            new StatDefinition(2, 2, "skillCooldownMultiplier"),
            new StatDefinition(2, 3, "maxMana"),
            new StatDefinition(2, 4, "manaRegenPerSecond"),
            new StatDefinition(2, 5, "chargeTimeReduction"),
        };

        public static readonly string[] ExcludedPlayerDataFields =
        {
            "dashSpeed", "dashDuration", "dashCooldown", "dashDistance",
            "meleeDamage", "meleeSpeed"
        };

        [Header("References")]
        [SerializeField] private RectTransform statsContainer;
        [SerializeField] private GameObject statCellPrefab;

        [Header("Window Fixed Layout")]
        [SerializeField] private bool useFixedRows;
        [SerializeField] private TextMeshProUGUI[] groupHeaderTexts;
        [SerializeField] private FixedStatRow[] fixedStatRows;


        private readonly List<GameObject> statCells = new List<GameObject>();
        private PlayerManager playerManager;
        private bool isLocalizationSubscribed;

        [Inject]
        public void Construct(PlayerManager playerManager)
        {
            this.playerManager = playerManager;
        }
        public void Initialize()
        {
            RefreshStatsUI();
        }

        private void Start()
        {
            // Initialize()로 이동했으므로 비워둠
        }
        private void OnEnable()
        {
            LocalizationText.LanguageChanged += OnTemporaryLanguageChanged;

            if (LocalizationText.IsConfigured)
            {
                LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
                isLocalizationSubscribed = true;
            }

            if (playerManager != null)
            {
                playerManager.OnPlayerStatsChanged -= RefreshStatsUI;
                playerManager.OnPlayerStatsChanged += RefreshStatsUI;
                RefreshStatsUI();
            }
        }

        private void OnDisable()
        {
            LocalizationText.LanguageChanged -= OnTemporaryLanguageChanged;

            if (isLocalizationSubscribed)
            {
                LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
                isLocalizationSubscribed = false;
            }

            if (playerManager != null)
            {
                playerManager.OnPlayerStatsChanged -= RefreshStatsUI;
            }
        }

        private void OnTemporaryLanguageChanged()
        {
            RefreshStatsUI();
        }

        private bool ValidateReferences()
        {
            if (playerManager == null)
            {
                Debug.LogError("PlayerManager를 찾을 수 없습니다.", this);
                return false;
            }
            if (useFixedRows)
            {
                return fixedStatRows != null && fixedStatRows.Length > 0;
            }
            if (statsContainer == null)
            {
                Debug.LogError("Stats Container가 할당되지 않았습니다.", this);
                return false;
            }
            if (statCellPrefab == null)
            {
                Debug.LogError("Stat Cell Prefab이 할당되지 않았습니다.", this);
                return false;
            }

            return true;
        }

        public void RefreshStatsUI()
        {
            if (!ValidateReferences()) return;

            if (useFixedRows)
            {
                RefreshFixedRows();
                return;
            }

            ClearStatsUI();
            CreateStatCells();
        }

        private void RefreshFixedRows()
        {
            PlayerData currentPlayerData = playerManager.currentPlayerData;
            if (currentPlayerData == null) return;

            if (groupHeaderTexts != null)
            {
                if (groupHeaderTexts.Length > 0 && groupHeaderTexts[0] != null)
                    groupHeaderTexts[0].text = LocalizationText.Get(LocalizationTables.UI, "ui.inventory.stats.attack", "공격", "Attack");
                if (groupHeaderTexts.Length > 1 && groupHeaderTexts[1] != null)
                    groupHeaderTexts[1].text = LocalizationText.Get(LocalizationTables.UI, "ui.inventory.stats.survival", "생존", "Survival");
                if (groupHeaderTexts.Length > 2 && groupHeaderTexts[2] != null)
                    groupHeaderTexts[2].text = LocalizationText.Get(LocalizationTables.UI, "ui.inventory.stats.skill", "스킬", "Skill");
            }

            if (fixedStatRows == null) return;
            for (int i = 0; i < fixedStatRows.Length; i++)
            {
                FixedStatRow row = fixedStatRows[i];
                if (row.labelText != null)
                    row.labelText.text = GetLocalizedStatName(row.fieldName);
                if (row.valueText != null)
                    row.valueText.text = FormatStatValue(row.fieldName, currentPlayerData);
            }
        }

        public static string FormatStatValue(string fieldName, PlayerData data)
        {
            if (data == null || string.IsNullOrEmpty(fieldName)) return string.Empty;
            return fieldName switch
            {
                "rangedDamage" => FormatFloatStat(fieldName, data.rangedDamage),
                "rangedSpeed" => FormatFloatStat(fieldName, data.rangedSpeed),
                "critChance" => FormatFloatStat(fieldName, data.critChance),
                "critDamageMultiplier" => FormatFloatStat(fieldName, data.critDamageMultiplier),
                "projectileSizeMultiplier" => FormatFloatStat(fieldName, data.projectileSizeMultiplier),
                "extraProjectiles" => FormatFloatStat(fieldName, data.extraProjectiles),
                "maxHealth" => FormatFloatStat(fieldName, data.maxHealth),
                "defense" => FormatFloatStat(fieldName, data.defense),
                "moveSpeed" => FormatFloatStat(fieldName, data.moveSpeed),
                "lifesteal" => FormatFloatStat(fieldName, data.lifesteal),
                "skillDamageMultiplier" => FormatFloatStat(fieldName, data.skillDamageMultiplier),
                "skillCooldownMultiplier" => FormatFloatStat(fieldName, data.skillCooldownMultiplier),
                "maxMana" => FormatFloatStat(fieldName, data.maxMana),
                "manaRegenPerSecond" => FormatFloatStat(fieldName, data.manaRegenPerSecond),
                "chargeTimeReduction" => FormatFloatStat(fieldName, data.chargeTimeReduction),
                _ => string.Empty
            };
        }

        public static string FormatFloatStat(string fieldName, float floatValue)
        {
            if (fieldName == "critChance" || fieldName == "lifesteal" || fieldName == "chargeTimeReduction" || fieldName == "critDamageMultiplier")
            {
                return $"{Mathf.RoundToInt(floatValue * 100f)}%";
            }
            if (fieldName == "skillDamageMultiplier" || fieldName == "skillCooldownMultiplier")
            {
                return $"{floatValue * 100f:0.##}%";
            }
            if (fieldName == "rangedSpeed" || fieldName == "maxMana" || fieldName == "manaRegenPerSecond")
            {
                return $"{floatValue:0.##}";
            }
            return Mathf.RoundToInt(floatValue).ToString();
        }

        private void CreateStatCells()
        {
            PlayerData currentPlayerData = playerManager.currentPlayerData;
            if (currentPlayerData == null) return;

            System.Reflection.FieldInfo[] fields = typeof(PlayerData).GetFields();
            foreach (System.Reflection.FieldInfo field in fields)
            {
                if (field.Name == "dashSpeed" || field.Name == "dashDuration" || field.Name == "dashCooldown" || field.Name == "dashDistance") continue;

                // 현재 사용하는 원거리 능력치만 공격력·공격 속도로 표시한다.
                if (field.Name == "meleeDamage" || field.Name == "meleeSpeed") continue;

                object value = field.GetValue(currentPlayerData);
                if (value == null) continue;

                string displayValue = value is float floatValue
                    ? FormatFloatStat(field.Name, floatValue)
                    : value.ToString();

                GameObject cell = CreateStatCell(field.Name, displayValue);
                if (cell != null)
                {
                    statCells.Add(cell);
                }
            }

            // 마나 항목이 추가돼도 마지막 능력치 행이 패널 아래로 넘치지 않게 합니다.
            GridLayoutGroup grid = statsContainer.GetComponent<GridLayoutGroup>();
            if (grid != null && grid.constraint == GridLayoutGroup.Constraint.FixedColumnCount)
            {
                int rows = Mathf.CeilToInt((float)statCells.Count / Mathf.Max(1, grid.constraintCount));
                if (rows > 1)
                {
                    float available = statsContainer.rect.height - grid.padding.vertical - rows * grid.cellSize.y;
                    Vector2 spacing = grid.spacing;
                    spacing.y = Mathf.Min(spacing.y, Mathf.Max(0f, available / (rows - 1)));
                    grid.spacing = spacing;
                }
            }
        }

        private GameObject CreateStatCell(string statName, string value)
        {
            if (statCellPrefab == null || statsContainer == null)
                return null;

            try
            {
                var cell = Instantiate(statCellPrefab, statsContainer);
                var text = cell.GetComponentInChildren<TextMeshProUGUI>();
                if (text != null)
                {
                    // 텍스트 영역을 셀에 맞춰 긴 번역이 옆 열이나 다음 행을 침범하지 않게 한다.
                    RectTransform textRect = text.rectTransform;
                    textRect.anchorMin = Vector2.zero;
                    textRect.anchorMax = Vector2.one;
                    textRect.offsetMin = Vector2.zero;
                    textRect.offsetMax = Vector2.zero;
                    text.fontSizeMax = text.fontSize;
                    text.fontSizeMin = Mathf.Min(14f, text.fontSizeMax);
                    text.enableAutoSizing = true;
                    text.enableWordWrapping = false;
                    text.overflowMode = TextOverflowModes.Ellipsis;
                    text.text = $"{GetLocalizedStatName(statName)}: {value}";
                }
                return cell;
            }
            catch (System.Exception e)
            {
                Debug.LogError($"스탯 셀 생성 오류: {e.Message}");
                return null;
            }
        }

        private void ClearStatsUI()
        {
            foreach (var cell in statCells)
            {
                if (cell != null)
                {
                    Destroy(cell);
                }
            }
            statCells.Clear();
        }



        private string GetLocalizedStatName(string statName)
        {
            (string korean, string english) = statName switch
            {
                "maxHealth" => ("최대 체력", "Max Health"),
                "maxMana" => ("최대 마나", "Max Mana"),
                "skillDamageMultiplier" => ("스킬 피해", "Skill Damage"),
                "skillCooldownMultiplier" => ("스킬 쿨타임", "Skill Cooldown"),
                "manaRegenPerSecond" => ("초당 마나 회복", "Mana Regen / sec"),
                "defense" => ("방어력", "Defense"),
                "moveSpeed" => ("이동 속도", "Move Speed"),
                "rangedDamage" => ("공격력", "Attack"),
                "rangedSpeed" => ("공격 속도", "Attack Speed"),
                "extraProjectiles" => ("추가 투사체 수", "Extra Projectiles"),
                "projectileSizeMultiplier" => ("효과 범위 증가", "Area of Effect"),
                "lifesteal" => ("생명력 흡수", "Lifesteal"),
                "chargeTimeReduction" => ("충전 시간 감소", "Charge Reduction"),
                "critChance" => ("치명타 확률", "Critical Chance"),
                "critDamageMultiplier" => ("치명타 피해량", "Critical Damage"),
                _ => (statName, statName)
            };

            return LocalizationText.Get(
                LocalizationTables.UI,
                $"ui.stat.{statName}",
                korean,
                english);
        }

        private void OnLocaleChanged(Locale _)
        {
            RefreshStatsUI();
        }
    }
}
