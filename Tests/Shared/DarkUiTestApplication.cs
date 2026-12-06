using System.Windows;
using DarkUI.WPF;

namespace TestSupport;

/// <summary>
/// Gives a test <see cref="Application"/> the DarkUI.WPF resources that a view needs to load: the templates and metrics of <c>Generic.xaml</c>, and
/// the palette of a theme. A host XAML file reads <c>{StaticResource Metric_*}</c>, which throws at load when the metrics are not in scope, so a test
/// project that builds a view without <c>WPFInitializer</c> calls <see cref="Install"/> once on its application (R8 plan, section 2.2).
/// </summary>
/// <remarks>
/// This file is linked into every test project that builds a view on an application of its own. The projects that start their application through
/// <c>WPFInitializer.InitializeWPF</c> have the same resources already.
/// </remarks>
internal static class DarkUiTestApplication
{
    private const string TemplatesUri = "pack://application:,,,/DarkUI.WPF;component/Generic.xaml";

    /// <summary>Merges <c>Generic.xaml</c> into an application, once, and applies a theme to it.</summary>
    /// <param name="application">The application of the test process.</param>
    /// <param name="theme">The theme to apply; Dark by default.</param>
    public static void Install(Application application, Theme theme = Theme.Dark)
    {
        ArgumentNullException.ThrowIfNull(application);

        var merged = application.Resources.MergedDictionaries;

        if (!merged.Any(static dictionary => dictionary.Source?.OriginalString == TemplatesUri))
            merged.Insert(0, new ResourceDictionary { Source = new Uri(TemplatesUri) });

        ThemeManager.Apply(theme);
    }
}
