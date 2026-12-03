using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace VoltechStore.Application.Services.Catalog;

internal static class CatalogSlug
{
    public static string FromName(string name, string fallback)
    {
        var normalized = name.ToLowerInvariant().Replace('đ', 'd').Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(normalized.Length);
        foreach (var ch in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
                builder.Append(ch);
        }

        var slug = Regex.Replace(builder.ToString(), "[^a-z0-9]+", "-").Trim('-');
        return slug.Length == 0 ? fallback : slug;
    }
}
