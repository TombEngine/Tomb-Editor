using CommunityToolkit.Mvvm.ComponentModel;
using DarkUI.WPF.CustomControls;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Linq;
using System.Windows.Media;
using System.Windows.Threading;
using TestSupport;
using WadTool.Features.Dialogs.MeshEditor;

namespace WadTool.Tests;

/// <summary>Checks that the vertex color swatch of the Mesh Editor is a DarkUI color picker button that shows the brush of its view model.</summary>
[TestClass]
[DoNotParallelize]
public partial class MeshEditorSwatchTests
{
    [TestMethod]
    public void VertexColorSwatchFollowsTheBrush()
    {
        StaUiThread.Run(() =>
        {
            var model = new BrushModel { VertexColorBrush = new SolidColorBrush(Colors.Red) };
            var window = new MeshEditorWindow { DataContext = new EditorModel(model) };

            Flush();

            var swatch = LogicalTree.Descendants(window).OfType<ColorPickerButton>().Single();

            Assert.AreEqual(Colors.Red, swatch.SelectedColor);
            Assert.AreEqual(Colors.Red, ((SolidColorBrush)swatch.Background).Color);

            model.VertexColorBrush = new SolidColorBrush(Colors.Blue);

            Flush();

            Assert.AreEqual(Colors.Blue, ((SolidColorBrush)swatch.Background).Color);
        });
    }

    [TestMethod]
    public void VertexColorSwatchShowsTheWhiteThatItStartsWith()
    {
        StaUiThread.Run(() =>
        {
            var window = new MeshEditorWindow { DataContext = new EditorModel(new BrushModel { VertexColorBrush = new SolidColorBrush(Colors.White) }) };

            Flush();

            var swatch = LogicalTree.Descendants(window).OfType<ColorPickerButton>().Single();

            Assert.AreEqual(Colors.White, (swatch.Background as SolidColorBrush)?.Color);
        });
    }

    private static void Flush()
        => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

    // The shape of the view model that the swatch binds to: the brush is a property of the vertex tools of the editor.
    private sealed record EditorModel(BrushModel VertexTools);

    private sealed partial class BrushModel : ObservableObject
    {
        [ObservableProperty]
        private Brush _vertexColorBrush = Brushes.White;
    }
}
