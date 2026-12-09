using System.Text.Json;
using System.Text.RegularExpressions;

namespace Synesthesia_Audio.Core;

public sealed record BoothWorkData(
    string ItemId,
    string Title,
    string ShopName,
    string Genre,
    string AgeRating,
    string CoverUrl,
    string SourceUrl)
{
    public bool TitleFound => !string.IsNullOrWhiteSpace(Title);
}

/// <summary>
/// Pure parser for Booth.pm item identifiers and public JSON product responses (<c>https://booth.pm/en/items/{id}.json</c>).
/// </summary>
public static partial class BoothParser
{
    [GeneratedRegex(@"(?:booth\.pm/(?:[a-z]{2}/)?items/|(?<![a-z0-9])booth[\s_\-]?#?)(\d{5,9})(?!\d)",
        RegexOptions.IgnoreCase, matchTimeoutMilliseconds: 200)]
    private static partial Regex BoothIdRegex();

    public static string? ExtractItemId(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return null;
        var match = BoothIdRegex().Match(input);
        return match.Success ? match.Groups[1].Value : null;
    }

    public static string ToProductId(string itemId) => $"BOOTH{itemId}";

    public static BoothWorkData ParseItemJson(string json, string itemId)
    {
        if (string.IsNullOrWhiteSpace(json))
            return new BoothWorkData(itemId, "", "", "", AgeRatings.Unknown, "", "");

        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return new BoothWorkData(itemId, "", "", "", AgeRatings.Unknown, "", "");

            var title = root.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String
                ? n.GetString()?.Trim() ?? ""
                : "";

            var shop = root.TryGetProperty("shop", out var s) && s.ValueKind == JsonValueKind.Object &&
                       s.TryGetProperty("name", out var sn) && sn.ValueKind == JsonValueKind.String
                ? sn.GetString()?.Trim() ?? ""
                : "";

            var url = root.TryGetProperty("url", out var u) && u.ValueKind == JsonValueKind.String
                ? u.GetString()?.Trim() ?? ""
                : "";
            if (string.IsNullOrEmpty(url))
                url = $"https://booth.pm/en/items/{itemId}";

            var ageRating = AgeRatings.Unknown;
            if (root.TryGetProperty("is_adult", out var adult) && adult.ValueKind is JsonValueKind.True or JsonValueKind.False)
                ageRating = adult.GetBoolean() ? AgeRatings.Nsfw : AgeRatings.Sfw;

            var tags = new List<string>();
            if (root.TryGetProperty("tags", out var tagsEl) && tagsEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in tagsEl.EnumerateArray())
                {
                    if (item.ValueKind == JsonValueKind.Object &&
                        item.TryGetProperty("name", out var tn) &&
                        tn.ValueKind == JsonValueKind.String)
                    {
                        var name = tn.GetString()?.Trim();
                        if (!string.IsNullOrEmpty(name)) tags.Add(name);
                    }
                }
            }

            var coverUrl = "";
            if (root.TryGetProperty("images", out var imgs) && imgs.ValueKind == JsonValueKind.Array)
            {
                foreach (var img in imgs.EnumerateArray())
                {
                    if (img.ValueKind != JsonValueKind.Object) continue;
                    var candidate = (img.TryGetProperty("original", out var orig) && orig.ValueKind == JsonValueKind.String ? orig.GetString() : null)
                                 ?? (img.TryGetProperty("resized", out var res) && res.ValueKind == JsonValueKind.String ? res.GetString() : null);
                    if (!string.IsNullOrWhiteSpace(candidate))
                    {
                        coverUrl = candidate.Trim();
                        break;
                    }
                }
            }

            return new BoothWorkData(itemId, title, shop, string.Join(", ", tags.Distinct(StringComparer.OrdinalIgnoreCase)), ageRating, coverUrl, url);
        }
        catch (JsonException)
        {
            return new BoothWorkData(itemId, "", "", "", AgeRatings.Unknown, "", "");
        }
    }
}
