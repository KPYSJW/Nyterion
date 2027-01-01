using System.Collections.Generic;
using UnityEngine;
using Nytherion.Core.Enums;
using Nytherion.GamePlay.Relics;
using Nytherion.Core.Data;
using Nytherion.Gameplay.Relics.Modules;
using Nytherion.Core.Utils;

namespace Nytherion.Data.ScriptableObjects.Relics
{
    [System.Serializable]
    public struct MagicBoltBonus
    {
        [Min(0)] public int pierces;
        [Min(0)] public int bounces;
        [Range(0f, 1f)] public float bounceDamageLoss;
        public bool homing;
        [Min(0)] public int manaDiscount;
        [Min(0)] public int manaPerHit;
        [Min(0)] public int manaPerCastCap;
        public bool doubleCast;
        [Range(0f, 2f)] public float doubleCastManaRatio;
        [Range(0f, 1f)] public float doubleCastManaRatioReductionPerLevel;
        [Range(0f, 1f)] public float doubleCastMinManaRatio;
        [Min(0f)] public float doubleCastDelay;

        public float GetEffectiveDoubleCastManaRatio(int relicLevel)
        {
            int levelSteps = Mathf.Max(0, relicLevel - 1);
            float reduced = doubleCastManaRatio - doubleCastManaRatioReductionPerLevel * levelSteps;
            return Mathf.Max(doubleCastMinManaRatio, reduced);
        }

        public void Include(MagicBoltBonus other, int otherLevel = 1)
        {
            pierces = Mathf.Max(pierces, other.pierces);
            if (other.bounces > bounces)
            {
                bounces = other.bounces;
                bounceDamageLoss = other.bounceDamageLoss;
            }
            homing |= other.homing;
            manaDiscount = Mathf.Max(manaDiscount, other.manaDiscount);
            manaPerHit = Mathf.Max(manaPerHit, other.manaPerHit);
            manaPerCastCap = Mathf.Max(manaPerCastCap, other.manaPerCastCap);

            if (other.doubleCast)
            {
                float otherRatio = other.GetEffectiveDoubleCastManaRatio(otherLevel);
                if (!doubleCast)
                {
                    doubleCast = true;
                    doubleCastManaRatio = otherRatio;
                    doubleCastMinManaRatio = other.doubleCastMinManaRatio;
                    doubleCastDelay = other.doubleCastDelay;
                }
                else
                {
                    doubleCastManaRatio = Mathf.Min(doubleCastManaRatio, otherRatio);
                    doubleCastMinManaRatio = Mathf.Min(doubleCastMinManaRatio, other.doubleCastMinManaRatio);
                    doubleCastDelay = other.doubleCastDelay > 0f && doubleCastDelay > 0f
                        ? Mathf.Min(doubleCastDelay, other.doubleCastDelay)
                        : Mathf.Max(doubleCastDelay, other.doubleCastDelay);
                }
            }
        }
    }

    [System.Serializable]
    public class InfluenceZone
    {
        [Tooltip("유물 위치(0,0)로부터의 상대 위치입니다. 모든 영향 칸과 유물을 포함하는 영역은 최대 5×5입니다.")]
        public Vector2Int offset;
        [Tooltip("해당 위치에 부여할 효과 종류 (레벨 업/다운)")]
        public InfluenceType type;

        [Range(1, 3)]
        [Tooltip("레벨 업/다운 변동량입니다. 레벨 영향이 아닌 특수 칸에서는 사용하지 않습니다.")]
        public int levelAmount = 1;

        public int GetLevelAmount()
        {
            return Mathf.Clamp(levelAmount <= 0 ? 1 : levelAmount, 1, 3);
        }
    }

    /// <summary>
    /// 유물 등급별 영향 범위를 한 곳에서 관리합니다.
    /// 일반 유물은 최대 다섯 칸 안에서 레벨 업/다운을 함께 사용하고,
    /// 침묵 또는 고유 설정을 가진 특수 유물은 고유 영향권을 유지합니다.
    /// </summary>
    public static class RelicInfluencePolicy
    {
        private static readonly InfluenceZone[] CommonZones =
        {
            CreateZone(1, 0, InfluenceType.LevelUp, 1),
            CreateZone(0, 1, InfluenceType.LevelDown, 1),
            CreateZone(-1, 0, InfluenceType.LevelDown, 1),
            CreateZone(0, -1, InfluenceType.LevelDown, 1)
        };

        private static readonly InfluenceZone[] UncommonZones =
        {
            CreateZone(1, 0, InfluenceType.LevelUp, 1),
            CreateZone(0, 1, InfluenceType.LevelDown, 1),
            CreateZone(-1, 0, InfluenceType.LevelDown, 1)
        };

        private static readonly InfluenceZone[] RareZones =
        {
            CreateZone(0, 1, InfluenceType.LevelUp, 1),
            CreateZone(1, 0, InfluenceType.LevelUp, 1),
            CreateZone(0, -1, InfluenceType.LevelDown, 1),
            CreateZone(-1, 0, InfluenceType.LevelDown, 1)
        };

