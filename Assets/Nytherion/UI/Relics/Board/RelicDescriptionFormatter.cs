using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using Nytherion.Core.Enums;

namespace Nytherion.UI.RelicBoard
{
    /// <summary>
    /// 유물 툴팁 설명 문자열에 조건 태그, 불릿, 효과 단어(굵은 흰색), 긍정/페널티 수치,
    /// 레벨 성장 보조 표기를 TextMeshPro 리치텍스트로 자동 강조합니다.
    /// </summary>
    public static class RelicDescriptionFormatter
    {
        public const string BoldFontAssetName = "Galmuri11-Bold SDF";

        private const string HeaderColor = "#F5C96B";
        private const string BulletColor = "#8FA0B5";
        private const string KeywordColor = "#FFFFFF";
        private const string PositiveColor = "#7CE8A0";
        private const string NegativeColor = "#FF7A7A";
        private const string SecondaryColor = "#9AB0C7";

        private static readonly Regex ParentheticalRegex = new Regex(@"\([^()]*\)", RegexOptions.Compiled);
        private static readonly Regex SignedNumberRegex = new Regex(
            @"(?<sign>[+\-])(?<num>\d+(?:\.\d+)?)(?<unit>%(?:/초|/s)?|/초|/s|초|s|배|회|개)?",
            RegexOptions.Compiled);
        private static readonly Regex NegativeContextRegex = new Regex(
            @"(?:최대\s*체력|방어력|마나\s*회복|최대\s*마나|이동\s*속도|공격\s*속도|공격력|Max\s*Health|Max\s*HP|Defense|Mana\s*Regen|Max\s*Mana|Move\s*Speed|Attack\s*Speed|Attack)\s*$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex PositiveMinusContextRegex = new Regex(
            @"(?:쿨타임|차징\s*시간|충전\s*시간|마나\s*소모|받는\s*피해|피해\s*주기|가격|Cooldown|Charge\s*Time|Mana\s*Cost|Damage\s*Taken|Interval|Prices?)\s*$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex NegativePlusContextRegex = new Regex(
            @"(?:마나\s*소모|쿨타임|받는\s*피해|Mana\s*Cost|Cooldown|Damage\s*Taken)\s*$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private readonly struct KeywordRule
        {
            public readonly RelicKeyword Keyword;
            public readonly Regex KoreanRegex;
            public readonly Regex EnglishRegex;

            public KeywordRule(RelicKeyword keyword, string koreanPattern, string englishPattern)
            {
                Keyword = keyword;
                KoreanRegex = new Regex(koreanPattern, RegexOptions.Compiled);
                EnglishRegex = new Regex(englishPattern, RegexOptions.Compiled | RegexOptions.IgnoreCase);
            }
        }

        private readonly struct SpanReplacement
        {
            public readonly int Start;
            public readonly int Length;
            public readonly string Replacement;

            public SpanReplacement(int start, int length, string replacement)
            {
                Start = start;
                Length = length;
                Replacement = replacement;
            }
        }

        // 효과별 강조 단어 정규식 (한국어: V26/tooltip_words_kr.json 확정 규칙, 영어: 동등 규칙).
        // 매 호출마다 Regex를 생성하지 않도록 정적 컴파일 인스턴스를 재사용한다.
        private static readonly KeywordRule[] KeywordRules =
        {
            new KeywordRule(
                RelicKeyword.Attack,
                @"공격력(?!의| 감소)|모든 (?:기본 )?능력치|주는 피해",
                @"(?<!%\s)\b(?:Attack Damage(?=\s*[+\-])|All (?:Base )?Stats|Attack(?!\s+(?:Speed|damage))|Damage(?=\s*\+))\b"),
            new KeywordRule(
                RelicKeyword.AttackSpeed,
                @"공격 속도|모든 (?:기본 )?능력치",
                @"\b(?:Attack Speed|All (?:Base )?Stats)\b"),
            new KeywordRule(
                RelicKeyword.Critical,
                @"치명타(?: 확률| 피해)?|모든 (?:기본 )?능력치",
                @"\b(?:Critical Chance|Critical Damage|Crit Chance|Crit Damage|Critical Hit|All (?:Base )?Stats)\b"),
            new KeywordRule(
                RelicKeyword.Health,
                @"최대 체력(?!의)|체력(?= \+|을 회복|을 흡수)|흡혈|회복량|회복|모든 (?:기본 )?능력치",
                @"(?<!of\s)\bMax Health\b|\b(?:Max HP|Lifesteal|Healing Received|All (?:Base )?Stats|Restores?|Regenerate|Health(?=\s*[+\-]|/s)|heal(?=\s*\+))\b"),
            new KeywordRule(
                RelicKeyword.Defense,
                @"방어력|보호막|받는 피해|무적|무효화|반사|피해를 흡수|모든 (?:기본 )?능력치",
                @"\b(?:Defense|Damage Taken|Shield(?:ed)?|Invulnerability|Block(?=\s+1\s+incoming\s+hit)|Reflects?|Absorbs?(?=\s+damage)|All (?:Base )?Stats)\b"),
            new KeywordRule(
                RelicKeyword.Movement,
                @"이동 속도|대시 (?:속도|쿨타임|재사용 대기시간|거리|지속 시간)|모든 (?:기본 )?능력치",
                @"\b(?:Move Speed|Dash (?:Speed|Cooldown|Distance|Duration)|All (?:Base )?Stats)\b"),
            new KeywordRule(
                RelicKeyword.SkillGain,
                @"스킬(?=을 얻는다)",
                @"\bskill\b"),
            new KeywordRule(
                RelicKeyword.SkillPower,
                @"마탄|스킬 피해|스킬 쿨타임|스킬의 재사용 대기시간",
                @"\b(?:Magic Bolts?|Skill Damage|Skill Cooldowns?)\b"),
            new KeywordRule(
                RelicKeyword.Mana,
                @"최대 마나(?!의)|마나 회복|마나 소모(?= -)|마나(?= \+)",
                @"(?<!of\s)\b(?:Max Mana|Mana Regen|Mana Cost(?=\s*-))\b|(?<=\+\d+(?:\.\d+)?%?\s)\bMana\b|\bMana(?=\s*\+)"),
            new KeywordRule(
                RelicKeyword.Projectile,
                @"추가 투사체|투사체|복제탄|검기|도탄|관통|분열|풍석(?= 발사)",
                @"\b(?:Extra Projectiles?|Projectiles?|Clone Shot|Blade Wave|Ricochets?|Pierces?|Splits?|Windstone)\b"),
            new KeywordRule(
                RelicKeyword.Summon,
                @"소환물|소환|새싹|네펜데스|해바라기|식물",
                @"\b(?:Summons?|Spawns?|Sprouts?|Nepenthes|Sunflowers?|Plants?)\b"),
            new KeywordRule(
                RelicKeyword.Charge,
                @"차징 공격|차징 시간|풀차징",
                @"\b(?:Charged Attacks?|Charge Time|Full Charge)\b"),
            new KeywordRule(
                RelicKeyword.Range,
                @"효과 범위|범위(?= \+)",
                @"\b(?:Area of Effect|Effect Size|Range)\b"),
            new KeywordRule(
                RelicKeyword.StatusEffect,
                @"화상|중독|감전|빙결|저주|냉기 상태|독 (?:지속 시간|피해 주기)|(?:빛|어둠) 디버프",
                @"\b(?:Burns?|Burning|Poison(?:ed)?|Chilled|Cursed?|Shock|Light Debuff|Dark Debuff)\b"),
            new KeywordRule(
                RelicKeyword.Boss,
                @"보스",
                @"\bBoss(?:es)?\b"),
            new KeywordRule(
                RelicKeyword.Gold,
                @"골드|상점 상품 가격",
                @"\b(?:Gold|Shop Prices?)\b"),
        };

        public static string Format(string rawDescription)
        {
            return FormatInternal(rawDescription, false, RelicKeyword.None);
        }

        public static string Format(string rawDescription, RelicKeyword keywords)
        {
            return FormatInternal(rawDescription, false, keywords);
        }

        /// <summary>유물창 설명 패널용 포맷: 도트가 깨지는 bold/size 태그 없이 24px 통일·불릿 들여쓰기 22px 적용.</summary>
        public static string FormatForWindow(string rawDescription)
        {
            return FormatInternal(rawDescription, true, RelicKeyword.None);
        }

        /// <summary>유물창 설명 패널용 포맷: 유물이 보유한 효과 단어만 굵은 흰색 폰트 태그로 강조한다.</summary>
        public static string FormatForWindow(string rawDescription, RelicKeyword keywords)
        {
            return FormatInternal(rawDescription, true, keywords);
        }

        /// <summary>설명 원문에서 해당 유물의 keywords로 강조되는 단어 목록을 등장 순서대로 추출한다(검증용).</summary>
        public static List<string> ExtractHighlightedWords(string rawDescription, RelicKeyword keywords)
        {
            var words = new List<string>();
            if (string.IsNullOrWhiteSpace(rawDescription) || keywords == RelicKeyword.None)
            {
                return words;
            }

            if (rawDescription.IndexOf("<color", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return words;
            }

            string normalized = rawDescription.Replace("\r\n", "\n").Trim();
            string[] lines = normalized.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (string.IsNullOrEmpty(line)) continue;
                if (line.StartsWith("[") && line.EndsWith("]")) continue;

                string body = StripBulletPrefix(line, out _);
                int cursor = 0;
                foreach (Match paren in ParentheticalRegex.Matches(body))
                {
                    if (paren.Index > cursor)
                    {
                        CollectHighlightedWords(body.Substring(cursor, paren.Index - cursor), keywords, words);
                    }
                    cursor = paren.Index + paren.Length;
                }
                if (cursor < body.Length)
                {
                    CollectHighlightedWords(body.Substring(cursor), keywords, words);
                }
            }

            return words;
        }

        private static string FormatInternal(string rawDescription, bool windowMode, RelicKeyword keywords)
        {
            if (string.IsNullOrWhiteSpace(rawDescription))
            {
                return string.Empty;
            }

            // 이미 리치텍스트 태그가 직접 작성된 설명은 덮어쓰지 않습니다.
            if (rawDescription.IndexOf("<color", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return rawDescription;
            }

            string normalized = rawDescription.Replace("\r\n", "\n").Trim();
            string[] lines = normalized.Split('\n');
            StringBuilder builder = new StringBuilder(normalized.Length + 64);

            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (string.IsNullOrEmpty(line)) continue;

                bool isHeader = line.StartsWith("[") && line.EndsWith("]");
                if (builder.Length > 0)
                {
                    builder.Append('\n');
                    // 새 조건 섹션 앞에는 얇은 여백 줄을 넣어 문단을 구분합니다.
                    if (isHeader && !windowMode)
                    {
                        builder.Append("<size=35%> </size>\n");
                    }
                }

                if (isHeader)
                {
                    if (windowMode)
                    {
                        builder.Append("<font=\"").Append(BoldFontAssetName).Append("\"><color=").Append(HeaderColor).Append('>')
                               .Append(line)
                               .Append("</color></font>");
                    }
                    else
                    {
                        builder.Append("<color=").Append(HeaderColor).Append("><b>")
                               .Append(line)
                               .Append("</b></color>");
                    }
                }
                else
                {
                    builder.Append(FormatEffectLine(line, windowMode, keywords));
                }
            }

            return builder.ToString();
        }

        private static string StripBulletPrefix(string line, out bool isBullet)
        {
            if (line.StartsWith("• ") || line.StartsWith("- "))
            {
                isBullet = true;
                return line.Substring(2);
            }
            if (line.StartsWith("•"))
            {
                isBullet = true;
                return line.Substring(1).TrimStart();
            }
            isBullet = false;
            return line;
        }

        private static string FormatEffectLine(string line, bool windowMode, RelicKeyword keywords)
        {
            string body = StripBulletPrefix(line, out bool isBullet);
            string prefix = isBullet ? $"<color={BulletColor}>•</color> " : string.Empty;

            // 괄호 안 보조 표기(레벨당 성장, 상한 등)와 본문을 분리해 각각 스타일을 입힙니다.
            StringBuilder result = new StringBuilder(line.Length + 64);
            if (windowMode && isBullet)
            {
                result.Append("<margin-left=22><line-indent=-22>");
            }
            result.Append(prefix);

            int cursor = 0;
            foreach (Match paren in ParentheticalRegex.Matches(body))
            {
                if (paren.Index > cursor)
                {
                    result.Append(HighlightSegment(body.Substring(cursor, paren.Index - cursor), windowMode, keywords));
                }

                if (windowMode)
                {
                    result.Append("<color=").Append(SecondaryColor).Append('>')
                          .Append(paren.Value)
                          .Append("</color>");
                }
                else
                {
                    result.Append("<size=86%><color=").Append(SecondaryColor).Append('>')
                          .Append(paren.Value)
                          .Append("</color></size>");
                }
                cursor = paren.Index + paren.Length;
            }

            if (cursor < body.Length)
            {
                result.Append(HighlightSegment(body.Substring(cursor), windowMode, keywords));
            }

            if (windowMode && isBullet)
            {
                result.Append("</line-indent></margin>");
            }

            return result.ToString();
        }

        private static string HighlightSegment(string segment, bool windowMode, RelicKeyword keywords)
        {
            var spans = new List<SpanReplacement>();

            // 1) 부호 붙은 수치를 원문 기준으로 먼저 판정한다(강조 태그가 문맥 판정에 영향을 주지 않도록).
            MatchCollection numberMatches = SignedNumberRegex.Matches(segment);
            for (int i = 0; i < numberMatches.Count; i++)
            {
                Match match = numberMatches[i];
                string before = segment.Substring(0, match.Index);
                bool isNegativeSign = match.Groups["sign"].Value == "-";
                bool isPenalty;

                if (isNegativeSign)
                {
                    // 쿨타임/차징 시간/받는 피해 감소는 긍정, 체력/방어력/공격력 감소는 페널티입니다.
                    isPenalty = !PositiveMinusContextRegex.IsMatch(before) &&
                                (NegativeContextRegex.IsMatch(before) || true);
                    if (PositiveMinusContextRegex.IsMatch(before))
                    {
                        isPenalty = false;
                    }
                }
                else
                {
                    // 마나 소모/쿨타임/받는 피해 증가는 페널티, 그 외 증가는 긍정입니다.
                    isPenalty = NegativePlusContextRegex.IsMatch(before);
                }

                string color = isPenalty ? NegativeColor : PositiveColor;
                string replacement = windowMode
                    ? $"<color={color}>{match.Value}</color>"
                    : $"<color={color}><b>{match.Value}</b></color>";
                spans.Add(new SpanReplacement(match.Index, match.Length, replacement));
            }

            // 2) 유물이 가진 효과 키워드에 해당하는 단어만 수집해 긴 단어 우선으로 비겹침 선택한다.
            if (keywords != RelicKeyword.None)
            {
                List<(int start, int length)> keywordSpans = SelectKeywordSpans(segment, keywords, spans);
                for (int i = 0; i < keywordSpans.Count; i++)
                {
                    var (start, length) = keywordSpans[i];
                    string word = segment.Substring(start, length);
                    string replacement = windowMode
                        ? $"<font=\"{BoldFontAssetName}\"><color={KeywordColor}>{word}</color></font>"
                        : $"<color={KeywordColor}><b>{word}</b></color>";
                    spans.Add(new SpanReplacement(start, length, replacement));
                }
            }

            if (spans.Count == 0)
            {
                return segment;
            }

            spans.Sort((a, b) => a.Start.CompareTo(b.Start));
            var sb = new StringBuilder(segment.Length + spans.Count * 48);
            int pos = 0;
            for (int i = 0; i < spans.Count; i++)
            {
                SpanReplacement span = spans[i];
                if (span.Start > pos)
                {
                    sb.Append(segment, pos, span.Start - pos);
                }
                sb.Append(span.Replacement);
                pos = span.Start + span.Length;
            }
            if (pos < segment.Length)
            {
                sb.Append(segment, pos, segment.Length - pos);
            }
            return sb.ToString();
        }

        private static void CollectHighlightedWords(string segment, RelicKeyword keywords, List<string> output)
        {
            var numberSpans = new List<SpanReplacement>();
            MatchCollection numberMatches = SignedNumberRegex.Matches(segment);
            for (int i = 0; i < numberMatches.Count; i++)
            {
                Match m = numberMatches[i];
                numberSpans.Add(new SpanReplacement(m.Index, m.Length, string.Empty));
            }

            List<(int start, int length)> selected = SelectKeywordSpans(segment, keywords, numberSpans);
            selected.Sort((a, b) => a.start.CompareTo(b.start));
            for (int i = 0; i < selected.Count; i++)
            {
                output.Add(segment.Substring(selected[i].start, selected[i].length));
            }
        }

        private static List<(int start, int length)> SelectKeywordSpans(
            string segment, RelicKeyword keywords, List<SpanReplacement> reservedSpans)
        {
            var candidates = new List<(int start, int length)>();
            for (int i = 0; i < KeywordRules.Length; i++)
            {
                KeywordRule rule = KeywordRules[i];
                if ((keywords & rule.Keyword) == 0) continue;

                AddMatches(rule.KoreanRegex, segment, candidates);
                AddMatches(rule.EnglishRegex, segment, candidates);
            }

            var selected = new List<(int start, int length)>();
            if (candidates.Count == 0) return selected;

            // 더 긴 단어를 우선하고, 길이가 같으면 먼저 등장한 단어를 우선한다.
            candidates.Sort((a, b) =>
            {
                int cmp = b.length.CompareTo(a.length);
                return cmp != 0 ? cmp : a.start.CompareTo(b.start);
            });

            for (int i = 0; i < candidates.Count; i++)
            {
                var (start, length) = candidates[i];
                int end = start + length;
                if (OverlapsReserved(start, end, reservedSpans) || OverlapsSelected(start, end, selected))
                {
                    continue;
                }
                selected.Add((start, length));
            }

            return selected;
        }

        private static void AddMatches(Regex regex, string segment, List<(int start, int length)> target)
        {
            MatchCollection matches = regex.Matches(segment);
            for (int i = 0; i < matches.Count; i++)
            {
                Match m = matches[i];
                if (m.Success && m.Length > 0)
                {
                    target.Add((m.Index, m.Length));
                }
            }
        }

        private static bool OverlapsReserved(int start, int end, List<SpanReplacement> reserved)
        {
            for (int i = 0; i < reserved.Count; i++)
            {
                int rStart = reserved[i].Start;
                int rEnd = rStart + reserved[i].Length;
                if (start < rEnd && end > rStart) return true;
            }
            return false;
        }

        private static bool OverlapsSelected(int start, int end, List<(int start, int length)> selected)
        {
            for (int i = 0; i < selected.Count; i++)
            {
                int sStart = selected[i].start;
                int sEnd = sStart + selected[i].length;
                if (start < sEnd && end > sStart) return true;
            }
            return false;
        }
    }
}
