using TestSupport;
using TombEditor.Commands;
using TombEditor.Modes;
using TombEditor.Notifications;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombEditor.Tests.Infrastructure;
using TombEditor.Viewport;
using TombLib.LevelData;

namespace TombEditor.Tests.Commands.View;

/// <summary>The message that tells where the distance fog is shown, when its switch changes nothing in the 3D view.</summary>
[TestClass]
[DoNotParallelize]
public sealed class DistanceFogMessageTests
{
    [TestMethod]
    [DataRow(EditorMode.Geometry, false, CameraPreviewType.None, true)]
    [DataRow(EditorMode.Geometry, true, CameraPreviewType.None, true)]
    [DataRow(EditorMode.Lighting, false, CameraPreviewType.None, true)]
    [DataRow(EditorMode.Lighting, true, CameraPreviewType.None, false)]
    [DataRow(EditorMode.Lighting, false, CameraPreviewType.Static, false)]
    public void TheMessageShowsOnlyWhenTheFogIsSwitchedOnWhereItIsNotSeen(EditorMode mode, bool flies, CameraPreviewType preview, bool shows) => StaUiThread.Run(() =>
    {
        using var workspace = Workspace.Create(TRVersion.Game.TombEngine);
        workspace.Modes.SwitchMode(mode);
        workspace.Get<IViewportService>().SetFlyMode(flies);
        workspace.Get<IViewportService>().SetCameraPreview(preview);
        workspace.Settings.SetAsync(ViewportSettings.ShowDistanceFog, false).Wait();

        var log = new MessageLog(workspace);
        var command = HostedCommands.GetCommand("ShowDistanceFog", workspace.Get<ILevelSessionHost>());

        command.Execute(null);
        Assert.IsTrue(workspace.Settings.Get(ViewportSettings.ShowDistanceFog));
        string[] texts = [.. log.OfType<NotificationPostedMessage>().Select(static message => message.Text)];
        Assert.AreEqual(shows ? 1 : 0, texts.Length);

        if (shows)
            StringAssert.Contains(texts[0], "only shown in lighting mode");

        // Switching it off says nothing.
        command.Execute(null);
        Assert.IsFalse(workspace.Settings.Get(ViewportSettings.ShowDistanceFog));
        Assert.AreEqual(texts.Length, log.OfType<NotificationPostedMessage>().Count());
    });
}
