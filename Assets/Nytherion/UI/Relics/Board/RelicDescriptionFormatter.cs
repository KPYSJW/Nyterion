using System.Text;
using System.Text.RegularExpressions;

namespace Nytherion.UI.RelicBoard
{
    /// <summary>
    /// 유물 툴팁 설명 문자열에 조건 태그, 불릿, 긍정/페널티 수치, 레벨 성장 보조 표기를
    /// TextMeshPro 리치텍스트로 자동 강조합니다.
    /// </summary>
    public static class RelicDescriptionFormatter
    {
        private const string HeaderColor = "#F5C96B";
        private const string BulletColor = "#8FA0B5";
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

        public static string Format(string rawDescription)
        {
            return FormatInternal(rawDescription, false);
        }

        /// <summary>유물창 설명 패널용 포맷: 도트가 깨지는 bold/size 태그 없이 24px 통일·불릿 들여쓰기 22px 적용.</summary>
        public static string FormatForWindow(string rawDescription)
        {
            return FormatInternal(rawDescription, true);
        }

        private static string FormatInternal(string rawDescription, bool windowMode)
        {
            if (string.IsNullOrWhiteSpace(rawDescription))
            {
                return string.Empty;
            }

            // 이미 리치텍스트 태그가 직접 작성된 설명은 덮어쓰지 않습니다.
            if (rawDescription.IndexOf("<color", System.StringComparison.OrdinalIgnoreCase) >= 0)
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
                        builder.Append("<color=").Append(HeaderColor).Append('>')
                               .Append(line)
                               .Append("</color>");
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
                    builder.Append(FormatEffectLine(line, windowMode));
                }
            }

            return builder.ToString();
        }

        private static string FormatEffectLine(string line, bool windowMode)
        {
            string prefix = string.Empty;
            string body = line;
            bool isBullet = false;

            if (body.StartsWith("• ") || body.StartsWith("- "))
            {
                prefix = $"<color={BulletColor}>•</color> ";
                body = body.Substring(2);
                isBullet = true;
            }
            else if (body.StartsWith("•"))
            {
                prefix = $"<color={BulletColor}>•</color> ";
                body = body.Substring(1).TrimStart();
                isBullet = true;
            }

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
                    result.Append(HighlightNumbers(body.Substring(cursor, paren.Index - cursor), windowMode));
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
                result.Append(HighlightNumbers(body.Substring(cursor), windowMode));
            }

            if (windowMode && isBullet)
            {
                result.Append("</line-indent></margin>");
            }

            return result.ToString();
        }

        private static string HighlightNumbers(string segment, bool windowMode)
        {
            return SignedNumberRegex.Replace(segment, match =>
            {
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
                return windowMode
                    ? $"<color={color}>{match.Value}</color>"
                    : $"<color={color}><b>{match.Value}</b></color>";
            });
        }
    }
}
