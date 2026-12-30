using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Extensions;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// What extensions read of a level beside its rooms and objects, and what those show of it: the files of the models and textures, and the names of the event sets. A change of the settings reaches many of these values
/// without a word about each, so <see cref="LevelChangeLog"/> compares two readings.
/// </summary>
/// <param name="level">The level.</param>
/// <param name="ids">Numbers the rooms.</param>
internal sealed class LevelReadings(Level level, LevelIds ids)
{
    private readonly LevelSetup _setup = LevelSetupValues.Read(level.Settings);
    private readonly LevelFile[] _files = [.. LevelReader.ReadFiles(level.Settings)];
    private readonly AnimatedTextureSet[] _animations = [.. level.Settings.AnimatedTextureSets.Select(static set => set.Clone())];
    private readonly RoomId[] _compiledRooms = [.. LevelReader.FindCompiledRooms(level).Select(ids.GetId)];
    private readonly Dictionary<Texture, string?> _textures = level.Settings.Textures.ToDictionary<LevelTexture, Texture, string?>(static texture => texture, texture => level.Settings.MakeAbsolute(texture.Path), ReferenceEqualityComparer.Instance);
    private readonly Dictionary<ImportedGeometry, string?> _models = new(ReferenceEqualityComparer.Instance);

    /// <summary>Gets what an object shows of something else in the level.</summary>
    /// <param name="instance">The object.</param>
    /// <returns>The file of its model or the name of its event set, or <see langword="null"/>.</returns>
    public string? GetSource(ObjectInstance instance)
    {
        if (instance is VolumeInstance volume)
            return volume.EventSet?.Name;

        if (instance is not ImportedGeometryInstance { Model: { } model })
            return null;

        // Many objects can show one model.
        if (!_models.TryGetValue(model, out string? file))
            _models.Add(model, file = level.Settings.MakeAbsolute(model.Info.Path));

        return file;
    }

    /// <summary>Gets the parts that differ from an older reading, with the rooms whose faces have a texture of another file now.</summary>
    /// <param name="before">The older reading.</param>
    /// <returns>The parts and the rooms.</returns>
    public (LevelParts Parts, IReadOnlyList<Room> Rooms) Compare(LevelReadings before)
    {
        LevelParts parts = LevelParts.None;
        HashSet<Texture?> replaced = new(_textures.Where(texture => before._textures.TryGetValue(texture.Key, out string? file) && file != texture.Value).Select(static texture => texture.Key), ReferenceEqualityComparer.Instance);
        Room[] rooms = replaced.Count > 0 ? [.. level.ExistingRooms.Where(room => Shows(room, replaced))] : [];

        if (rooms.Length > 0)
            parts |= LevelParts.FaceTextures;

        if (!LevelSetupValues.AreSame(_setup, before._setup))
            parts |= LevelParts.Settings;

        if (!_files.SequenceEqual(before._files))
            parts |= LevelParts.Files;

        if (!AnimatedTextureSet.AreSame(_animations, before._animations) || (replaced.Count > 0 && _animations.Any(set => set.Frames.Exists(frame => replaced.Contains(frame.Texture)))))
            parts |= LevelParts.AnimatedTextures;

        if (!_compiledRooms.SequenceEqual(before._compiledRooms))
            parts |= LevelParts.RoomList;

        return (parts, rooms);
    }

    // The added faces are taken from the sectors, because an extension also reads those that rest.
    private static bool Shows(Room room, HashSet<Texture?> textures)
        => room.Drawn.SortedFaces.Any(face => textures.Contains(room.Drawn.TextureOf(face).Texture))
            || room.Sectors.Cast<Sector>().Any(sector => sector.Looks.AddedFaces.Any(group => group.Textures.Any(texture => textures.Contains(texture.Texture))));
}
