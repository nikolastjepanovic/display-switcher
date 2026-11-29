using System.Text.RegularExpressions;
using DisplaySwitcher.Core.Localization;

namespace DisplaySwitcher.Core.Tests;

public partial class LocalizationTests
{
    [Fact]
    public void Every_language_has_exactly_the_english_keys()
    {
        var english = Loc.Instance.KeysOf("en").ToHashSet();
        foreach (var lang in Loc.Languages.Where(l => l.Code != "en"))
        {
            var keys = Loc.Instance.KeysOf(lang.Code).ToHashSet();
            Assert.Empty(english.Except(keys));   // missing translations
            Assert.Empty(keys.Except(english));   // keys that do not exist in English
        }
    }

    [Fact]
    public void Placeholders_match_between_languages()
    {
        foreach (var lang in Loc.Languages.Where(l => l.Code != "en"))
        {
            foreach (var key in Loc.Instance.KeysOf("en"))
            {
                var en = Placeholders(Loc.Instance.Raw("en", key)!);
                var other = Placeholders(Loc.Instance.Raw(lang.Code, key)!);
                Assert.True(en.SetEquals(other), $"{lang.Code}:{key} placeholders differ");
            }
        }
    }

    [Fact]
    public void Every_format_string_is_valid()
    {
        foreach (var lang in Loc.Languages)
        {
            foreach (var key in Loc.Instance.KeysOf(lang.Code))
            {
                string value = Loc.Instance.Raw(lang.Code, key)!;
                var args = Enumerable.Range(0, 10).Select(i => (object)i).ToArray();
                var ex = Record.Exception(() => string.Format(value, args));
                Assert.True(ex is null, $"{lang.Code}:{key} is not a valid format string");
            }
        }
    }

    [Fact]
    public void Missing_key_falls_back_to_the_key()
    {
        Assert.Equal("No.Such.Key", Loc.T("No.Such.Key"));
    }

    [Fact]
    public void Unknown_language_falls_back_to_english()
    {
        Assert.Equal("en", Loc.Normalize("xx"));
        Assert.Equal("hr", Loc.Normalize("HR"));
    }

    private static HashSet<string> Placeholders(string s) =>
        PlaceholderRegex().Matches(s).Select(m => m.Groups[1].Value).ToHashSet();

    [GeneratedRegex(@"\{(\d+)(?:[:,][^}]*)?\}")]
    private static partial Regex PlaceholderRegex();
}
