#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;
using TombLib.LevelData.AddedFaces;
using TombLib.LevelData.Compilers.TombEngine;

namespace TombLib.LevelData.Compilers.Lighting;

/// <summary>
/// The light of the rooms of a level at their portals as the game shows it, for a view of the level that is not compiled: the colors that the compiler of the level gives the
/// vertices that rooms share there (<see cref="PortalShadeMatcher{TColor}"/>). It reads the rooms and changes nothing in them.
/// </summary>
/// <remarks>
/// It keeps what it worked out, so whoever changes the level has to say what is old (<see cref="Invalidate"/>, <see cref="InvalidateLight"/>). Only the own geometry of the
/// rooms takes part. A compiler also matches the vertices of imported geometry, and of static meshes that it merges into a room, where they lie on a portal.
/// </remarks>
public abstract class PortalLight
{
    private readonly LevelSettings _settings;
    private readonly Options _options;

    private protected PortalLight(LevelSettings settings)
    {
        _settings = settings;
        _options = Options.Of(settings);
    }

    /// <summary>Makes the light for the engine of a level.</summary>
    /// <param name="level">The level.</param>
    /// <param name="colorsOf">
    /// Gives the light of each vertex of the faces of a room before it is matched, or <see langword="null"/> for <see cref="RoomFaces.Colors"/>. It is asked again for each room that meets
    /// another one, and has to give the same light until that is called old.
    /// </param>
    /// <param name="addedColorsOf">Gives the light of each corner of the added faces of a room in the same way, or <see langword="null"/> for <see cref="AddedRoomFaces.Colors"/>.</param>
    public static PortalLight For(Level level, Func<Room, IReadOnlyList<Vector3>>? colorsOf = null, Func<Room, IReadOnlyList<Vector3>>? addedColorsOf = null)
    {
        colorsOf ??= static room => room.Drawn.Colors;
        addedColorsOf ??= static room => room.Added?.Colors ?? [];

        return CompilerChoice.UsesTombEngineCompiler(level.Settings)
            ? new CompilerPortalLight<TombEngineVertex, Vector3>(level, new TombEnginePortalLightRules(), colorsOf, addedColorsOf)
            : new CompilerPortalLight<tr_room_vertex, uint>(level, new ClassicPortalLightRules(level.Settings), colorsOf, addedColorsOf);
    }

    /// <summary>Tells whether the light still belongs to a level: whether the level has the settings that decide the colors as they were when the light was made.</summary>
    /// <param name="level">The level.</param>
    public bool IsOf(Level level)
        => ReferenceEquals(level.Settings, _settings) && Options.Of(level.Settings) == _options;

    /// <summary>
    /// Gets the light of each vertex of the faces of a room, in the order of <see cref="RoomFaces.Colors"/>, with the colors of the compiler at the portals. It is the
    /// list with the light before that itself when the compiler matches nothing in the room.
    /// </summary>
    /// <param name="room">A room of the level, with its geometry built and lit.</param>
    public abstract IReadOnlyList<Vector3> GetColors(Room room);

    /// <summary>
    /// Gets the light of each corner of the added faces of a room, in the order of <see cref="AddedRoomFaces.Colors"/>, with what the colors of the compiler at the portals change in it. It is the
    /// list with the light before that itself when the compiler matches nothing in the room.
    /// </summary>
    /// <param name="room">A room of the level that has added faces (<see cref="Room.Added"/>), with its geometry built and lit.</param>
    public abstract IReadOnlyList<Vector3> GetAddedColors(Room room);

    /// <summary>
    /// Works the portals of a room out again when something that they depend on was called old, which can be a room beyond them, and tells whether a color changed since then.
    /// </summary>
    /// <param name="room">A room of the level, with its geometry built and lit.</param>
    /// <returns><see langword="true"/> when <see cref="GetColors"/> and <see cref="GetAddedColors"/> give other colors at the portals than before the change.</returns>
    public abstract bool Refresh(Room room);

    /// <summary>Marks what is known of a room as old: its faces, its portals, its place or its properties changed.</summary>
    /// <param name="room">The room.</param>
    public abstract void Invalidate(Room room);

    /// <summary>Marks the light of a room as old. Nothing else in it changed.</summary>
    /// <param name="room">The room.</param>
    public abstract void InvalidateLight(Room room);

    /// <summary>The settings of a level that decide the colors at portals.</summary>
    private readonly record struct Options(TRVersion.Game Version, bool FastMode, bool Room32BitLighting, bool RearrangeVerticalRooms)
    {
        public static Options Of(LevelSettings settings)
            => new(settings.GameVersion, settings.FastMode, settings.Room32BitLighting, settings.RearrangeVerticalRooms);
    }
}
