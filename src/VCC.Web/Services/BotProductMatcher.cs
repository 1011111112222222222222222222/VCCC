using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace VCC.Web.Services
{
    public static class BotProductMatcher
    {
        private static readonly HashSet<string> StopWords = new(StringComparer.OrdinalIgnoreCase)
        {
            "toi", "muon", "mua", "hoi", "gia", "tu", "van", "san", "pham",
            "co", "khong", "ban", "bao", "nhieu", "cho", "xin", "loai", "hang",
            "em", "anh", "chi", "shop", "ad", "oi", "nha", "nhe", "a", "va", "la"
        };

        public static string NormalizeText(string? input)
        {
            if (string.IsNullOrWhiteSpace(input)) return string.Empty;

            var text = input.ToLowerInvariant().Trim().Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(text.Length);

            foreach (var c in text)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                {
                    sb.Append(c);
                }
            }

            var clean = sb.ToString().Normalize(NormalizationForm.FormC).Replace('đ', 'd');
            return Regex.Replace(clean, @"[^a-z0-9\s]", " ").Trim();
        }

        public static List<string> ExtractKeywords(string? userMessage)
        {
            var normalized = NormalizeText(userMessage);
            if (string.IsNullOrWhiteSpace(normalized)) return new List<string>();

            return normalized.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                             .Where(w => !StopWords.Contains(w) && w.Length >= 2)
                             .Distinct()
                             .ToList();
        }

        public static int CalculateMatchScore(List<string> keywords, string? productName, string? description = null, string? category = null)
        {
            if (keywords == null || keywords.Count == 0) return 0;

            var normName = NormalizeText(productName);
            var normDesc = NormalizeText(description);
            var normCat = NormalizeText(category);

            int score = 0;
            foreach (var kw in keywords)
            {
                if (normName.Contains(kw)) score += 5;
                if (normCat.Contains(kw)) score += 3;
                if (normDesc.Contains(kw)) score += 1;
            }
            return score;
        }
    }
}
