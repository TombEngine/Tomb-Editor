#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib.LevelData.Compilers.Geometry;
using TombLib.LevelData.Lighting.Objects;
using TombLib.Utils;

namespace TombLib.LevelData.Compilers.Lighting;

/// <summary>The light of imported geometry that gets the light of the room lights.</summary>
internal sealed class ImportedVertexLight : ObjectVertexLight
{
    private readonly ImportedGeometryInstance _instance;
    private readonly ImportedGeometry.Model _model;
    private readonly Matrix4x4 _transform;
    private readonly Matrix4x4 _rotation;
    private readonly bool _isJoined;

    // For each vertex the first one at the same place, or null while nobody searched for them.
    private int[]? _firstAtPlace;

    public ImportedVertexLight(ImportedGeometryInstance instance, ImportedGeometry.Model model, RoomLightState roomLight)
        : base(instance, Source.Of(instance, model, TransformOf(instance), instance.Color, roomLight, merge: null))
    {
        _instance = instance;
        _model = model;
        _transform = TransformOf(instance);
        _rotation = instance.RotationMatrix;
        _isJoined = !IsTombEngine && !instance.SharpEdges;

        int count = model.Meshes.Sum(static mesh => mesh.Vertices.Count);

        // The classic compiler gives both sides of a face the same vertices.
        bool hasBacks = IsTombEngine && model.Meshes.Any(static mesh => mesh.Submeshes.Keys.Any(static material => material.DoubleSided));

        BackStart = hasBacks ? count : 0;
        VertexCount = hasBacks ? 2 * count : count;
    }

    public override int VertexCount { get; }

    public override int BackStart { get; }

    public override void Calculate(int start, Span<Vector3> light)
    {
        int frontCount = BackStart > 0 ? Math.Clamp(BackStart - start, 0, light.Length) : light.Length;

        CalculateSide(start, light[..frontCount], isBack: false);
        CalculateSide(start + frontCount - BackStart, light[frontCount..], isBack: true);
    }

    // The classic compiler joins the corners at one place whatever their light is, and keeps the light of the first.
    public override void Join(Span<Vector3> light, VertexLight? earlier)
    {
        if (!_isJoined)
            return;

        _firstAtPlace = earlier is ImportedVertexLight known && HasSamePlace(known) ? known._firstAtPlace : null;
        _firstAtPlace ??= FindFirstAtPlace();

        for (int i = 0; i < light.Length; i++)
            light[i] = light[_firstAtPlace[i]];
    }

    private int[] FindFirstAtPlace()
    {
        var first = new int[VertexCount];
        var places = new Dictionary<tr_vertex, int>();
        int number = 0;

        foreach (ImportedGeometryMesh mesh in _model.Meshes)
        {
            foreach (ImportedGeometryVertex vertex in mesh.Vertices)
            {
                tr_vertex place = ClassicRoomGeometryRules.Instance.CreateVertex(Room, MathC.HomogenousTransform(MathC.Round(vertex.Position), _transform), default, 0).Position;

                if (!places.TryAdd(place, number))
                    first[number] = places[place];
                else
                    first[number] = number;

                number++;
            }
        }

        return first;
    }

    private void CalculateSide(int start, Span<Vector3> light, bool isBack)
    {
        foreach (ImportedGeometryMesh mesh in _model.Meshes)
        {
            if (light.IsEmpty)
                return;

            int count = Math.Clamp(mesh.Vertices.Count - start, 0, light.Length);

            for (int i = 0; i < count; i++)
            {
                ImportedGeometryVertex vertex = mesh.Vertices[start + i];
                Vector3 position = MathC.HomogenousTransform(MathC.Round(vertex.Position), _transform);
                Vector3 normal = Vector3.Normalize(MathC.HomogenousTransform(vertex.Normal, _rotation));

                light[i] = ToWritten(ObjectLight.OfImported(Room, _instance, vertex.Color, position, isBack ? -normal : normal));
            }

            light = light[count..];
            start = Math.Max(0, start - mesh.Vertices.Count);
        }
    }

    private static Matrix4x4 TransformOf(ImportedGeometryInstance instance)
        => instance.RotationMatrix * Matrix4x4.CreateScale(instance.Scale) * Matrix4x4.CreateTranslation(instance.Position);
}
