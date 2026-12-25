using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System.Runtime.CompilerServices;
using TombEditor.Commands.Objects;
using TombEditor.Composition;
using TombEditor.Documents;
using TombEditor.LevelResources;
using TombEditor.Notifications;
using TombEditor.Objects;
using TombEditor.Rooms;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombEditor.Tests.Infrastructure;
using TombEditor.Texturing;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The classes that edit objects, textures and the resources of a level take the services they use, so a level session is enough to run them: no editor is made here.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class ObjectAndResourceEditsWithoutEditorTests
{
    [TestMethod]
    public void EachClassIsMadeByALevelSessionAlone()
    {
        IServiceCollection edits = new ServiceCollection().AddTombEditorObjects().AddTombEditorTexturing().AddTombEditorLevelResources();

        using ServiceProvider provider = CreateProvider();
        LevelSession session = provider.GetRequiredService<ILevelOpener>().Open(Level.CreateSimpleLevel());

        CollectionAssert.IsSubsetOf(
            new[] { typeof(ObjectTransforms), typeof(ObjectPropertyEdit), typeof(FaceTexturing), typeof(ResourceReplacement) },
            edits.Select(static service => service.ServiceType).ToArray(),
            "The registrations are read.");

        foreach (ServiceDescriptor service in edits)
            Assert.IsNotNull(session.Services.GetRequiredService(service.ServiceType), service.ServiceType.Name);
    }

    [TestMethod]
    public void AnObjectIsDeletedWithTheTriggerThatPointsAtItAndComesBackWithAnUndo()
    {
        using ServiceProvider provider = CreateProvider();
        Level level = Level.CreateSimpleLevel();
        Room room = level.Rooms[0];
        LevelSession session = provider.GetRequiredService<ILevelOpener>().Open(level);
        var camera = new CameraInstance { Position = room.GetLocalCenter() };
        var trigger = new TriggerInstance(new RectangleInt2(2, 2, 2, 2)) { TargetType = TriggerTargetType.Camera, Target = camera };
        var changes = new List<ObjectChangedMessage>();
        var messages = new List<string>();

        room.AddObject(level, camera);
        room.AddObject(level, trigger);

        provider.GetRequiredService<IMessenger>().Register<ObjectChangedMessage>(this, (_, change) => changes.Add(change));
        provider.GetRequiredService<IMessenger>().Register<NotificationPostedMessage>(this, (_, message) => messages.Add(message.Text));

        var selection = session.Services.GetRequiredService<ISelectionService>();

        selection.SelectObject(camera);
        session.Services.GetRequiredService<ObjectDeletion>().Delete([camera]);

        Assert.IsNull(camera.Room);
        Assert.AreEqual(0, room.Triggers.Count());
        Assert.IsNull(selection.Object);
        Assert.AreSame(camera, changes.Single(static change => change.ChangeType == ObjectChangeType.Remove).Object);
        CollectionAssert.AreEqual(new[] { "The delete also removed 1 trigger that pointed at it." }, messages);

        session.Services.GetRequiredService<EditorUndoManager>().Undo();

        Assert.AreSame(room, camera.Room);
        Assert.AreEqual(1, room.Triggers.Count());
    }

    private static ServiceProvider CreateProvider()
    {
        var services = new ServiceCollection();

        services.AddSingleton(TestSettings.Quiet());

        // No test here builds the geometry of a room again, so nothing that the rebuild uses is needed.
        services.AddScoped(static _ => (RoomRebuild)RuntimeHelpers.GetUninitializedObject(typeof(RoomRebuild)));
        services.AddTombEditorState();

        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
    }
}
