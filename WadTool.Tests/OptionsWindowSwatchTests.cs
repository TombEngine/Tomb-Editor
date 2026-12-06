using CommunityToolkit.Mvvm.ComponentModel;
using DarkUI.WPF.CustomControls;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using TestSupport;
using WadTool.Features.Dialogs.Options;

namespace WadTool.Tests;

/// <summary>Checks that the colour editor of the options window is a DarkUI colour picker button, and that the window leaves the selection colour to the theme.</summary>
[TestClass]
[DoNotParallelize]
public partial class OptionsWindowSwatchTests
{
    [TestMethod]
    public void ColorEditorIsAColorPickerButtonThatShowsTheValue()
    {
        StaUiThread.Run(() =>
        {
            var window = new OptionsWindow();
            var template = (DataTemplate)window.Resources["ColorTemplate"];
            var content = (FrameworkElement)template.LoadContent();

            content.DataContext = new ColorItem { Value = Colors.Orange };

            Flush();

            var swatch = (ColorPickerButton)LogicalTree.Descendants(content).First(element => element is ColorPickerButton);

            Assert.AreEqual(Colors.Orange, ((SolidColorBrush)swatch.Background).Color);
        });
    }

    [TestMethod]
    public void WindowKeepsTheSelectionBrushOfTheTheme()
    {
        StaUiThread.Run(() => Assert.IsFalse(new OptionsWindow().Resources.Contains("Brush_Selection")));
    }

    private static void Flush()
        => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

    private sealed partial class ColorItem : ObservableObject
    {
        [ObservableProperty]
        private object? _value;
    }
}
