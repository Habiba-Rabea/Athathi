namespace Athathi.Models.ViewModels.Home;

// Small helpers shared by the public pages (home, catalog, product, workshops).
public static class PublicUi
{
    // Which icon goes with a category name (English or Arabic). Anything else gets the generic grid icon.
    public static string CategoryIcon(string? name)
    {
        var n = (name ?? string.Empty).ToLowerInvariant();
        if (n.Contains("living") || n.Contains("sofa") || n.Contains("lounge") || n.Contains("صالون") || n.Contains("معيشة") || n.Contains("ريسبشن")) return "sofa";
        if (n.Contains("bed") || n.Contains("نوم")) return "bed";
        if (n.Contains("dining") || n.Contains("kitchen") || n.Contains("سفرة") || n.Contains("طعام") || n.Contains("مطبخ")) return "dining";
        if (n.Contains("office") || n.Contains("desk") || n.Contains("مكتب")) return "desk";
        return "grid";
    }

    // A colour that comes from data and is written into a style attribute: accept #rgb / #rrggbb only.
    public static string? SafeHex(string? value)
    {
        if (string.IsNullOrEmpty(value) || value[0] != '#' || (value.Length != 4 && value.Length != 7)) return null;
        for (var i = 1; i < value.Length; i++)
            if (!Uri.IsHexDigit(value[i])) return null;
        return value;
    }

    // "Ahmed Hassan Ali" -> "Ahmed A." (a public page shows a first name, never the full name).
    public static string ShortName(string? fullName)
    {
        var parts = (fullName ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return parts.Length switch { 0 => string.Empty, 1 => parts[0], _ => $"{parts[0]} {parts[^1][0]}." };
    }

    // Relative upload paths become site-root URLs; absolute http(s) URLs stay as they are.
    public static string MediaUrl(string? raw, Func<string, string> content, string fallback)
    {
        if (string.IsNullOrWhiteSpace(raw)) return content(fallback);
        return raw.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? raw : content("~/" + raw.TrimStart('~', '/'));
    }
}

// _Pager: the page numbers under a list. Route holds the filters that must survive a page change.
public sealed record PagerModel(int Page, int TotalPages, string Action, string Controller, IDictionary<string, string?> Route, string PageParam = "Page");
