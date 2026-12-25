using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Modes;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombEditor.Viewport;
using TombLib.LevelData;

namespace TombEditor.Documents;

/// <summary>
/// Makes a level the open level of the editor (<see cref="ILevelOpener"/>) over the level session host of the program.
/// </summary>
/// <param name="sessions">The level session host, which opens a session for the level.</param>
/// <param name="modes">The mode service, whose action ends before the level changes: the action belongs to the program, which outlives the level.</param>
/// <param name="camera">The requests to the camera of the 3D view, which frames the selected room of the new level.</param>
/// <param name="messenger">The messenger of the editor, on which the open level is announced.</param>
public sealed class LevelOpener(ILevelSessionHost sessions, IModeService modes, ICameraRequests camera, IMessenger messenger) : ILevelOpener
{
    /// <inheritdoc/>
    public LevelSession Open(Level level)
    {
        LevelSession? previous = sessions.Current;

        if (previous is not null && ReferenceEquals(previous.Level, level))
            return previous;

        Level? previousLevel = previous?.Level;

        AddRoomWhenEmpty(level, previousLevel);

        // The subscribers of the action still see the old level when it ends.
        modes.SetAction(null);

        IReadOnlyList<Room> previousRooms = previous?.Services.GetRequiredService<ISelectionService>().Rooms ?? [];
        LevelSession session = sessions.Open(level);

        var document = session.Services.GetRequiredService<ILevelDocument>();

        messenger.Send(new LevelOpenedMessage(previousLevel, previousRooms, session));
        AnnounceContent(session, document, previousRooms);

        // Last, because the announcements of the new level report changes of it.
        document.MarkSaved();

        return session;
    }

    // Announces what the new level brings, for the parts of the program that follow one of these and not the level: the selected room, the list of rooms, the lists of the resources
    // and the file. The camera frames the room before the resources are announced. The watcher of the level files watches the files of the level already.
    private void AnnounceContent(LevelSession session, ILevelDocument document, IReadOnlyList<Room> previousRooms)
    {
        IReadOnlyList<Room> rooms = session.Services.GetRequiredService<ISelectionService>().Rooms;

        messenger.SendThroughSession(new RoomSelectionChangedMessage(previousRooms, rooms), session);
        document.Announce(new RoomListChangedMessage());
        camera.ResetCamera(newCamera: true);
        document.Announce(new LoadedWadsChangedMessage(WatchFiles: false));
        document.Announce(new LoadedSoundCatalogsChangedMessage(WatchFiles: false));
        document.Announce(new LoadedTexturesChangedMessage(TextureToSelect: null, WatchFiles: false));
        document.Announce(new LoadedImportedGeometriesChangedMessage(WatchFiles: false));
        messenger.Send(new LevelFileNameChangedMessage());
    }

    // A level needs a room to select. The room takes the default ambient light of the level that was open, or of the new level when none was.
    private static void AddRoomWhenEmpty(Level level, Level? previousLevel)
    {
        if (level.Rooms.Any(static room => room is not null))
            return;

        level.Rooms[0] = new Room(level, Room.DefaultRoomDimensions, Room.DefaultRoomDimensions, (previousLevel ?? level).Settings.DefaultAmbientLight, "Room 0");
    }
}
