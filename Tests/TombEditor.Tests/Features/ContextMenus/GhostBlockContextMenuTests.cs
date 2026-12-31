using System.Windows;
using System.Windows.Controls;
using TestSupport;
using TombEditor.Tests.Infrastructure;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;

namespace TombEditor.Tests.Features.ContextMenus;

/// <summary>The context menu of a ghost block sets, turns and removes its diagonal; in a drawn wall it offers none to set.</summary>
[TestClass]
[DoNotParallelize]
public class GhostBlockContextMenuTests
{
    private static readonly string[] s_setItems = ["Diagonal floor step", "Diagonal ceiling step", "Diagonal wall"];
    private static readonly string[] s_otherItems = ["Turn diagonal", "Remove diagonal"];

    [TestMethod]
    public void TheItemsActOnTheGhostBlockUnderTheMouse()
    {
        StaUiThread.Run(static () =>
        {
            DarkUiTestApplication.Install(Application.Current);
            using var services = new DialogServiceScope();
            using Workspace workspace = Workspace.Create();
            var ghostBlock = new GhostBlockInstance { SectorPosition = new VectorInt2(4, 4) };
            workspace.Level.Rooms[0].AddObject(workspace.Level, ghostBlock);

            AssertEnabled(workspace, ghostBlock, canSet: true, canTurn: false);

            Click(workspace, ghostBlock, "Diagonal wall");
            Assert.IsTrue(ghostBlock.HasWallHalf);
            AssertEnabled(workspace, ghostBlock, canSet: true, canTurn: true);

            DiagonalSplit before = ghostBlock.Floor.DiagonalSplit;
            Click(workspace, ghostBlock, "Turn diagonal");
            Assert.AreNotEqual(before, ghostBlock.Floor.DiagonalSplit);

            ghostBlock.Sector.Type = SectorType.Wall;
            AssertEnabled(workspace, ghostBlock, canSet: false, canTurn: true);

            Click(workspace, ghostBlock, "Remove diagonal");
            Assert.IsFalse(ghostBlock.HasDiagonal);
        });
    }

    private static void AssertEnabled(Workspace workspace, GhostBlockInstance ghostBlock, bool canSet, bool canTurn)
    {
        MenuItem[] items = Open(workspace, ghostBlock);

        foreach (string name in s_setItems)
            Assert.AreEqual(canSet, Item(items, name).IsEnabled, name);

        foreach (string name in s_otherItems)
            Assert.AreEqual(canTurn, Item(items, name).IsEnabled, name);
    }

    private static void Click(Workspace workspace, GhostBlockInstance ghostBlock, string name)
        => Item(Open(workspace, ghostBlock), name).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));

    private static MenuItem[] Open(Workspace workspace, GhostBlockInstance ghostBlock)
    {
        ContextMenu menu = workspace.MakeMenus().OfObject.Show(null!, ghostBlock, null);
        menu.IsOpen = false;

        return [.. menu.Items.OfType<MenuItem>()];
    }

    private static MenuItem Item(MenuItem[] items, string name)
        => items.Single(item => item.Header as string == name);
}
