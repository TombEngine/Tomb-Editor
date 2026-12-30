using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using TombEditor.Composition;
using TombEditor.Documents;
using TombEditor.Rooms;
using TombEditor.SectorEditing;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombEditor.Tests.Infrastructure;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The classes that edit rooms, sectors, triggers and lights take the services they use, so a level session is enough to run them.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class EditClassesOverASessionTests
{
    [TestMethod]
    public void EachClassIsMadeByALevelSessionAlone()
    {
        IServiceCollection edits = new ServiceCollection().AddTombEditorRooms().AddTombEditorSectorEditing().AddTombEditorTriggers().AddTombEditorLights();

        using ServiceProvider provider = CreateProvider();
        LevelSession session = provider.GetRequiredService<ILevelOpener>().Open(Level.CreateSimpleLevel());

        Assert.IsTrue(edits.Any(static service => service.ServiceType == typeof(SectorGestures)), "The registrations are read.");

        foreach (ServiceDescriptor service in edits)
            Assert.IsNotNull(session.Services.GetRequiredService(service.ServiceType), service.ServiceType.Name);
    }

    [TestMethod]
    public void ARoomIsDeletedWithItsPortalAndComesBackWithAnUndo()
    {
        using ServiceProvider provider = CreateProvider();
        Level level = Level.CreateSimpleLevel();
        Room below = level.Rooms[0];
        var above = new Room(level, below.NumXSectors, below.NumZSectors, level.Settings.DefaultAmbientLight) { Position = below.Position + new VectorInt3(0, below.GetHighestCorner(), 0) };

        level.Rooms[1] = above;

        LevelSession session = provider.GetRequiredService<ILevelOpener>().Open(level);
        var shown = new List<Room>();
        int lists = 0;

        provider.GetRequiredService<IMessenger>().Register<RoomListChangedMessage>(this, (_, _) => lists++);
        provider.GetRequiredService<IMessenger>().Register<RoomGeometryChangedMessage>(this, (_, change) => shown.Add(change.Room));

        session.Services.GetRequiredService<RoomPortals>().Create(below, new RectangleInt2(2, 2, 3, 3), PortalDirection.Ceiling, above);

        Assert.AreEqual(1, below.Portals.Count());
        Assert.AreEqual(1, above.Portals.Count());

        session.Services.GetRequiredService<ISelectionService>().SelectRooms([above]);
        session.Services.GetRequiredService<RoomDeletion>().Delete([above]);

        Assert.IsNull(level.Rooms[1]);
        Assert.AreEqual(0, below.Portals.Count());
        Assert.AreSame(below, session.Services.GetRequiredService<ISelectionService>().Room);
        Assert.AreEqual(1, lists);
        CollectionAssert.AreEqual(new[] { below }, shown);

        session.Services.GetRequiredService<EditorUndoManager>().Undo();

        Assert.IsNotNull(level.Rooms[1]);
        Assert.AreEqual(1, below.Portals.Count());
    }

    private static ServiceProvider CreateProvider()
    {
        var services = new ServiceCollection();

        services.AddSingleton(TestSettings.Quiet());
        services.AddLocatedDialogServices().AddTombEditorState();

        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
    }
}
