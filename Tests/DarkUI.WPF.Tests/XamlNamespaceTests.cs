using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using DarkUI.WPF.CustomControls;
using DarkUI.WPF.Extensions;
using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// The XAML namespace of the library (R8 plan, B4): one URI and one prefix reach the controls, the attached properties, the converters and the
/// extensions of DarkUI.WPF, so that a view does not need a prefix for each CLR namespace.
/// </summary>
[TestClass]
public class XamlNamespaceTests
{
    private const string Uri = "http://schemas.darkui.wpf/xaml";

    [TestMethod]
    public void OnePrefix_ReachesTheControlsTheAttachedPropertiesTheConvertersAndTheExtensions()
    {
        DarkUiTestHost.Run(() =>
        {
            var panel = (StackPanel)XamlReader.Parse($$"""
                <StackPanel
                    xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
                    xmlns:darkUI="{{Uri}}">
                    <StackPanel.Resources>
                        <darkUI:InverseBoolConverter x:Key="Inverse" />
                    </StackPanel.Resources>
                    <darkUI:SearchBox x:Name="Box" darkUI:Status.Severity="Warning" />
                    <darkUI:Badge x:Name="Badge" />
                    <ComboBox x:Name="Combo" darkUI:ComboBoxWheel.IsEnabled="True" />
                </StackPanel>
                """);

            Assert.IsInstanceOfType(panel.FindName("Box"), typeof(SearchBox));
            Assert.IsInstanceOfType(panel.FindName("Badge"), typeof(Badge));
            Assert.AreEqual(StatusSeverity.Warning, Status.GetSeverity((DependencyObject)panel.FindName("Box")));
            Assert.IsTrue(ComboBoxWheel.GetIsEnabled((DependencyObject)panel.FindName("Combo")));
            Assert.IsNotNull(panel.Resources["Inverse"]);
        });
    }

    [TestMethod]
    public void TheClrNamespacePrefixes_KeepWorking()
    {
        DarkUiTestHost.Run(() =>
        {
            var box = (SearchBox)XamlReader.Parse("""
                <controls:SearchBox
                    xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:controls="clr-namespace:DarkUI.WPF.CustomControls;assembly=DarkUI.WPF" />
                """);

            Assert.IsNotNull(box);
        });
    }

    [TestMethod]
    public void TheStatusSeverityEnum_LivesBesideStatus()
        => Assert.AreEqual(typeof(Status).Namespace, typeof(StatusSeverity).Namespace);
}
