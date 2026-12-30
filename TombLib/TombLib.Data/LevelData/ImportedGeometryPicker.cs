#nullable enable

using System;
using System.Numerics;
using TombLib.Utils;

namespace TombLib.LevelData;

internal readonly struct ImportedGeometryPicker(ImportedGeometryMesh mesh) : IPickGeometry
{
    private Vector3 Position(int index) => mesh.Vertices[mesh.Indices[index]].Position;

    public BoundingBox GetFaceBounds(int face)
    {
        int start = face * 3;
        var a = Position(start);
        var b = Position(start + 1);
        var c = Position(start + 2);
        return new BoundingBox(Vector3.Min(a, Vector3.Min(b, c)), Vector3.Max(a, Vector3.Max(b, c)));
    }

    public void PickFace(int face, Ray ray, ref MeshPickHit hit)
    {
        int start = face * 3;
        var a = Position(start);
        var b = Position(start + 1);
        var c = Position(start + 2);

        if (!Collision.RayIntersectsTriangle(ray, a, b, c,
            hit.IncludeBackfaces, out float distance, out var weights) || distance > hit.Distance)
        {
            return;
        }

        if ((!hit.AlphaTest && !hit.HideTransparentFaces) || PassesAlphaTest(start, weights, hit))
            hit.Consider(face, distance, Vector3.Cross(b - a, c - a));
    }

    private bool PassesAlphaTest(int start, Vector3 weights, in MeshPickHit hit)
    {
        foreach (var part in mesh.Submeshes.Values)
        {
            if (start < part.BaseIndex || start >= part.BaseIndex + part.NumIndices)
                continue;

            if (part.Material is not { Texture: { IsAvailable: true, Image.Width: > 0, Image.Height: > 0 } texture })
                return true;

            bool cutout = hit.AlphaTest && !part.Material.AdditiveBlending;

            if (!cutout && !hit.HideTransparentFaces)
                return true;

            var uv = mesh.Vertices[mesh.Indices[start]].UV * weights.X +
                mesh.Vertices[mesh.Indices[start + 1]].UV * weights.Y +
                mesh.Vertices[mesh.Indices[start + 2]].UV * weights.Z;

            // Object.hlsl binarizes cutouts before discarding low-alpha imported fragments.
            float alpha = texture.Image.SampleAlpha(uv, hit.BilinearFilter);
            return cutout ? alpha >= 127.5f : alpha > 0.05f * 255.0f;
        }

        return true;
    }
}
