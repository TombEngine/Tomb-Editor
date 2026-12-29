using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombEditor.Extensions;
using TombEditor.Sessions;
using TombLib.Extensions.Hosting;
using TombLib.LevelData;
using TombLib.LevelData.AddedFaces;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Reads the added faces of the open level for one extension.
/// </summary>
/// <param name="extension">The extension.</param>
/// <param name="sessions">Gives the open level.</param>
/// <param name="level">Knows the revision of the level.</param>
/// <param name="ids">Names the rooms.</param>
/// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to work on the thread of the caller.</param>
public sealed class AddedFacesReader(ExtensionManifest extension, ILevelSessionHost sessions, IOpenLevel level, LevelIds ids, IUiDispatcher? dispatcher = null) : ILevelAddedFaces
{
    /// <inheritdoc />
    public Task<RoomAddedFaces?> ReadAsync(RoomId room, CancellationToken cancellationToken = default)
    {
        if (cancellationToken.IsCancellationRequested)
            return Task.FromCanceled<RoomAddedFaces?>(cancellationToken);

        return dispatcher is null ? Task.FromResult(Read(room)) : dispatcher.InvokeAsync(() => Read(room), cancellationToken);
    }

    /// <summary>Turns a group into what extensions see.</summary>
    /// <param name="group">The group.</param>
    /// <param name="files">The textures of the level.</param>
    /// <returns>The added faces.</returns>
    public static AddedFaces Create(AddedFaceGroup group, LevelTextures files) => new(
        [.. group.Corners.Select(static corner => new AddedCorner(corner.Along, corner.Up) { OffsetX = corner.OffsetX, OffsetY = corner.OffsetY, OffsetZ = corner.OffsetZ, Color = corner.Color })],
        [.. group.Faces.Select((face, number) => new AddedFace(face[0], face[1], face[2], face.CornerCount == 4 ? face[3] : null) { Texture = files.Create(group.GetTexture(number)) })])
    {
        CoversFace = group.CoversFace,
        IsLitByRoom = group.IsLitByRoom,
        IsSmooth = group.IsSmooth
    };

    private RoomAddedFaces? Read(RoomId id)
    {
        if (sessions.Current?.Level is not { } open || open.ExistingRooms.FirstOrDefault(candidate => ids.GetId(candidate) == id) is not { } room)
            return null;

        var files = new LevelTextures(open.Settings);
        List<SectorAddedFaces> sectors = [];

        for (int x = 0; x < room.NumXSectors; x++)
        {
            for (int z = 0; z < room.NumZSectors; z++)
            {
                Sector sector = room.Sectors[x, z];

                foreach (AddedFaceGroup group in sector.Looks.AddedFaces)
                {
                    sectors.Add(new SectorAddedFaces(x, z, AddedFaceNames.GetName(sector, group.Target), Create(group, files))
                    {
                        Extension = group.ExtensionName.Length > 0 ? group.ExtensionName : group.ExtensionId,
                        IsOwn = string.Equals(group.ExtensionId, extension.Id, StringComparison.OrdinalIgnoreCase),
                        IsShown = AddedRoomFaces.IsShown(room, x, z, group)
                    });
                }
            }
        }

        return new RoomAddedFaces(id, level.Revision, sectors);
    }
}
