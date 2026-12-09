using System.Globalization;
using System.Text.RegularExpressions;
using VectorLLM.Models;

namespace VectorLLM.Services;

/// <summary>
/// Parses both explicit inline filter tokens (e.g. rating:PG-13 max:120m genre:Sci-Fi price<=2.99)
/// and natural-language hints (e.g. "under 90 minutes", "less than 2 hours", "family friendly").
/// </summary>
public static partial class QueryFilterParser
{
    public static ParsedQuery Parse(string rawQuery, SearchFilter baseFilter)
    {
        var filter = baseFilter.Clone();
        var hints = new List<string>();
        string remaining = rawQuery.Trim();

        // 1. Explicit inline tokens: key:value or price<=N
        remaining = InlineTokenRegex().Replace(remaining, match =>
        {
            string key = match.Groups["key"].Value.ToLowerInvariant();
            string val = match.Groups["val"].Value.Trim();

            switch (key)
            {
                case "rating":
                case "rated":
                    filter.Rating = NormalizeRating(val);
                    hints.Add($"Rating = {filter.Rating}");
                    return "";

                case "genre":
                case "cat":
                case "category":
                    filter.Genre = val;
                    hints.Add($"Genre ~ {val}");
                    return "";

                case "max":
                case "maxlen":
                case "maxlength":
                    if (TryParseMinutes(val, out int maxM))
                    {
                        filter.MaxLength = maxM;
                        hints.Add($"Runtime <= {maxM}m");
                    }
                    return "";

                case "min":
                case "minlen":
                case "minlength":
                    if (TryParseMinutes(val, out int minM))
                    {
                        filter.MinLength = minM;
                        hints.Add($"Runtime >= {minM}m");
                    }
                    return "";

                case "year":
                    filter.ReleaseYear = val;
                    hints.Add($"Year = {val}");
                    return "";

                case "top":
                case "limit":
                    if (int.TryParse(val, out int k))
                    {
                        filter.TopK = Math.Clamp(k, 1, 25);
                        hints.Add($"Top {filter.TopK}");
                    }
                    return "";

                case "mode":
                    if (Enum.TryParse<SearchMode>(val, ignoreCase: true, out var mode))
                    {
                        filter.Mode = mode;
                        hints.Add($"Mode = {mode}");
                    }
                    return "";

                case "mmr":
                case "diverse":
                    filter.UseMmrDiversity = val is "on" or "true" or "1" or "yes";
                    hints.Add($"MMR = {(filter.UseMmrDiversity ? "On" : "Off")}");
                    return "";
            }

            return match.Value;
        });

        // 2. Price inline token: price<=2.99 or price:2.99
        remaining = PriceTokenRegex().Replace(remaining, match =>
        {
            if (decimal.TryParse(match.Groups["val"].Value, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal price))
            {
                filter.MaxRentalRate = price;
                hints.Add($"Price <= ${price:F2}");
                return "";
            }
            return match.Value;
        });

        // 3. Natural-language runtime hints: "under 90 minutes", "less than 2 hours", "over 110 min"
        remaining = NaturalMaxMinutesRegex().Replace(remaining, match =>
        {
            if (int.TryParse(match.Groups["num"].Value, out int num))
            {
                string unit = match.Groups["unit"].Value.ToLowerInvariant();
                int mins = unit.StartsWith('h') ? num * 60 : num;
                filter.MaxLength = mins;
                hints.Add($"Runtime <= {mins}m");
                return "";
            }
            return match.Value;
        });

        remaining = NaturalMinMinutesRegex().Replace(remaining, match =>
        {
            if (int.TryParse(match.Groups["num"].Value, out int num))
            {
                string unit = match.Groups["unit"].Value.ToLowerInvariant();
                int mins = unit.StartsWith('h') ? num * 60 : num;
                filter.MinLength = mins;
                hints.Add($"Runtime >= {mins}m");
                return "";
            }
            return match.Value;
        });

        // 4. Natural-language price hints: "under $3", "cheap"
        remaining = NaturalPriceRegex().Replace(remaining, match =>
        {
            if (decimal.TryParse(match.Groups["num"].Value, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal price))
            {
                filter.MaxRentalRate = price;
                hints.Add($"Price <= ${price:F2}");
                return "";
            }
            return match.Value;
        });

        // 5. Natural-language rating mention: "rated PG-13" or standalone "PG-13" / "NC-17"
        remaining = NaturalRatingRegex().Replace(remaining, match =>
        {
            string r = NormalizeRating(match.Groups["rating"].Value);
            filter.Rating = r;
            hints.Add($"Rating = {r}");
            return "";
        });

        string clean = MultiSpaceRegex().Replace(remaining, " ").Trim();
        if (string.IsNullOrWhiteSpace(clean))
        {
            clean = rawQuery.Trim();
        }

        return new ParsedQuery
        {
            OriginalQuery = rawQuery,
            CleanSemanticQuery = clean,
            EffectiveFilter = filter,
            ExtractedHints = hints
        };
    }

    private static string NormalizeRating(string value)
    {
        string upper = value.Trim().ToUpperInvariant();
        return upper switch
        {
            "PG13" => "PG-13",
            "NC17" => "NC-17",
            _ => upper
        };
    }

    private static bool TryParseMinutes(string value, out int minutes)
    {
        value = value.Trim().ToLowerInvariant();
        if (value.EndsWith("h") && decimal.TryParse(value[..^1], NumberStyles.Number, CultureInfo.InvariantCulture, out decimal hours))
        {
            minutes = (int)Math.Round(hours * 60);
            return minutes > 0;
        }
        value = value.TrimEnd('m', 'i', 'n', 's');
        return int.TryParse(value, out minutes) && minutes > 0;
    }

    [GeneratedRegex(@"\b(?<key>rating|rated|genre|cat|category|max|maxlen|maxlength|min|minlen|minlength|year|top|limit|mode|mmr|diverse):(?<val>[^\s]+)", RegexOptions.IgnoreCase)]
    private static partial Regex InlineTokenRegex();

    [GeneratedRegex(@"\bprice(?:<=|:|\s*<\s*)\$?(?<val>\d+(?:\.\d{1,2})?)", RegexOptions.IgnoreCase)]
    private static partial Regex PriceTokenRegex();

    [GeneratedRegex(@"\b(?:under|below|less than|shorter than|max)\s+(?<num>\d+)\s*(?<unit>m|min|mins|minutes|h|hr|hrs|hours?)\b", RegexOptions.IgnoreCase)]
    private static partial Regex NaturalMaxMinutesRegex();

    [GeneratedRegex(@"\b(?:over|above|more than|longer than|at least)\s+(?<num>\d+)\s*(?<unit>m|min|mins|minutes|h|hr|hrs|hours?)\b", RegexOptions.IgnoreCase)]
    private static partial Regex NaturalMinMinutesRegex();

    [GeneratedRegex(@"\b(?:under|below|less than)\s*\$(?<num>\d+(?:\.\d{1,2})?)", RegexOptions.IgnoreCase)]
    private static partial Regex NaturalPriceRegex();

    [GeneratedRegex(@"\b(?:rated\s+(?<rating>PG-13|NC-17|PG13|NC17|PG|G|R)|(?<rating>PG-13|NC-17))\b", RegexOptions.IgnoreCase)]
    private static partial Regex NaturalRatingRegex();

    [GeneratedRegex(@"\s{2,}")]
    private static partial Regex MultiSpaceRegex();
}
