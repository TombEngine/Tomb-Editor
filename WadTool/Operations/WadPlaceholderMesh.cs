#nullable enable

using System.Numerics;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad;

namespace WadTool.Operations;

/// <summary>The mesh of a new moveable's root bone: a magenta cube, two units wide, that the user replaces.</summary>
internal static class WadPlaceholderMesh
{
    /// <summary>Makes a placeholder mesh.</summary>
    /// <param name="name">The name of the mesh.</param>
    /// <returns>The mesh.</returns>
    public static WadMesh Create(string name)
    {
        WadMesh mesh = new WadMesh
        {
            Name = name
        };

        mesh.VertexPositions.Add(new Vector3(-1, 1, 1)); // 0
        mesh.VertexPositions.Add(new Vector3(1, 1, 1)); // 1
        mesh.VertexPositions.Add(new Vector3(1, 1, -1)); // 2
        mesh.VertexPositions.Add(new Vector3(-1, 1, -1)); // 3
        mesh.VertexPositions.Add(new Vector3(-1, -1, 1)); // 4
        mesh.VertexPositions.Add(new Vector3(1, -1, 1)); // 5
        mesh.VertexPositions.Add(new Vector3(1, -1, -1)); // 6
        mesh.VertexPositions.Add(new Vector3(-1, -1, -1)); // 7

        for (int i = 0; i < 8; i++)
            mesh.VertexNormals.Add(Vector3.Zero);

        var texture = new TextureArea();
        var image = ImageC.Magenta;
        texture.Texture = new WadTexture(image);
        texture.TexCoord0 = new Vector2(0, 0);
        texture.TexCoord1 = new Vector2(1, 0);
        texture.TexCoord2 = new Vector2(1, 1);
        texture.TexCoord3 = new Vector2(0, 1);

        mesh.Polys.Add(new WadPolygon
        {
            Index0 = 0,
            Index1 = 1,
            Index2 = 2,
            Index3 = 3,
            Shape = WadPolygonShape.Quad,
            Texture = texture
        });

        mesh.Polys.Add(new WadPolygon
        {
            Index0 = 2,
            Index1 = 1,
            Index2 = 5,
            Index3 = 6,
            Shape = WadPolygonShape.Quad,
            Texture = texture
        });

        mesh.Polys.Add(new WadPolygon
        {
            Index0 = 1,
            Index1 = 0,
            Index2 = 4,
            Index3 = 5,
            Shape = WadPolygonShape.Quad,
            Texture = texture
        });

        mesh.Polys.Add(new WadPolygon
        {
            Index0 = 0,
            Index1 = 3,
            Index2 = 7,
            Index3 = 4,
            Shape = WadPolygonShape.Quad,
            Texture = texture
        });

        mesh.Polys.Add(new WadPolygon
        {
            Index0 = 3,
            Index1 = 2,
            Index2 = 6,
            Index3 = 7,
            Shape = WadPolygonShape.Quad,
            Texture = texture
        });

        mesh.Polys.Add(new WadPolygon
        {
            Index0 = 7,
            Index1 = 6,
            Index2 = 5,
            Index3 = 4,
            Shape = WadPolygonShape.Quad,
            Texture = texture
        });

        return mesh;
    }
}
