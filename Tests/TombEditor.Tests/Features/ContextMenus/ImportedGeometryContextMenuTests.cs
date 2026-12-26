using System.Windows;
using System.Windows.Controls;
using TestSupport;
using TombEditor.Commands.CopyPaste;
using TombEditor.Features.ContextMenus;
using TombEditor.Tests.Infrastructure;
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
            using var workspace = Workspace.Create();
            var geometry = new ImportedGeometryInstance { Model = hasModel ? new ImportedGeometry() : null };
            workspace.Room.AddObject(workspace.Level, geometry);

            ContextMenu menu = workspace.MakePanel<MaterialObjectWpfContextMenu>(workspace.MakePanel<ObjectClipboard>()).Show(null!, geometry, null);
            menu.IsOpen = false;

            MenuItem reload = menu.Items.OfType<MenuItem>().Single(static item => item.Header as string == "Reload imported geometry");

            Assert.AreEqual(hasModel, reload.IsEnabled);
        });
    }
}