        private static readonly InfluenceZone[] EpicZones =
        {
            CreateZone(0, 1, InfluenceType.LevelUp, 2),
            CreateZone(1, 0, InfluenceType.LevelUp, 1),
            CreateZone(0, -1, InfluenceType.LevelUp, 1),
            CreateZone(-1, 0, InfluenceType.LevelDown, 1),
            CreateZone(-1, -1, InfluenceType.LevelDown, 1)
        };

        private static readonly InfluenceZone[] LegendaryZones =
        {
            CreateZone(0, 1, InfluenceType.LevelUp, 3),
            CreateZone(1, 0, InfluenceType.LevelUp, 2),
            CreateZone(0, -1, InfluenceType.LevelUp, 1),
            CreateZone(-1, 0, InfluenceType.LevelDown, 1)
        };

        public static IReadOnlyList<InfluenceZone> GetDefaultZones(Rarity rarity)
        {
            switch (rarity)
            {
                case Rarity.Common:
                    return CommonZones;
                case Rarity.Uncommon:
                    return UncommonZones;
                case Rarity.Rare:
                    return RareZones;
                case Rarity.Epic:
                    return EpicZones;
                case Rarity.Legendary:
                    return LegendaryZones;
                default:
                    return CommonZones;
            }
        }

        public static bool IsSpecialRelic(RelicData relic)
        {
            if (relic == null) return false;
            if (relic.preserveCustomInfluenceZones) return true;
            if (relic.influenceZones == null) return false;

            foreach (InfluenceZone zone in relic.influenceZones)
            {
                if (zone != null && zone.type == InfluenceType.Silence)
                {
                    return true;
                }
            }

            return false;
        }

        public static bool ContainsOffset(RelicData relic, Rarity rarity, Vector2Int offset)
        {
            if (IsSpecialRelic(relic))
            {
                return offset != Vector2Int.zero &&
                       offset.x >= -4 && offset.x <= 4 &&
                       offset.y >= -4 && offset.y <= 4;
            }

            foreach (InfluenceZone zone in GetDefaultZones(rarity))
            {
                if (zone.offset == offset) return true;
            }

            return false;
        }

        /// <summary>
        /// 데이터를 변경하지 않고 영향 칸의 중복과 전체 범위를 검사합니다.
        /// None은 실제 효과가 없으므로 범위 계산에서 제외합니다.
        /// </summary>
        public static bool TryValidateInfluenceZones(IReadOnlyList<InfluenceZone> zones, out string error)
        {
            error = null;
            if (zones == null) return true;

            var offsets = new HashSet<Vector2Int>();
            long minX = 0, maxX = 0, minY = 0, maxY = 0;
            for (int i = 0; i < zones.Count; i++)
            {
                InfluenceZone zone = zones[i];
                if (zone == null)
                {
                    error = $"영향 칸 {i + 1}이 비어 있습니다.";
                    return false;
                }

                if (zone.type == InfluenceType.None) continue;
                if (zone.offset == Vector2Int.zero)
                {
                    error = $"영향 칸 {i + 1}은 유물 위치 (0, 0)에 설정할 수 없습니다.";
                    return false;
                }

                if (!offsets.Add(zone.offset))
                {
                    error = $"영향 칸 {i + 1}의 위치 {zone.offset}가 중복되었습니다.";
                    return false;
                }

                minX = System.Math.Min(minX, zone.offset.x);
                maxX = System.Math.Max(maxX, zone.offset.x);
                minY = System.Math.Min(minY, zone.offset.y);
                maxY = System.Math.Max(maxY, zone.offset.y);
                if (maxX - minX > 4 || maxY - minY > 4)
                {
                    error = "유물과 영향 칸을 포함한 영역은 최대 5×5여야 합니다.";
                    return false;
                }
            }

            return true;
        }

        public static bool Normalize(RelicData relic)
        {
            if (relic == null) return false;

            if (relic.influenceZones == null)
            {
                relic.influenceZones = new List<InfluenceZone>();
            }

            // 기존 데이터의 연결 칸을 제거하면서 다른 고유 영향권은 유지한다.
            bool removedLegacyLinks = relic.influenceZones.RemoveAll(
                zone => zone != null && zone.type == InfluenceType.SynergyLink) > 0;
            if (removedLegacyLinks) relic.preserveCustomInfluenceZones = true;

            if (IsSpecialRelic(relic))
            {
                bool changedSpecialAmount = removedLegacyLinks;
                foreach (InfluenceZone zone in relic.influenceZones)
                {
                    if (zone == null ||
                        (zone.type != InfluenceType.LevelUp && zone.type != InfluenceType.LevelDown))
                    {
                        continue;
                    }

                    int normalizedAmount = zone.GetLevelAmount();
                    if (zone.levelAmount != normalizedAmount)
                    {
                        zone.levelAmount = normalizedAmount;
                        changedSpecialAmount = true;
                    }
                }

                return changedSpecialAmount;
            }

            IReadOnlyList<InfluenceZone> defaultZones = GetDefaultZones(relic.rarity);
            bool isAlreadyNormalized = relic.influenceZones.Count == defaultZones.Count;
            for (int i = 0; isAlreadyNormalized && i < defaultZones.Count; i++)
            {
                InfluenceZone currentZone = relic.influenceZones[i];
                InfluenceZone normalizedZone = defaultZones[i];
                isAlreadyNormalized = currentZone != null &&
                                      currentZone.offset == normalizedZone.offset &&
                                      currentZone.type == normalizedZone.type &&
                                      currentZone.GetLevelAmount() == normalizedZone.levelAmount;
            }

            if (isAlreadyNormalized) return false;

            relic.influenceZones = new List<InfluenceZone>(defaultZones.Count);
            foreach (InfluenceZone zone in defaultZones)
            {
                relic.influenceZones.Add(CreateZone(
                    zone.offset.x,
                    zone.offset.y,
                    zone.type,
                    zone.levelAmount));
            }

            return true;
        }

