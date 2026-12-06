using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// Host XAML reads <c>{StaticResource Metric_*}</c>, which throws at load where <c>{x:Static Defaults.X}</c> did not (R8 plan, section 2.2). The metrics
/// must be in scope of an application that has the templates, and of the design-time dictionaries of the three hosts that the XAML designer loads.
/// </summary>
[TestClass]
public class HostResourceScopeTests
{
    private static readonly string[] s_designTimeFiles =
    [
        "TombEditor/Properties/DesignTimeResources.xaml",
        "TombIDE/TombIDE/Properties/DesignTimeResources.xaml",
        "TombLib/TombLib.Forms/Properties/DesignTimeResources.xaml"
    ];

    [TestMethod]
    public void AViewThatReadsAMetricWithStaticResource_LoadsOnAnApplicationWithTheTemplates()
    {
        const string xaml = """
            <TextBlock xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" Text="Ag" FontSize="{StaticResource Metric_LargeFontSize}"
                       Margin="{StaticResource Metric_MediumThickness}" />
            """;

        DarkUiTestHost.Run(() =>
        {
            var element = (TextBlock)XamlReader.Parse(xaml);

            Assert.AreEqual(13.0, element.FontSize);
            Assert.AreEqual(new Thickness(8), element.Margin);
        });
    }

    [TestMethod]
    public void TheDesignTimeResourcesOfTheHosts_MergeTheTemplatesTheMetricsAndTheDesignTimePalette()
    {
        foreach (string relative in s_designTimeFiles)
        {
            string text = File.ReadAllText(Path.Combine(RepoPaths.Root, relative));

            StringAssert.Contains(text, "DarkUI.WPF;component/Generic.xaml", relative);
            StringAssert.Contains(text, "DarkUI.WPF;component/Dictionaries/Metrics.xaml", relative);
            StringAssert.Contains(text, "DarkUI.WPF;component/Dictionaries/DesignTime.xaml", relative);
        }
    }
}
