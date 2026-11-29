using System.ComponentModel;
using System.Globalization;
using System.Text.Json;

namespace DisplaySwitcher.Core.Localization;

public sealed record LanguageInfo(string Code, string NativeName);

/// <summary>
/// All user-visible text of the app. Strings live in embedded JSON files
/// (<c>Localization/Strings.&lt;code&gt;.json</c>), one per language. To add a language,
/// add a JSON file with the same keys and register it in <see cref="Languages"/>.
///
/// Lookup order: current language → English → the key itself (so a missing translation
/// is visible but never crashes). The indexer raises PropertyChanged("Item[]") when the
/// language changes, so WPF bindings update live without restarting the app.
/// </summary>
public sealed class Loc : INotifyPropertyChanged
{
    public const string DefaultLanguage = "en";

    private readonly Dictionary<string, IReadOnlyDictionary<string, string>> _tables = new(StringComparer.OrdinalIgnoreCase);
    private IReadOnlyDictionary<string, string> _current;
    private readonly IReadOnlyDictionary<string, string> _fallback;

    private Loc()
    {
        _fallback = Load(DefaultLanguage);
        _current = _fallback;
    }

    public static Loc Instance { get; } = new();

    public static IReadOnlyList<LanguageInfo> Languages { get; } =
    [
        new("en", "English"),
        new("hr", "Hrvatski"),
    ];

    public string Language { get; private set; } = DefaultLanguage;

    public CultureInfo Culture { get; private set; } = CultureInfo.GetCultureInfo("en-US");

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Raised after the language changed (view models rebuild their computed text).</summary>
    public event EventHandler? LanguageChanged;

    public string this[string key] => Lookup(key);

    /// <summary>Translated text for <paramref name="key"/>.</summary>
    public static string T(string key) => Instance.Lookup(key);

    /// <summary>Translated format string filled with <paramref name="args"/>.</summary>
    public static string F(string key, params object?[] args) =>
        string.Format(Instance.Culture, Instance.Lookup(key), args);

    public static string Normalize(string? code) =>
        Languages.Any(l => string.Equals(l.Code, code, StringComparison.OrdinalIgnoreCase)) ? code!.ToLowerInvariant() : DefaultLanguage;

    public void SetLanguage(string? code)
    {
        string normalized = Normalize(code);
        if (normalized == Language && _current is not null && _tables.ContainsKey(normalized))
        {
            return;
        }

        _current = Load(normalized);
        Language = normalized;
        Culture = CultureInfo.GetCultureInfo(normalized == "hr" ? "hr-HR" : "en-US");
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Language)));
        LanguageChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>All keys of a language table (used by tests to check translations are complete).</summary>
    public IReadOnlyCollection<string> KeysOf(string code) => Load(code).Keys.ToList();

    public string? Raw(string code, string key) => Load(code).TryGetValue(key, out var v) ? v : null;

    private string Lookup(string key) =>
        _current.TryGetValue(key, out var value) ? value
        : _fallback.TryGetValue(key, out var fallback) ? fallback
        : key;

    private IReadOnlyDictionary<string, string> Load(string code)
    {
        if (_tables.TryGetValue(code, out var table))
        {
            return table;
        }

        var assembly = typeof(Loc).Assembly;
        string resource = $"DisplaySwitcher.Core.Localization.Strings.{code}.json";
        using var stream = assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"Missing language resource {resource}.");
        var loaded = JsonSerializer.Deserialize<Dictionary<string, string>>(stream, new JsonSerializerOptions { ReadCommentHandling = JsonCommentHandling.Skip })
            ?? new Dictionary<string, string>();
        _tables[code] = loaded;
        return loaded;
    }
}
