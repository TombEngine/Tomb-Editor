#nullable enable

using System;
using System.Numerics;
using TombLib.LevelData.Compilers.Geometry;
using TombLib.Wad;

namespace TombLib.LevelData.Compilers.Lighting;

/// <summary>
/// The light that the compiler of a level gives each vertex of an object that it makes a part of the room, for a view of the level that is not compiled. 1.0 shows a texture as it is.
/// </summary>
/// <remarks>
/// It reads the room and the object while it calculates, and changes nothing in them. What it calculates is only the light of the moment in which it was made while a new one is the
/// same (<see cref="IsSameAs"/>). The vertices are neither matched with other rooms at portals nor joined with vertices of the room itself or of its other objects.
/// </remarks>
public abstract class ObjectVertexLight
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

    /// <summary>
    /// Gets the number of vertices that have a light. The vertices of all meshes of imported geometry are counted one after another, and once more for the backs of faces when
    /// those have a light of their own (<see cref="BackStart"/>).
    /// </summary>
    public abstract int VertexCount { get; }

    /// <summary>Gets the number of the first vertex as the backs of double-sided faces have it, or 0 when the back of a face has the light of its front.</summary>
    public virtual int BackStart => 0;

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

    /// <summary>Tells whether another light of the same object was made while everything that the light depends on was the same.</summary>
    /// <param name="other">The other light.</param>
    public bool IsSameAs(ObjectVertexLight other)
        => _source == other._source;

    /// <summary>Calculates the light of vertices that follow one another. Several threads can do that at once. <see cref="Join"/> has to follow once all are calculated.</summary>
    /// <param name="start">The number of the first vertex.</param>
    /// <param name="light">Gets the light of the vertices.</param>
    public abstract void Calculate(int start, Span<Vector3> light);

    /// <summary>Gives the vertices that the compiler joins to one the same light.</summary>
    /// <param name="light">The calculated light of all vertices.</param>
    /// <param name="earlier">An earlier light of the same object, which can spare the search for these vertices.</param>
    public virtual void Join(Span<Vector3> light, ObjectVertexLight? earlier) { }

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
