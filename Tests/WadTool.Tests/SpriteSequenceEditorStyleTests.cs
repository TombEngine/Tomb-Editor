using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using TestSupport;
using WadTool.Features.Dialogs.SpriteSequenceEditor;

namespace WadTool.Tests;

/// <summary>Checks that the sprite sequence editor draws its transparency backdrops with the DarkUI checkerboard pattern.</summary>
[TestClass]
[DoNotParallelize]
public class SpriteSequenceEditorStyleTests
{
    [TestMethod]
    public void BackdropsAreTheDarkUiCheckerboard()
    {
        StaUiThread.Run(() =>
        {
            var view = new SpriteSequenceEditorWindow();
            var pattern = Application.Current.FindResource("Pattern_Checkerboard");
            var descendants = LogicalTree.Descendants(view).ToList();
            var previewTemplates = descendants.OfType<DataGrid>().SelectMany(grid => grid.Columns).OfType<DataGridTemplateColumn>().Select(column => column.CellTemplate);

            Assert.IsFalse(view.Resources.Contains("CheckerboardBrush"));
            Assert.IsTrue(descendants.OfType<Border>().Any(border => ReferenceEquals(border.Background, pattern)));
            Assert.IsTrue(previewTemplates.Any(template => template.LoadContent() is Border border && ReferenceEquals(border.Background, pattern)));
        });
    }
}
