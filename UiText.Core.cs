using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Resources;
using System.Text.RegularExpressions;

namespace CopilotPulse;

internal static partial class UiText
{
    private static readonly CultureInfo EnglishCulture = CultureInfo.GetCultureInfo("en");
    private static readonly ResourceManager ResourceCatalog = new("CopilotPulse.Resources.UiStrings", typeof(UiText).Assembly);

    private static readonly Lazy<(Dictionary<string, string> Words, Regex? Pattern)> Catalog = new(() =>
    {
        var words = new Dictionary<string, string>(StringComparer.Ordinal);
        ResourceSet? zhSet = ResourceCatalog.GetResourceSet(CultureInfo.InvariantCulture, true, false);
        ResourceSet? enSet = ResourceCatalog.GetResourceSet(EnglishCulture, true, false);
        if (zhSet != null && enSet != null)
        {
            foreach (DictionaryEntry entry in zhSet)
            {
                if (entry.Key is string key && entry.Value is string zh && !string.IsNullOrEmpty(zh))
                {
                    if (enSet.GetString(key) is string en && !string.IsNullOrEmpty(en))
                    {
                        words[zh] = en;
                    }
                }
            }
        }

        if (words.Count == 0) return (words, null);
        var ordered = words.OrderByDescending(p => p.Key.Length).ToArray();
        var pattern = new Regex(string.Join("|", ordered.Select(p => Regex.Escape(p.Key))), RegexOptions.Compiled);
        return (words, pattern);
    });

    internal static string Language { get; set; } = "zh-CN";
    internal static bool English => Language == "en";
    internal static IReadOnlyDictionary<string, string> CatalogEntries => Catalog.Value.Words;

    internal static string T(string zh, string en) => English ? en : zh;

    internal static string Get(string key) => Get(key, English);

    internal static string Get(string key, bool english) =>
        ResourceCatalog.GetString(key, english ? EnglishCulture : CultureInfo.InvariantCulture) ?? key;

    internal static string TaskName(string name) => name switch
    {
        "Recorded period" => T("任务计量增量", "Task measurement"),
        "Untitled task" => T("未命名任务", "Untitled task"),
        _ => name
    };

    internal static string Translate(string text) => Translate(text, English);

    internal static string Translate(string text, bool english)
    {
        if (!english || string.IsNullOrEmpty(text)) return text;
        var (words, pattern) = Catalog.Value;
        if (words.TryGetValue(text, out string? exact)) return exact;
        // Match source segments once, avoiding replacements inside already translated segments.
        return pattern?.Replace(text, m => words[m.Value]) ?? text;
    }

    internal static string Range(string? range) => Translate(HistoryRanges.Label(range));
}
