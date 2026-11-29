using System.Windows.Data;
using System.Windows.Markup;
using DisplaySwitcher.Core.Localization;

namespace DisplaySwitcher.App.Localization;

/// <summary>
/// XAML markup extension for translated text: <c>Text="{l:T Dash.Title}"</c>.
/// It creates a one-way binding to <see cref="Loc"/>'s indexer, so every text in the UI
/// updates immediately when the language is changed in Settings.
/// </summary>
[MarkupExtensionReturnType(typeof(object))]
public sealed class TExtension : MarkupExtension
{
    public TExtension()
    {
    }

    public TExtension(string key)
    {
        Key = key;
    }

    [ConstructorArgument("key")]
    public string Key { get; set; } = string.Empty;

    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        var binding = new Binding($"[{Key}]")
        {
            Source = Loc.Instance,
            Mode = BindingMode.OneWay,
        };
        return binding.ProvideValue(serviceProvider);
    }
}
