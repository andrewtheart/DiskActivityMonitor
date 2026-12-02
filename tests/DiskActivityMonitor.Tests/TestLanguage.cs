using System.Globalization;
using System.Runtime.CompilerServices;
using DiskActivityMonitor.Core.Localization;
using DiskActivityMonitor.Tray.Localization;

namespace DiskActivityMonitor.Tests;

internal static class TestLanguage
{
    /// <summary>
    /// Runs every test in English so assertions on user-visible text do not depend on the Windows
    /// display language of the machine running them.
    /// </summary>
    [ModuleInitializer]
    internal static void UseEnglish()
    {
        Loc.Instance.Apply(AppLanguages.Default);
        CultureInfo.DefaultThreadCurrentUICulture = AppLanguages.Default.Culture;
    }
}

/// <summary>Tests that switch the process UI language run one at a time and restore English.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class UiLanguageCollection
{
    public const string Name = "UI language";
}
