using System.Windows;
using System.Windows.Controls;
using TestSupport;
using TombEditor.Features.ContextMenus;
using TombEditor.Tests.Undo;
using TombLib.LevelData;

namespace TombEditor.Tests.Features.ContextMenus;

/// <summary>An imported geometry can lose its model, when the model is removed from the level settings; there is nothing to load again then.</summary>
[TestClass]
[DoNotParallelize]
public class ImportedGeometryContextMenuTests
{
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void TheModelCanBeLoadedAgainOnlyWhenThereIsOne(bool hasModel)
    {
        StaUiThread.Run(() =>
        {
            DarkUiTestApplication.Install(Application.Current);
            using var services = new DialogServiceScope();
            using Editor editor = UndoTestSupport.CreateEditor();
            var geometry = new ImportedGeometryInstance { Model = hasModel ? new ImportedGeometry() : null };
            editor.Level.Rooms[0].AddObject(editor.Level, geometry);

            ContextMenu menu = MaterialObjectWpfContextMenu.Show(editor, null!, geometry, null);
            menu.IsOpen = false;

            MenuItem reload = menu.Items.OfType<MenuItem>().Single(static item => item.Header as string == "Reload imported geometry");

            Assert.AreEqual(hasModel, reload.IsEnabled);
        });
    }
}
