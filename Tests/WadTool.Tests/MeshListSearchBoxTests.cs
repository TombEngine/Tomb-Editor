using DarkUI.WPF.CustomControls;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Linq;
using System.Windows.Controls;
using System.Windows.Data;
using TestSupport;
using WadTool.Features.Dialogs.MeshEditor;

namespace WadTool.Tests;

/// <summary>Checks that the search of the mesh list is the DarkUI search box, with the behavior of the text box that it replaced.</summary>
[TestClass]
[DoNotParallelize]
public class MeshListSearchBoxTests
{
    [TestMethod]
    public void TheMeshListSearchIsASearchBoxThatSubmitsTheSearchAndKeepsEscapeForTheDialog()
        => StaUiThread.Run(() =>
        {
            var window = new MeshEditorWindow();
            var search = LogicalTree.Descendants(window).OfType<SearchBox>().Single();

            Assert.AreEqual("Tree.SearchCommand", BindingOperations.GetBinding(search, SearchBox.SubmitCommandProperty)?.Path.Path, "Enter runs the search, as the key binding did.");
            Assert.IsFalse(search.ClearsOnEscape, "Escape was never the clear of this box, so it stays with the dialog.");

            Binding? text = BindingOperations.GetBinding(search, TextBox.TextProperty);

            Assert.AreEqual("Tree.SearchText", text?.Path.Path);
            Assert.AreEqual(UpdateSourceTrigger.PropertyChanged, text?.UpdateSourceTrigger);
        });
}
