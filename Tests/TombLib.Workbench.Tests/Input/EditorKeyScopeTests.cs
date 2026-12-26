using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using TombLib.Workbench.Tests.Infrastructure;
using TombLib.Workbench.Wpf.Input;

namespace TombLib.Workbench.Tests.Input;

[TestClass]
public class EditorKeyScopeTests
{
    [TestMethod]
    public void IsInEditor_IsTrueForTheMarkedControlAndEverythingBelowIt()
    {
        WpfTestHost.Run(() =>
        {
            var inner = new TextBox();
            var editor = new Grid();
            var outside = new TextBox();
            var root = new StackPanel();

            editor.Children.Add(inner);
            root.Children.Add(editor);
            root.Children.Add(outside);

            EditorKeyScope.SetIsEditor(editor, true);

            Assert.IsTrue(EditorKeyScope.IsInEditor(editor));
            Assert.IsTrue(EditorKeyScope.IsInEditor(inner), "The find bar or the text area below the marked control counts as the editor.");
            Assert.IsFalse(EditorKeyScope.IsInEditor(outside), "A text box beside the editor is not an editor.");
            Assert.IsFalse(EditorKeyScope.IsInEditor(root));
        });
    }

    [TestMethod]
    public void IsInEditor_ReachesTheMarkThroughTheLogicalTreeOfContentElements()
    {
        WpfTestHost.Run(() =>
        {
            var run = new Run("text");
            var document = new FlowDocument(new Paragraph(run));
            var viewer = new FlowDocumentScrollViewer { Document = document };

            EditorKeyScope.SetIsEditor(viewer, true);

            Assert.IsTrue(EditorKeyScope.IsInEditor(run), "The text inside a document has no visual parent, so the walk follows the logical tree.");
        });
    }

    [TestMethod]
    public void IsInEditor_CrossesAPopupToTheEditorThatOwnsIt()
    {
        WpfTestHost.Run(() =>
        {
            var inPopup = new TextBox();
            var popup = new Popup { Child = inPopup, Placement = PlacementMode.Relative, StaysOpen = true };
            var editor = new Grid();
            var window = new Window { Content = editor, Width = 200, Height = 100, Left = -10000, Top = -10000, ShowActivated = false, ShowInTaskbar = false };

            editor.Children.Add(popup);
            EditorKeyScope.SetIsEditor(editor, true);

            try
            {
                window.Show();
                popup.IsOpen = true;
                WpfTestHost.Flush();

                Assert.IsTrue(popup.IsOpen);
                Assert.IsTrue(EditorKeyScope.IsInEditor(inPopup), "A completion or hover popup has a window of its own, and the keys typed in it still belong to the editor.");
            }
            finally
            {
                popup.IsOpen = false;
                window.Close();
            }
        });
    }

    [TestMethod]
    public void IsEditorFocused_IsFalseWhileNothingHasTheKeyboardFocus()
    {
        WpfTestHost.Run(() =>
        {
            var scope = new EditorKeyScope();

            Assert.IsFalse(scope.IsEditorFocused);
        });
    }
}
