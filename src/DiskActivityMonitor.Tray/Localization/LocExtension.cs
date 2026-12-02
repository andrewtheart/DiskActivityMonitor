using System.Windows;
using System.Windows.Data;
using Binding = System.Windows.Data.Binding;
using System.Windows.Markup;

namespace DiskActivityMonitor.Tray.Localization;

/// <summary>
/// <c>{l:Loc Key}</c>: a localized string that follows live language changes. Dependency properties
/// and style setters get a binding to <see cref="Loc"/>; anything else gets the current text.
/// </summary>
[MarkupExtensionReturnType(typeof(object))]
public sealed class LocExtension : MarkupExtension
{
    public LocExtension()
    {
    }

    public LocExtension(string key)
    {
        Key = key;
    }

    [ConstructorArgument("key")]
    public string Key { get; set; } = "";

    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        var target = serviceProvider.GetService(typeof(IProvideValueTarget)) as IProvideValueTarget;
        var binding = CreateBinding(Key);
        if (target?.TargetObject is Setter)
            return binding;
        if (target?.TargetProperty is DependencyProperty || target?.TargetObject?.GetType().FullName == "System.Windows.SharedDp")
            return binding.ProvideValue(serviceProvider);
        return Loc.T(Key);
    }

    /// <summary>A one-way binding to the current text for <paramref name="key"/>.</summary>
    public static Binding CreateBinding(string key) => new($"[{key}]")
    {
        Source = Loc.Instance,
        Mode = BindingMode.OneWay,
    };
}
