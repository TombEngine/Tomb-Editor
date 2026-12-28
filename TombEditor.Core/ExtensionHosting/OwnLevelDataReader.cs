using Nickelony.Toolkit.AsyncCoordination.Threading;
using System.Linq;
using TombEditor.Extensions;
using TombEditor.Sessions;
using TombLib.Extensions.GameData;
using TombLib.Extensions.Hosting;
using TombLib.LevelData;
using TombLib.Workbench.Threading;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Reads what one extension keeps in the open level.
/// </summary>
/// <param name="extension">The extension.</param>
/// <param name="sessions">Gives the open level.</param>
/// <param name="ids">Names the rooms and the objects.</param>
/// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to work on the thread of the caller.</param>
public sealed class OwnLevelDataReader(ExtensionManifest extension, ILevelSessionHost sessions, LevelIds ids, IUiDispatcher? dispatcher = null) : IOwnLevelData
{
    /// <inheritdoc />
    public OwnLevelData? Read()
    {
        OwnLevelData? data = null;

        dispatcher.RunOnUiThread(() => data = sessions.Current is { } session ? Read(session.Level) : null);

        return data;
    }

    private OwnLevelData? Read(Level level)
    {
        if (OwnData.Get(level.ExtensionParts, extension) is not { } data || level.ExtensionParts.Find(extension.Id) is not { } part)
            return null;

        var references = new LevelReferences(level);

        return new OwnLevelData(data)
        {
            Rooms = [.. references.FindRooms(part).Select(room => room is null ? (RoomId?)null : ids.GetId(room))],
            Objects = [.. references.FindObjects(part).Select(instance => instance is null ? (ObjectId?)null : ids.GetId(instance))]
        };
    }
}