        private static InfluenceZone CreateZone(int x, int y, InfluenceType type, int levelAmount)
        {
            return new InfluenceZone
            {
                offset = new Vector2Int(x, y),
                type = type,
                levelAmount = levelAmount
            };
        }
    }

    [CreateAssetMenu(fileName = "NewRelicData", menuName = "Data/Relic")]
    public class RelicData : ScriptableObject
    {
        [Header("기본정보")]
        public string relicName; // 저장과 참조에 사용하는 고유 ID
        public string koreanName;    // 한국어 이름 
        [Tooltip("영어 표시 이름입니다. 비어 있으면 기존 유물 ID를 표시합니다.")]
        public string englishName;
        [TextArea] public string description_KR;
        [TextArea] public string description_EN;

        public string EnglishName => string.IsNullOrWhiteSpace(englishName) ? relicName : englishName;

        public string DisplayName => LocalizationText.Get(
            LocalizationTables.Relics,
            LocalizationKeys.RelicName(relicName),
            koreanName,
            EnglishName);
        public string Description => LocalizationText.Get(
            LocalizationTables.Relics,
            LocalizationKeys.RelicDescription(relicName),
            description_KR,
            description_EN);

        public Sprite Image;
        public Rarity rarity;

        [Header("레벨 정보")]
        public int level = 1;
        [Tooltip("활성화하면 가챠, 보관함 로드 및 테스트용 전체 지급 대상에서 제외됩니다.")]
        public bool isDisabled = false;
        [Tooltip("기존 세이브의 보유분만 복원하고 신규 획득 대상에서 제외합니다.")]
        public bool saveOnly;
        public bool IsRuntimeAvailable => !isDisabled && !saveOnly;

        [Header("복합 효과 및 조건 모듈")]
        public List<RelicEffectModule> effectModules = new List<RelicEffectModule>();

        [Header("전투 보정")]
        [Tooltip("활성화 중인 동안 모든 원거리 투사체에 유도 기능을 부여합니다.")]
        public bool grantsProjectileHoming;

        [Tooltip("활성화 중인 동안 원거리 투사체가 적을 관통합니다.")]
        public bool grantsProjectilePiercing;

        [Header("마탄 전용 보정")]
        public MagicBoltBonus magicBolt;

        [Header("각인 모양 (1x1 고정)")]
        public List<Vector2Int> shape = new List<Vector2Int> { Vector2Int.zero };

        [Header("영향 범위 설정")]
        [Tooltip("활성화하면 등급 기본값 대신 직접 설정한 영향 칸을 유지합니다. 끄면 등급 기본값으로 바뀝니다. 침묵 유물은 항상 고유 영향권을 유지합니다.")]
        public bool preserveCustomInfluenceZones;

        [Tooltip("유물 위치를 포함한 최대 5×5 영역 안에서 영향 칸을 설정합니다. 직접 설정을 끄면 등급 기본값을 사용합니다.")]
        public List<InfluenceZone> influenceZones = new List<InfluenceZone>();

        [Header("시너지 설정")]
        [Tooltip("같은 계열의 시너지 부품임을 식별하는 ID (비어있으면 시너지 없음)")]
        public string synergySeriesId;

        [Tooltip("같은 계열 유물들이 공유하는 세트 보너스 데이터")]
        public RelicSetBonusData synergySetBonusData;

        [Header("해금 설정")]
        [Tooltip("이 유물을 해금하기 위해 필요한 마일스톤 ID (비어있으면 기본 해금)")]
        public string unlockMilestoneID;

        [Header("효과 분류")]
        [Tooltip("유물 보관함 효과 필터에 사용하는 분류 플래그입니다.")]
        public RelicKeyword keywords;

        private void OnValidate()
        {
            if (shape == null)
            {
                shape = new List<Vector2Int>();
            }

            if (shape.Count != 1 || shape[0] != Vector2Int.zero)
            {
                shape.Clear();
                shape.Add(Vector2Int.zero);
            }

            RelicInfluencePolicy.Normalize(this);
            if (!RelicInfluencePolicy.TryValidateInfluenceZones(influenceZones, out string error))
            {
                Debug.LogWarning($"유물 '{name}'의 영향 범위 설정 오류: {error}", this);
            }
        }
    }
}
