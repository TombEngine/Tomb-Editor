using TombLib;
using TombLib.LevelData;

namespace TombEditor.Tests.Undo;

[TestClass]
[DoNotParallelize]
public class PortalPropertyUndoTests
{
    [TestMethod]
    public void OpacityUndoesAndRedoes()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var portal = CreateSelectedPortal(editor);

        EditorActions.SetPortalOpacity(PortalOpacity.TraversableFaces, UndoTestSupport.Owner);

        Assert.AreEqual(PortalOpacity.TraversableFaces, portal.Opacity);
        Assert.IsTrue(editor.UndoManager.UndoPossible);

        editor.UndoManager.Undo();

        Assert.AreEqual(PortalOpacity.None, portal.Opacity);
        Assert.IsFalse(editor.UndoManager.UndoPossible);
        Assert.IsTrue(editor.UndoManager.RedoPossible);

        editor.UndoManager.Redo();

        Assert.AreEqual(PortalOpacity.TraversableFaces, portal.Opacity);
        Assert.IsTrue(editor.UndoManager.UndoPossible);
        Assert.IsFalse(editor.UndoManager.RedoPossible);
    }

    [TestMethod]
    public void SettingTheSameOpacityPushesNothing()
    {
        using var editor = UndoTestSupport.CreateEditor();
        CreateSelectedPortal(editor);

        EditorActions.SetPortalOpacity(PortalOpacity.None, UndoTestSupport.Owner);

        Assert.IsFalse(editor.UndoManager.UndoPossible);
    }

    [TestMethod]
    public void ClassicMirrorToggleUndoesAndRedoes()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var portal = CreateSelectedPortal(editor);

        EditorActions.ToggleClassicPortalMirror(UndoTestSupport.Owner);

        Assert.AreEqual(PortalEffectType.ClassicMirror, portal.Effect);
        Assert.IsTrue(editor.UndoManager.UndoPossible);

        editor.UndoManager.Undo();

        Assert.AreEqual(PortalEffectType.None, portal.Effect);
        Assert.IsTrue(editor.UndoManager.RedoPossible);

        editor.UndoManager.Redo();

        Assert.AreEqual(PortalEffectType.ClassicMirror, portal.Effect);
        Assert.IsFalse(editor.UndoManager.RedoPossible);
    }

    [TestMethod]
    public void UndoIsIgnoredWhenThePortalLeftItsRoom()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var portal = CreateSelectedPortal(editor);

        var messages = new List<string>();

        editor.UndoManager.MessageSent += (_, e) => messages.Add(e.Message);

        EditorActions.ToggleClassicPortalMirror(UndoTestSupport.Owner);

        Assert.IsTrue(editor.UndoManager.UndoPossible);

        portal.Room.RemoveObject(editor.Level, portal);

        editor.UndoManager.Undo();

        Assert.AreEqual(PortalEffectType.ClassicMirror, portal.Effect);
        Assert.IsFalse(editor.UndoManager.UndoPossible);
        Assert.AreEqual(1, messages.Count);
        StringAssert.Contains(messages[0], "ignored");
    }

    private static PortalInstance CreateSelectedPortal(Editor editor)
    {
        var level = editor.Level;
        var room = level.Rooms[0];
        var below = new Room(level, Room.DefaultRoomDimensions, Room.DefaultRoomDimensions, level.Settings.DefaultAmbientLight, "Room 1")
        {
            Position = new VectorInt3(0, -Room.DefaultHeight / Level.FullClickHeight, 0)
        };

        level.Rooms[1] = below;

        var portal = new PortalInstance(new RectangleInt2(2, 2, 5, 5), PortalDirection.Floor, below);
        room.AddObject(level, portal);
        editor.SelectedObject = portal;

        return portal;
    }
}
