using System.Windows.Markup;
using Binding = System.Windows.Data.Binding;
using BindingMode = System.Windows.Data.BindingMode;
using ClipboardManager.Services;

namespace ClipboardManager.Helpers;

/// <summary>
/// Markup extension that provides dynamic localized strings in XAML.
/// Usage: Text="{helpers:Loc App_Title}"
/// </summary>
[MarkupExtensionReturnType(typeof(Binding))]
public class LocExtension : MarkupExtension
{
    public string Key { get; set; }

    public LocExtension(string key)
    {
        Key = key;
    }

    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        var binding = new Binding($"[{Key}]")
        {
            Source = LocalizationManager.Instance,
            Mode = BindingMode.OneWay
        };
        return binding.ProvideValue(serviceProvider);
    }
}
