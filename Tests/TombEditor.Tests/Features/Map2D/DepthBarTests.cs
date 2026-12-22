using System.Numerics;
using System.Windows;
using System.Windows.Input;
using TestSupport;
using TombEditor.Features.Map2D;
using TombEditor.Tests.Undo;
using TombLib.LevelData;

namespace TombEditor.Tests.Features.Map2D;

/// <summary>
/// Dragging a room in the depth bar is one undo step that puts the room back where it was.
/// </summary>
[TestClass]
[DoNotParallelize]
public class DepthBarTests
{
    [TestMethod]
    public void UndoPutsADraggedRoomBack() => StaUiThread.Run(() =>
    {
        using var services = new DialogServiceScope();
        using var editor = UndoTestSupport.CreateEditor();
        var bar = new DepthBar(editor) { MinDepth = -100.0f, MaxDepth = 100.0f };
        var room = editor.SelectedRoom;
        var before = room.Position;
        var size = new Size(400.0, 1064.0);
        Rect area = bar.GetBarArea(size);

        // The room stands at height 0, in the middle of the bar; five pixels are one click.
        var start = new Point(area.X + area.Width / 2.0, area.Y + area.Height / 2.0 - 25.0);

        bar.MouseDown(start, MouseButton.Left, size, new Vector2(5.0f));
        bar.MouseMove(start with { Y = start.Y - 100.0 }, size);
        bar.MouseUp();

        Assert.AreEqual(before.Y + Clicks.ToWorld(20), room.Position.Y);

        editor.UndoManager.Undo();

        Assert.AreEqual(before, room.Position);
    });
}
