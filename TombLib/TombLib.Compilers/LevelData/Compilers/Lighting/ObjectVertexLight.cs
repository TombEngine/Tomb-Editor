#nullable enable

using System;
using System.Numerics;
using TombLib.LevelData.Compilers.Geometry;
using TombLib.LevelData.Lighting.Objects;
using TombLib.Wad;

namespace TombLib.LevelData.Compilers.Lighting;

/// <summary>
/// The light that the compiler of a level gives each vertex of an object that it makes a part of the room, for a view of the level that is not compiled. 1.0 shows a texture as it is.
/// </summary>
/// <remarks>
/// It reads the room and the object while it calculates, and changes nothing in them. What it calculates is only the light of the moment in which it was made while a new one is the
/// same (<see cref="IsSameAs"/>). The vertices are neither matched with other rooms at portals nor joined with vertices of the room itself or of its other objects.
/// </remarks>
public abstract class ObjectVertexLight : VertexLight
{
    private readonly Source _source;
    private readonly LevelSettings _settings;
    private readonly ClassicShadeColorRules? _classicRules;

    private protected ObjectVertexLight(PositionBasedObjectInstance instance, Source source)
    {
        Room = instance.Room;
        _source = source;
        _settings = Room.Level.Settings;
        _classicRules = CompilerChoice.UsesTombEngineCompiler(_settings) ? null : ClassicShadeColorRules.For(_settings);
    }

    private protected Room Room { get; }

    private protected bool IsTombEngine => _classicRules is null;

    /// <summary>Gives the light of a static mesh when the compiler merges it into its room, and <see langword="null"/> when the game lights it.</summary>
    /// <param name="instance">The static mesh, in a room.</param>
    /// <param name="mesh">Its mesh.</param>
    /// <param name="roomLight">The light of the room as it is now.</param>
    public static ObjectVertexLight? OfStatic(StaticInstance instance, WadMesh mesh, RoomLightState roomLight)
    {
        LevelSettings settings = instance.Room.Level.Settings;

        return !settings.FastMode && settings.GetStaticMergeEntry(instance.WadObjectId) is { } merge ? new MergedStaticVertexLight(instance, mesh, merge, roomLight) : null;
    }

    /// <summary>Gives the light of imported geometry that gets the light of the room lights, and <see langword="null"/> for every other lighting model.</summary>
    /// <param name="instance">The geometry, in a room.</param>
    /// <param name="model">Its model.</param>
    /// <param name="roomLight">The light of the room as it is now.</param>
    public static ObjectVertexLight? OfImported(ImportedGeometryInstance instance, ImportedGeometry.Model model, RoomLightState roomLight)
        => instance.LightingModel == ImportedGeometryLightingModel.CalculateFromLightsInRoom ? new ImportedVertexLight(instance, model, roomLight) : null;

    /// <inheritdoc/>
    public override bool IsSameAs(VertexLight other)
        => other is ObjectVertexLight light && _source == light._source;

    // Gives the light as the format of the level keeps it.
    private protected Vector3 ToWritten(Vector3 light)
        => _classicRules is null ? light : _classicRules.ToLight(_classicRules.Read(ClassicRoomGeometryRules.Instance.CreateVertex(Room, default, light, 0)));

    // Tells whether another light is of the same object at the same place.
    private protected bool HasSamePlace(ObjectVertexLight other)
        => ReferenceEquals(_source.Model, other._source.Model) && _source.Transform == other._source.Transform && Room.WorldPos == other.Room.WorldPos;

    /// <summary>Everything that the light of the vertices of an object depends on.</summary>
    private protected readonly record struct Source(object Model, Matrix4x4 Transform, Vector3 Color, RoomLightState RoomLight, TRVersion.Game Version, bool Room32BitLighting,
        bool TintAsAmbient, bool ClearShades, bool InterpretShadesAsEffect, bool SharpEdges)
    {
        public static Source Of(PositionBasedObjectInstance instance, object model, Matrix4x4 transform, Vector3 color, RoomLightState roomLight, AutoStaticMeshMergeEntry? merge)
        {
            LevelSettings settings = instance.Room.Level.Settings;

            return new Source(model, transform, color, roomLight, settings.GameVersion, settings.Room32BitLighting,
                merge?.TintAsAmbient == true, merge?.ClearShades == true, merge?.InterpretShadesAsEffect == true, (instance as ImportedGeometryInstance)?.SharpEdges == true);
        }
    }
}
