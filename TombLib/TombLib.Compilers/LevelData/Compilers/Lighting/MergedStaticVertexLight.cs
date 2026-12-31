#nullable enable

using System;
using System.Numerics;
using TombLib.Utils;
using TombLib.Wad;

namespace TombLib.LevelData.Compilers.Lighting;

/// <summary>The light of a static mesh that is merged into its room.</summary>
internal sealed class MergedStaticVertexLight : ObjectVertexLight
{
    private readonly StaticInstance _instance;
    private readonly WadMesh _mesh;
    private readonly AutoStaticMeshMergeEntry _merge;
    private readonly Matrix4x4 _transform;
    private readonly Matrix4x4 _rotation;
    private readonly bool _hasVertexEffects;

    public MergedStaticVertexLight(StaticInstance instance, WadMesh mesh, AutoStaticMeshMergeEntry merge, RoomLightState roomLight)
        : base(instance, Source.Of(instance, mesh, TransformOf(instance), instance.Color, roomLight, merge))
    {
        _instance = instance;
        _mesh = mesh;
        _merge = merge;
        _transform = TransformOf(instance);
        _rotation = instance.RotationMatrix;
        _hasVertexEffects = instance.Room.Level.Settings.Engine.Rooms.HasVertexEffects;
    }

    public override int VertexCount => _mesh.VertexPositions.Count;

    public override void Calculate(int start, Span<Vector3> light)
    {
        for (int i = 0; i < light.Length; i++)
        {
            int vertex = start + i;
            Vector3 position = MathC.HomogenousTransform(_mesh.VertexPositions[vertex], _transform);
            Vector3 normal = MathC.HomogenousTransform(_mesh.VertexNormals[vertex], _rotation);

            light[i] = ToWritten(IsTombEngine
                ? ObjectLight.OfTombEngineStatic(Room, _instance, _merge, ObjectLight.ShadeOfTombEngineStatic(_mesh, vertex, _merge), position, normal)
                : ObjectLight.OfClassicStatic(Room, _instance, _merge, ObjectLight.ShadeOfClassicStatic(_mesh, vertex, _merge, _hasVertexEffects), position, Vector3.Normalize(normal)));
        }
    }

    // The classic compiler does not scale a merged static mesh.
    private static Matrix4x4 TransformOf(StaticInstance instance)
    {
        Matrix4x4 transform = instance.RotationMatrix * Matrix4x4.CreateTranslation(instance.Position);
        return CompilerChoice.UsesTombEngineCompiler(instance.Room.Level.Settings) ? instance.ScaleMatrix * transform : transform;
    }
}
