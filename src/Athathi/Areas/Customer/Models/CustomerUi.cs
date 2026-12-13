namespace Athathi.Areas.Customer.Models;

// Small view models for the shared partials in Views/Shared.

// _Notice: the shipping / return reminder card.
public sealed record NoticeModel(string Title, string Text, string Icon = "truck", bool ShowActions = false);

// _EmptyState: the "nothing here yet" card with an optional button.
// Area: "Customer" for pages of this area, "" for public pages such as the catalog.
public sealed record EmptyStateModel(string Message, string? ActionText = null, string? Action = null,
    string? Controller = null, string Area = "Customer");

public static class CustomerHtml
{
    // A colour that comes from data and is written into a style attribute: accept #rgb / #rrggbb only.
    public static string? SafeHex(string? value)
    {
        if (string.IsNullOrEmpty(value) || value[0] != '#' || (value.Length != 4 && value.Length != 7)) return null;
        for (var i = 1; i < value.Length; i++)
            if (!Uri.IsHexDigit(value[i])) return null;
        return value;
    }
}
