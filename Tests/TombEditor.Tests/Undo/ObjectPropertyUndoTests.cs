using System.Numerics;
using TombLib.LevelData;

namespace TombEditor.Tests.Undo;

/// <summary>The undo step of a changed property brings back every value of the object that a command can change, and its redo the new ones.</summary>
[TestClass]
[DoNotParallelize]
public class ObjectPropertyUndoTests
{
    [TestMethod]
    public void TheColorOfARoomSprite_ComesBack()
    {
        using Editor editor = UndoTestSupport.CreateEditor();
        var sprite = new SpriteInstance { Sequence = 3, Frame = 1, Color = new Vector3(1.0f, 0.5f, 0.25f) };

        editor.SelectedRoom.AddObject(editor.Level, sprite);
        editor.UndoManager.PushObjectPropertyChanged(sprite);
        sprite.Color = new Vector3(0.1f, 0.2f, 0.3f);

        editor.UndoManager.Undo();

        Assert.AreEqual(new Vector3(1.0f, 0.5f, 0.25f), sprite.Color);

        editor.UndoManager.Redo();

        Assert.AreEqual(new Vector3(0.1f, 0.2f, 0.3f), sprite.Color);
    }
}
