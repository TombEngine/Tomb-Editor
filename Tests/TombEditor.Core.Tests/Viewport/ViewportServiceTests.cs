using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using TombEditor.Composition;
using TombEditor.Sessions;
using TombEditor.Viewport;
using TombLib.LevelData;

namespace TombEditor.Tests.Viewport;

/// <summary>
/// The state of the 3D view (the fly mode, the camera preview and the hidden selection): one message per change and none for an equal value, and one service for the program
/// that a new level does not reset.
/// </summary>
[TestClass]
public sealed class ViewportServiceTests
{
    [TestMethod]
    public void EveryChangeIsAnnouncedOnce_AndAnEqualValueSendsNothing()
    {
        using var rig = new Rig();
        List<object> messages = rig.RecordAll();

        rig.Viewport.SetFlyMode(false);
        rig.Viewport.SetFlyMode(true);
        rig.Viewport.SetFlyMode(true);
        rig.Viewport.SetCameraPreview(CameraPreviewType.None);
        rig.Viewport.SetCameraPreview(CameraPreviewType.Static);
        rig.Viewport.SetCameraPreview(CameraPreviewType.Static);
        rig.Viewport.HideSelection(false);
        rig.Viewport.HideSelection(true);
        rig.Viewport.HideSelection(true);
        rig.Viewport.SetFlyMode(false);

        CollectionAssert.AreEqual(
            new object[]
            {
                new FlyModeChangedMessage(false, true),
                new CameraPreviewChangedMessage(CameraPreviewType.None, CameraPreviewType.Static),
                new SelectionHiddenChangedMessage(false, true),
                new FlyModeChangedMessage(true, false)
            },
            messages);
        Assert.IsFalse(rig.Viewport.FlyMode);
        Assert.AreEqual(CameraPreviewType.Static, rig.Viewport.CameraPreview);
        Assert.IsTrue(rig.Viewport.SelectionHidden);
    }

    [TestMethod]
    public void OneServiceServesTheProgram_AndANewLevelKeepsItsState()
    {
        using var rig = new Rig();

        rig.Viewport.SetCameraPreview(CameraPreviewType.Static);

        LevelSession session = rig.Host.Open(Level.CreateSimpleLevel());

        Assert.AreSame(rig.Viewport, session.Services.GetRequiredService<IViewportService>());
        Assert.AreEqual(CameraPreviewType.Static, rig.Viewport.CameraPreview, "The 3D view ends its preview itself when it hears of the new level.");
    }

    // The service as the program registers it, with the level session host (scope validation on) and a level open.
    private sealed class Rig : IDisposable
    {
        private readonly ServiceProvider _services;

        public Rig()
        {
            _services = new ServiceCollection().AddTombEditorMessenger().AddLevelSessionServices().AddTombEditorViewport()
                .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
            Host = _services.GetRequiredService<ILevelSessionHost>();
            Viewport = _services.GetRequiredService<IViewportService>();
            _ = Host.Open(Level.CreateSimpleLevel());
        }

        public ILevelSessionHost Host { get; }

        public IViewportService Viewport { get; }

        // Records the messages of the service, in the order in which they are sent.
        public List<object> RecordAll()
        {
            var messages = new List<object>();
            var messenger = _services.GetRequiredService<IMessenger>();

            messenger.Register<List<object>, FlyModeChangedMessage>(messages, static (log, message) => log.Add(message));
            messenger.Register<List<object>, CameraPreviewChangedMessage>(messages, static (log, message) => log.Add(message));
            messenger.Register<List<object>, SelectionHiddenChangedMessage>(messages, static (log, message) => log.Add(message));

            return messages;
        }

        public void Dispose()
            => _services.Dispose();
    }
}
