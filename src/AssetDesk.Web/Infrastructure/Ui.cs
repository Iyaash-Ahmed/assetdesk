using AssetDesk.Web.Models;
using Microsoft.AspNetCore.Html;

namespace AssetDesk.Web.Infrastructure;

/// <summary>Small helpers that keep badge colours consistent across views.</summary>
public static class Ui
{
    public static IHtmlContent Badge(AssetStatus s) => Pill(s.DisplayName(), s switch
    {
        AssetStatus.InStock => "pill-info",
        AssetStatus.Assigned => "pill-success",
        AssetStatus.Deployed => "pill-teal",
        AssetStatus.InRepair => "pill-warning",
        _ => "pill-muted",
    });

    public static IHtmlContent Badge(TicketStatus s) => Pill(s.DisplayName(), s switch
    {
        TicketStatus.Open => "pill-info",
        TicketStatus.InProgress => "pill-primary",
        TicketStatus.OnHold => "pill-warning",
        TicketStatus.Resolved => "pill-success",
        _ => "pill-muted",
    });

    public static IHtmlContent Badge(TicketPriority p) => Pill(p.DisplayName(), p switch
    {
        TicketPriority.Critical => "pill-danger",
        TicketPriority.High => "pill-orange",
        TicketPriority.Medium => "pill-neutral",
        _ => "pill-muted",
    }, dot: true);

    public static IHtmlContent Warranty(DateTime? expiry, DateTime today)
    {
        if (!expiry.HasValue) return new HtmlString("<span class=\"text-muted\">-</span>");
        var days = (expiry.Value.Date - today.Date).Days;
        var text = Format.Date(expiry);
        if (days < 0) return new HtmlString($"<span class=\"text-muted\">{text}</span> <span class=\"pill pill-muted\">Expired</span>");
        if (days <= 60) return new HtmlString($"{text} <span class=\"pill pill-warning\">{days} d left</span>");
        return new HtmlString(text);
    }

    private static IHtmlContent Pill(string text, string css, bool dot = false) =>
        new HtmlString(dot
            ? $"<span class=\"pill {css}\"><span class=\"pill-dot\"></span>{System.Net.WebUtility.HtmlEncode(text)}</span>"
            : $"<span class=\"pill {css}\">{System.Net.WebUtility.HtmlEncode(text)}</span>");

    public static string Initials(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "?";
        var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length == 1 ? parts[0][..1].ToUpperInvariant() : (parts[0][..1] + parts[^1][..1]).ToUpperInvariant();
    }
}
