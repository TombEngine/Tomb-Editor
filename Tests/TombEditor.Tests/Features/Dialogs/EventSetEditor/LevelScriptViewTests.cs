using System.IO;
using System.Windows.Controls;
using System.Windows.Input;
using DarkUI.WPF.CustomControls;
using TestSupport;
using TombEditor.Features.Dialogs.EventSetEditor;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;

namespace TombEditor.Tests.Features.Dialogs.EventSetEditor;

/// <summary>The list of the functions of the level script.</summary>
[TestClass]
[DoNotParallelize]
public class LevelScriptViewTests
{
    [TestMethod]
    public void TheSearchKeepsTheFunctionOfTheEvent_AndDownGoesToTheFirstMatch()
        => StaUiThread.Run(() =>
        {
            using var scope = new DialogServiceScope();
            using Workspace workspace = Workspace.Create();
            string file = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".lua");

            File.WriteAllText(file, "LevelFuncs.OpenDoor = function()\nend\n\nLevelFuncs.CloseDoor = function()\nend\n\nLevelFuncs.PlaySound = function()\nend\n");

            try
            {
                workspace.Level.Settings.TenLuaScriptFile = file;

                var viewModel = new LevelScriptViewModel(workspace.Get<EventSetEditorLevel>());
                var entry = new Event { Function = viewModel.Functions[0] };
                var view = new LevelScriptView();

                viewModel.SetEvent(entry);

                using (new ShownView(view, viewModel))
                {
                    var list = (ListBox)view.FindName("functionList");
                    var search = (SearchBox)view.FindName("searchBox");
                    string chosen = viewModel.Functions[0];
                    string other = viewModel.Functions[^1];

                    Assert.AreEqual(3, list.Items.Count);
                    Assert.AreEqual(chosen, list.SelectedItem);

                    search.Text = other;
                    Assert.AreEqual(3, list.Items.Count, "The search waits for the end of the typing.");
                    Assert.IsTrue(ShownView.Press(search, Key.Enter));
                    Assert.AreEqual(1, list.Items.Count);
                    Assert.IsNull(list.SelectedItem);
                    Assert.AreEqual(chosen, entry.Function);

                    Assert.IsTrue(ShownView.Press(search, Key.Escape));
                    Assert.AreEqual(chosen, list.SelectedItem);
                    Assert.AreEqual(chosen, entry.Function);

                    search.Text = other;
                    ShownView.Focus(search);
                    Assert.IsTrue(ShownView.Press(search, Key.Down));
                    Assert.AreEqual(other, entry.Function);

                    Assert.IsTrue(ShownView.Press(search, Key.Escape));
                    viewModel.Reload();
                    Assert.AreEqual(other, entry.Function, "Reading the script again leaves the event as it is.");
                    Assert.AreEqual(other, list.SelectedItem);

                    viewModel.UnassignCommand.Execute(null);
                    Assert.AreEqual(string.Empty, entry.Function);
                    Assert.IsNull(list.SelectedItem);
                }
            }
            finally
            {
                File.Delete(file);
            }
        });
}
