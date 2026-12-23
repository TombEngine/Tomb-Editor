using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Modes;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib.LevelData;

namespace TombEditor.Documents;

/// <summary>
/// Makes a level the open level of the editor (<see cref="ILevelOpener"/>) over the level session host of the program.
/// </summary>
/// <param name="sessions">The level session host, which opens a session for the level.</param>
/// <param name="modes">The mode service, whose action ends before the level changes: the action belongs to the program, which outlives the level.</param>
/// <param name="messenger">The messenger of the editor, on which the open level is announced.</param>
public sealed class LevelOpener(ILevelSessionHost sessions, IModeService modes, IMessenger messenger) : ILevelOpener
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

        messenger.Send(new LevelOpenedMessage(previousLevel, previousRooms, session));

        // Last, because the announcements of the new level report changes of it.
        session.Services.GetRequiredService<ILevelDocument>().MarkSaved();

        return session;
    }

    // A level needs a room to select. The room takes the default ambient light of the level that was open, or of the new level when none was.
    private static void AddRoomWhenEmpty(Level level, Level? previousLevel)
    {
        if (level.Rooms.Any(static room => room is not null))
            return;

        level.Rooms[0] = new Room(level, Room.DefaultRoomDimensions, Room.DefaultRoomDimensions, (previousLevel ?? level).Settings.DefaultAmbientLight, "Room 0");
    }
}
