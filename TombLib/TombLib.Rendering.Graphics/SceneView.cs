using System.Numerics;
using System.Runtime.InteropServices;

namespace TombLib.Rendering.Graphics;

/// <summary>Shared uniform prefix for rooms, WAD meshes and skinned previews. Matches SceneView.hlsli.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct SceneView
{
    public Matrix4x4 ViewProjection;
    public float GridLineWidth;
    // Keeps RoomAlpha and AlphaCutoff in the second half of the 16-byte register, where the shaders read them.
    public float Padding;
    public float RoomAlpha;
    public float AlphaCutoff;
}
