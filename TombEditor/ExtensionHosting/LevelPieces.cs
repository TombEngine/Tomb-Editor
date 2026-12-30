#nullable enable

using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombEditor.Commands.CopyPaste;
using TombEditor.Extensions;
using TombEditor.Sessions;
using TombLib;
using TombLib.Extensions;
using TombLib.LevelData;
using TombLib.LevelData.Texturing;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Workbench.Threading;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Copies pieces of the open level for the extensions, with what the clipboard of the editor copies.
/// </summary>
/// <param name="sessions">Gives the open level.</param>
/// <param name="clipboard">Copies objects.</param>
/// <param name="ids">Numbers the rooms and the objects.</param>
/// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to work on the thread of the caller.</param>
internal sealed class LevelPieces(ILevelSessionHost sessions, ICurrent<LevelClipboard> clipboard, LevelIds ids, IUiDispatcher? dispatcher = null) : ILevelPieces
{
    /// <inheritdoc />
    public Task<LevelPiece> CopyObjectsAsync(IReadOnlyCollection<ObjectId> objects, CancellationToken cancellationToken = default)
        => CallAsync(level =>
        {
            Dictionary<ObjectId, ObjectInstance> known = level.ExistingRooms.SelectMany(static room => room.AnyObjects).Distinct().ToDictionary(ids.GetId);
            PositionBasedObjectInstance[] copied = [.. objects.Distinct().Select(id => known.GetValueOrDefault(id) switch
            {
                null => throw new ArgumentException($"The level does not have {id}.", nameof(objects)),
                PositionBasedObjectInstance instance => instance,
                _ => throw new ArgumentException($"{id} cannot be in a piece.", nameof(objects))
            })];

            if (copied.Select(static instance => instance.Room).Distinct().Count() != 1)
                throw new ArgumentException("The objects of a piece are in one room.", nameof(objects));

            ObjectClipboardData data = clipboard.Value.Copy(copied is [var single] ? single : new ObjectGroup(copied));

            var needs = new PieceNeeds
            {
                Slots = [.. copied.Select(LevelReader.GetSlot).OfType<WadSlot>().Distinct()],
                Models = [.. copied.OfType<ImportedGeometryInstance>().Select(static instance => instance.Model?.Info.Path).Where(static path => !string.IsNullOrEmpty(path))
                    .Select(path => level.Settings.MakeAbsolute(path)).Distinct()]
            };

            return LevelPiece.Create(level.Settings.GameVersion.ToString(), 0, 0, needs, ClipboardHelper.ToBytes(data));
        }, cancellationToken);

    /// <inheritdoc />
    public Task<LevelPiece> CopySectorsAsync(RoomId room, SectorArea sectors, CancellationToken cancellationToken = default)
        => CallAsync(level =>
        {
            Room source = level.ExistingRooms.FirstOrDefault(instance => ids.GetId(instance) == room) ?? throw new ArgumentException($"The level does not have {room}.", nameof(room));

            if (sectors.X < 0 || sectors.Z < 0 || sectors.Width < 1 || sectors.Length < 1
                || sectors.X > source.NumXSectors - sectors.Width || sectors.Z > source.NumZSectors - sectors.Length)
            {
                throw new ArgumentException("Some of the sectors are outside of the room.", nameof(sectors));
            }

            var area = new RectangleInt2(sectors.X, sectors.Z, sectors.X + sectors.Width - 1, sectors.Z + sectors.Length - 1);
            var textures = new HashSet<string>();

            for (int x = area.X0; x <= area.X1; x++)
            {
                for (int z = area.Y0; z <= area.Y1; z++)
                {
                    Sector sector = source.Sectors[x, z];

                    foreach (TextureArea texture in sector.GetFaceTextures().Values.Concat(sector.Looks.AddedFaces.SelectMany(static group => group.Textures)))
                    {
                        if (texture.Texture?.Image.FileName is { Length: > 0 } file)
                            textures.Add(file);
                    }
                }
            }

            return LevelPiece.Create(level.Settings.GameVersion.ToString(), sectors.Width, sectors.Length, new PieceNeeds { Textures = [.. textures] }, ClipboardHelper.ToBytes(new SectorsClipboardData(source, area)));
        }, cancellationToken);

    /// <inheritdoc />
    public Task<PieceNeeds> FindMissingAsync(LevelPiece piece, CancellationToken cancellationToken = default)
        => CallAsync(level => FindMissing(level.Settings, piece.Needs), cancellationToken);

    private static PieceNeeds FindMissing(LevelSettings settings, PieceNeeds needs)
    {
        // As a paste finds them.
        HashSet<string?> textures = [.. settings.Textures.Select(static texture => texture.Image.FileName)];

        return new PieceNeeds
        {
            Slots = [.. needs.Slots.Where(slot => !HasSlot(settings, slot))],
            Textures = [.. needs.Textures.Where(file => !textures.Contains(file))],
            Models = [.. needs.Models.Where(file => !File.Exists(file) && !settings.ImportedGeometries.Exists(geometry => settings.MakeAbsolute(geometry.Info.Path) == file && geometry.LoadException is null))]
        };
    }

    private static bool HasSlot(LevelSettings settings, WadSlot slot) => slot.Kind switch
    {
        WadObjectKind.Moveable => settings.WadTryGetMoveable(new WadMoveableId(slot.Number)) is not null,
        WadObjectKind.Static => settings.WadTryGetStatic(new WadStaticId(slot.Number)) is not null,
        WadObjectKind.SpriteSequence => settings.WadGetAllSpriteSequences().ContainsKey(new WadSpriteSequenceId(slot.Number)),
        _ => false
    };

    private Task<T> CallAsync<T>(Func<Level, T> call, CancellationToken cancellationToken)
        => dispatcher.RunOnUiThreadAsync(() => call(sessions.Current?.Level ?? throw new InvalidOperationException("No level is open.")), cancellationToken);
}
