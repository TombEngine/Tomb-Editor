using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;

namespace TombEditor.Tests.Undo;

[TestClass]
[DoNotParallelize]
public class FlybyCameraUndoTests
{
    [TestMethod]
    public void UndoRestoresTheDepthOfFieldOfAFlybyCamera_AndRedoAppliesItAgain()
    {
        using var workspace = Workspace.Create();
        var camera = new FlybyCameraInstance { DofDistance = 1024.0f, DofRange = 512.0f, DofStrength = 0.25f, DofMode = DofMode.Front };

        workspace.Room.AddObject(workspace.Level, camera);
        workspace.Undo.PushObjectPropertyChanged(camera);

        camera.DofDistance = 4096.0f;
        camera.DofRange = 2048.0f;
        camera.DofStrength = 0.75f;
        camera.DofMode = DofMode.Back;

        workspace.Undo.Undo();

        Assert.AreEqual(1024.0f, camera.DofDistance);
        Assert.AreEqual(512.0f, camera.DofRange);
        Assert.AreEqual(0.25f, camera.DofStrength);
        Assert.AreEqual(DofMode.Front, camera.DofMode);

        workspace.Undo.Redo();

        Assert.AreEqual(4096.0f, camera.DofDistance);
        Assert.AreEqual(2048.0f, camera.DofRange);
        Assert.AreEqual(0.75f, camera.DofStrength);
        Assert.AreEqual(DofMode.Back, camera.DofMode);
    }
}
