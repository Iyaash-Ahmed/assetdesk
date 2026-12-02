using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Reflection;
using System.Text;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace AssetDesk.Web.Infrastructure;

public static class EnumExtensions
{
    public static string DisplayName(this Enum value)
    {
        var member = value.GetType().GetMember(value.ToString()).FirstOrDefault();
        return member?.GetCustomAttribute<DisplayAttribute>()?.GetName() ?? value.ToString();
    }

    public static IEnumerable<SelectListItem> ToSelectList<TEnum>(TEnum? selected = null) where TEnum : struct, Enum =>
        Enum.GetValues<TEnum>().Select(v => new SelectListItem(v.DisplayName(), v.ToString(), selected.HasValue && selected.Value.Equals(v)));
}

/// <summary>A page of results plus the information needed to render pager links.</summary>
public class PagedList<T>
{
    public IReadOnlyList<T> Items { get; }
    public int PageNumber { get; }
    public int PageSize { get; }
    public int TotalCount { get; }
    public int TotalPages => (int)Math.Ceiling(TotalCount / (double)PageSize);
    public bool HasPrevious => PageNumber > 1;
    public bool HasNext => PageNumber < TotalPages;
    public int FirstItem => TotalCount == 0 ? 0 : (PageNumber - 1) * PageSize + 1;
    public int LastItem => Math.Min(PageNumber * PageSize, TotalCount);

    public PagedList(IReadOnlyList<T> items, int total, int page, int size)
    {
        Items = items; TotalCount = total; PageNumber = page; PageSize = size;
    }

    public static async Task<PagedList<T>> CreateAsync(IQueryable<T> source, int page, int size)
    {
        page = Math.Max(1, page);
        var total = await source.CountAsync();
        var maxPage = Math.Max(1, (int)Math.Ceiling(total / (double)size));
        page = Math.Min(page, maxPage);
        var items = await source.Skip((page - 1) * size).Take(size).ToListAsync();
        return new PagedList<T>(items, total, page, size);
    }
}

/// <summary>Minimal RFC 4180 CSV writer (UTF-8 with BOM so Excel opens it correctly).</summary>
public static class Csv
{
    public static byte[] Build(IEnumerable<string> headers, IEnumerable<IEnumerable<object?>> rows)
    {
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(",", headers.Select(Escape)));
        foreach (var row in rows)
            sb.AppendLine(string.Join(",", row.Select(v => Escape(Format(v)))));
        return Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
    }

    private static string Format(object? v) => v switch
    {
        null => string.Empty,
        DateTime d => d.TimeOfDay == TimeSpan.Zero ? d.ToString("yyyy-MM-dd") : d.ToString("yyyy-MM-dd HH:mm"),
        decimal m => m.ToString("0.00", CultureInfo.InvariantCulture),
        Enum e => e.DisplayName(),
        _ => Convert.ToString(v, CultureInfo.InvariantCulture) ?? string.Empty,
    };

    private static string Escape(string s)
    {
        // Neutralise spreadsheet formula injection.
        if (s.Length > 0 && "=+-@".Contains(s[0])) s = "'" + s;
        return s.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
    }
}

public static class Format
{
    public static string Money(decimal? value) =>
        value.HasValue ? "MVR " + value.Value.ToString("N2", CultureInfo.InvariantCulture) : "-";

    public static string Date(DateTime? value) => value?.ToString("dd MMM yyyy", CultureInfo.InvariantCulture) ?? "-";

    public static string DateTime(DateTime? utc) =>
        utc?.ToLocalTime().ToString("dd MMM yyyy, HH:mm", CultureInfo.InvariantCulture) ?? "-";

    public static string Ago(DateTime utc)
    {
        var span = System.DateTime.UtcNow - utc;
        if (span.TotalMinutes < 1) return "just now";
        if (span.TotalHours < 1) return $"{(int)span.TotalMinutes} min ago";
        if (span.TotalDays < 1) return $"{(int)span.TotalHours} h ago";
        if (span.TotalDays < 30) return $"{(int)span.TotalDays} d ago";
        return Date(utc.ToLocalTime());
    }
}
