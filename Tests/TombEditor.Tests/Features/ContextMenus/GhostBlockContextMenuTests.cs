using System.Windows;
using System.Windows.Controls;
using TestSupport;
using TombEditor.Features.ContextMenus;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Undo;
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
            using Editor editor = UndoTestSupport.CreateEditor();
            var ghostBlock = new GhostBlockInstance { SectorPosition = new VectorInt2(4, 4) };
            editor.Level.Rooms[0].AddObject(editor.Level, ghostBlock);

            AssertEnabled(editor, ghostBlock, canSet: true, canTurn: false);

            Click(editor, ghostBlock, "Diagonal wall");
            Assert.IsTrue(ghostBlock.HasWallHalf);
            AssertEnabled(editor, ghostBlock, canSet: true, canTurn: true);

            DiagonalSplit before = ghostBlock.Floor.DiagonalSplit;
            Click(editor, ghostBlock, "Turn diagonal");
            Assert.AreNotEqual(before, ghostBlock.Floor.DiagonalSplit);

            ghostBlock.Sector.Type = SectorType.Wall;
            AssertEnabled(editor, ghostBlock, canSet: false, canTurn: true);

            Click(editor, ghostBlock, "Remove diagonal");
            Assert.IsFalse(ghostBlock.HasDiagonal);
        });
    }

    private static void AssertEnabled(Editor editor, GhostBlockInstance ghostBlock, bool canSet, bool canTurn)
    {
        MenuItem[] items = Open(editor, ghostBlock);

        foreach (string name in s_setItems)
            Assert.AreEqual(canSet, Item(items, name).IsEnabled, name);

        foreach (string name in s_otherItems)
            Assert.AreEqual(canTurn, Item(items, name).IsEnabled, name);
    }

    private static void Click(Editor editor, GhostBlockInstance ghostBlock, string name)
        => Item(Open(editor, ghostBlock), name).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));

    private static MenuItem[] Open(Editor editor, GhostBlockInstance ghostBlock)
    {
        ContextMenu menu = editor.MakeMenus().OfObject.Show(null!, ghostBlock, null);
        menu.IsOpen = false;

        return [.. menu.Items.OfType<MenuItem>()];
    }

    private static MenuItem Item(MenuItem[] items, string name)
        => items.Single(item => item.Header as string == name);
}
