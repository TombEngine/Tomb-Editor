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

        if (!Collision.RayIntersectsTriangle(ray, Position(start), Position(start + 1), Position(start + 2),
            hit.IncludeBackfaces, out float distance, out var weights) || distance > hit.Distance)
        {
            return;
        }

        if ((!hit.AlphaTest && !hit.HideTransparentFaces) || PassesAlphaTest(start, weights, hit))
            hit.Consider(face, distance);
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
            float alpha = SampleAlpha(texture.Image, uv, hit.BilinearFilter);
            return cutout ? alpha >= 127.5f : alpha > 0.05f * 255.0f;
        }

        return true;
    }

    private static float SampleAlpha(ImageC image, Vector2 uv, bool bilinear)
    {
        // Imported UVs are in texels. Linear filtering spans opposite edges of the repeating image.
        if (bilinear)
            uv -= new Vector2(0.5f);

        float x = MathF.Floor(uv.X);
        float y = MathF.Floor(uv.Y);
        int left = ((int)x % image.Width + image.Width) % image.Width;
        int top = ((int)y % image.Height + image.Height) % image.Height;
        float alpha = image.GetPixel(left, top).A;

        if (!bilinear)
            return alpha;

        int right = (left + 1) % image.Width;
        int bottom = (top + 1) % image.Height;
        float upper = float.Lerp(alpha, image.GetPixel(right, top).A, uv.X - x);
        float lower = float.Lerp(image.GetPixel(left, bottom).A, image.GetPixel(right, bottom).A, uv.X - x);
        return float.Lerp(upper, lower, uv.Y - y);
    }
}
