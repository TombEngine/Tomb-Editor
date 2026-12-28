#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading;
using TombLib.LevelData.Engines;
using TombLib.Utils;
using TombLib.Wad;

namespace TombLib.LevelData.Lighting.Objects;

/// <summary>The light of an object that the game lights while it runs: a moveable, or a static mesh in the engines that light those.</summary>
public sealed class GameVertexLight : VertexLight
{
    private readonly LitModel _model;
    private readonly Matrix4x4 _transform;
    private readonly Matrix4x4 _rotation;
    private readonly Vector3 _tint;
    private readonly ObjectPlace _place;

    // In TombEngine the tint and the colors of the vertices change the light of a mesh that is lit by normals too.
    private readonly bool _mixesColors;

    private readonly Lazy<GameLight[]> _chosen;
    private readonly Lazy<IMeshLight[]> _meshLights;

    // Another state of the room that gives the object the same light is remembered, so the lights are chosen only once for it.
    private RoomGameLights _roomLights;

    private GameVertexLight(Matrix4x4 transform, Matrix4x4 rotation, Vector3 center, WadMoveableId? moveable, Vector3 tint, LitModel model, RoomGameLights roomLights, EngineSpec engine)
    {
        _model = model;
        _transform = transform;
        _rotation = rotation;
        _tint = tint;
        _place = new ObjectPlace(_transform.Translation, center, moveable);
        _mixesColors = engine.Objects.MixesTintWithRoomLight;
        _roomLights = roomLights;
        _chosen = new Lazy<GameLight[]>(() => roomLights.Lighting.Choose(roomLights.Lights, _place), LazyThreadSafetyMode.ExecutionAndPublication);
        _meshLights = new Lazy<IMeshLight[]>(() => [.. model.Parts.Select(part =>
            roomLights.Lighting.OfMesh(roomLights.AmbientLight, _chosen.Value, _place, Vector3.Transform(part.Transform.Translation, _transform)))], LazyThreadSafetyMode.ExecutionAndPublication);
    }

    /// <inheritdoc/>
    public override int VertexCount => _model.VertexCount;

    /// <summary>Gives the light of a moveable, and <see langword="null"/> when the game shows it in its tint and the ambient light alone.</summary>
    /// <param name="instance">The moveable, in a room.</param>
    /// <param name="model">Its meshes.</param>
    /// <param name="roomLights">The lights for its room.</param>
    public static GameVertexLight? OfMoveable(MoveableInstance instance, LitModel model, RoomGameLights roomLights)
    {
        EngineSpec engine = instance.Room.Level.Settings.Engine;

        // The classic games have one field for the tint and for the wish to be lit by the room.
        if (!engine.Objects.MixesTintWithRoomLight && instance.Color != Vector3.One && instance.CanBeColored())
            return null;

        return new GameVertexLight(instance.GameObjectMatrix, instance.GameRotationMatrix, instance.GetGameLightCenter(model.Center), instance.WadObjectId, instance.Color, model, roomLights, engine);
    }

    /// <summary>Gives the light of a static mesh, and <see langword="null"/> when the game does not light it.</summary>
    /// <param name="instance">The static mesh, in a room. It is not merged.</param>
    /// <param name="model">Its mesh.</param>
    /// <param name="roomLights">The lights for its room.</param>
    public static GameVertexLight? OfStatic(StaticInstance instance, LitModel model, RoomGameLights roomLights)
        => roomLights.Lighting.LightsStaticMeshes && model.Parts.Any(static part => part.IsLitByNormals)
            ? new GameVertexLight(instance.ObjectMatrix, instance.RotationMatrix, Vector3.Transform(model.Center, instance.ObjectMatrix), null, instance.Color, model, roomLights, instance.Room.Level.Settings.Engine)
            : null;

    /// <inheritdoc/>
    public override bool IsSameAs(VertexLight other)
    {
        if (other is not GameVertexLight light || !ReferenceEquals(_model, light._model) || _transform != light._transform || _place.Center != light._place.Center || _tint != light._tint || _mixesColors != light._mixesColors)
            return false;

        if (ReferenceEquals(_roomLights, light._roomLights))
            return true;

        if (_roomLights.AmbientLight != light._roomLights.AmbientLight || !ReferenceEquals(_roomLights.Lighting, light._roomLights.Lighting)
            || !_chosen.Value.AsSpan().SequenceEqual(light._chosen.Value))
        {
            return false;
        }

        _roomLights = light._roomLights;
        return true;
    }

    /// <inheritdoc/>
    public override void Calculate(int start, Span<Vector3> light)
    {
        int first = 0;

        for (int i = 0; i < _model.Parts.Count; i++)
        {
            LitModel.Part part = _model.Parts[i];
            int count = part.Mesh.VertexPositions.Count;
            int from = Math.Max(start, first);
            int to = Math.Min(start + light.Length, first + count);

            if (from < to)
                Calculate(part, _meshLights.Value[i], from - first, light[(from - start)..(to - start)]);

            first += count;
        }
    }

    private void Calculate(LitModel.Part part, IMeshLight meshLight, int start, Span<Vector3> light)
    {
        Matrix4x4 rotation = part.Transform * _rotation;

        for (int i = 0; i < light.Length; i++)
        {
            int vertex = start + i;

            if (!part.IsLitByNormals)
            {
                light[i] = _tint * ColorOf(part.Mesh, vertex);
                continue;
            }

            Vector3 position = Vector3.Transform(Vector3.Transform(part.Mesh.VertexPositions[vertex], part.Transform), _transform);
            Vector3 normal = Vector3.TransformNormal(part.Normals[vertex], rotation);

            light[i] = meshLight.At(position, normal == Vector3.Zero ? normal : Vector3.Normalize(normal));

            if (_mixesColors)
                light[i] *= _tint * ColorOf(part.Mesh, vertex);
        }
    }

    // The classic games have a brightness for each vertex and no color.
    private Vector3 ColorOf(WadMesh mesh, int vertex)
    {
        if (!mesh.HasColors)
            return Vector3.One;

        Vector3 color = mesh.VertexColors[vertex];
        return _mixesColors ? color : new Vector3(color.GetLuma());
    }
}
