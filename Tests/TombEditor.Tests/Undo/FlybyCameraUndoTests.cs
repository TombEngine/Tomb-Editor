using TombLib.LevelData;

namespace TombEditor.Tests.Undo;

[TestClass]
[DoNotParallelize]
public class FlybyCameraUndoTests
{
    [TestMethod]
    public void UndoRestoresTheDepthOfFieldOfAFlybyCamera_AndRedoAppliesItAgain()
    {
        using var editor = UndoTestSupport.CreateEditor();
        var camera = new FlybyCameraInstance { DofDistance = 1024.0f, DofRange = 512.0f, DofStrength = 0.25f, DofMode = DofMode.Front };

        editor.SelectedRoom.AddObject(editor.Level, camera);
        editor.UndoManager.PushObjectPropertyChanged(camera);

        camera.DofDistance = 4096.0f;
        camera.DofRange = 2048.0f;
        camera.DofStrength = 0.75f;
        camera.DofMode = DofMode.Back;

        editor.UndoManager.Undo();

        Assert.AreEqual(1024.0f, camera.DofDistance);
        Assert.AreEqual(512.0f, camera.DofRange);
        Assert.AreEqual(0.25f, camera.DofStrength);
        Assert.AreEqual(DofMode.Front, camera.DofMode);

        editor.UndoManager.Redo();

        Assert.AreEqual(4096.0f, camera.DofDistance);
        Assert.AreEqual(2048.0f, camera.DofRange);
        Assert.AreEqual(0.75f, camera.DofStrength);
        Assert.AreEqual(DofMode.Back, camera.DofMode);
    }
}
