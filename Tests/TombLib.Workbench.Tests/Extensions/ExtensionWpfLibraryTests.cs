using DarkUI.WPF;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using TestSupport;
using TombLib.Extensions.Hosting.Tests;
using TombLib.Extensions.Wpf;
using TombLib.Workbench.Tests.Infrastructure;

namespace TombLib.Workbench.Tests.Extensions;

/// <summary>
/// What the library for the panels and windows of extensions promises: its recorded public types, and the resources that content can name.
/// </summary>
[TestClass]
public sealed class ExtensionWpfLibraryTests
{
    private static string Folder => Path.Combine(Golden.RepositoryRoot, "Tests", "TombLib.Extensions.Hosting.Tests", "Goldens");

    [TestMethod]
    public void TheLibraryIsAsRecorded()
        => Golden.Verify(Folder, "TombLib.Extensions.Wpf", PublicSurface.Describe(typeof(ExtensionPanel).Assembly.Location));

    [TestMethod]
    [Timeout(60000)]
    public void EachResourceIsThereInEachTheme_WithTheTypeThatItsNamePromises()
        => WpfTestHost.Run(static () =>
        {
            var before = ThemeManager.Current;
            PropertyInfo[] properties = typeof(ProgramResources).GetProperties(BindingFlags.Public | BindingFlags.Static);

            try
            {
                foreach (Theme theme in ThemeTestKit.Themes)
                {
                    ThemeManager.Apply(theme);

                    foreach (PropertyInfo property in properties)
                    {
                        Type type = property.Name.EndsWith("Space") ? typeof(Thickness) : property.Name.EndsWith("Size") ? typeof(double) : typeof(Brush);

                        Assert.IsInstanceOfType(Application.Current.TryFindResource(property.GetValue(null)!), type, $"{property.Name} in {theme}");
                    }
                }
            }
            finally
            {
                ThemeManager.Apply(before);
            }
        });
}
