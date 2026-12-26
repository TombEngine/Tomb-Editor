#nullable enable

using TombLib.Utils;

namespace TombLib.Wad.MeshEditing;

/// <summary>What a click on a face does to its texture besides writing the face attributes.</summary>
public enum FaceTextureEdit
{
    /// <summary>The face keeps its texture.</summary>
    Keep,

    /// <summary>The face takes the texture area that is given (a triangle the first three corners of it).</summary>
    Assign,

    /// <summary>The texture of the face is mirrored.</summary>
    Mirror,

    /// <summary>The corners of the face turn by one, which turns its texture.</summary>
    Rotate
}

/// <summary>The attributes that a face edit writes: the sheen and the blending, each only when it is applied.</summary>
/// <param name="ApplySheen">Whether the sheen is written.</param>
/// <param name="ShineStrength">The sheen (0 to 63).</param>
/// <param name="ApplyBlend">Whether the blend mode and the double-sided flag are written.</param>
/// <param name="BlendMode">The blend mode.</param>
/// <param name="DoubleSided">Whether the face is drawn from both sides.</param>
public readonly record struct FaceAttributes(bool ApplySheen, byte ShineStrength, bool ApplyBlend, BlendMode BlendMode, bool DoubleSided);

/// <summary>The edits of the faces of a mesh that the mesh editor makes in its face attributes mode. The caller records the undo step first.</summary>
public static class MeshFaceEdits
{
    /// <summary>Edits one face: its texture as <paramref name="textureEdit"/> says, then the attributes.</summary>
    /// <param name="face">The face.</param>
    /// <param name="attributes">The attributes to write.</param>
    /// <param name="textureEdit">What happens to the texture of the face.</param>
    /// <param name="texture">The texture area that <see cref="FaceTextureEdit.Assign"/> gives the face; the other edits ignore it.</param>
    /// <returns>The edited face.</returns>
    public static WadPolygon Paint(WadPolygon face, FaceAttributes attributes, FaceTextureEdit textureEdit, TextureArea texture)
    {
        var area = face.Texture;

        switch (textureEdit)
        {
            case FaceTextureEdit.Assign:
                area = texture;

                if (face.IsTriangle)
                    area.TexCoord3 = area.TexCoord2;

                break;

            case FaceTextureEdit.Mirror:
                area.Mirror(face.IsTriangle);
                break;

            case FaceTextureEdit.Rotate:
                face.Rotate(1, face.IsTriangle);
                break;
        }

        return Write(face, area, attributes);
    }

    /// <summary>Edits every face of a mesh: each takes <paramref name="texture"/> as it is (triangles too) when it is given, then the attributes.</summary>
    /// <param name="mesh">The mesh.</param>
    /// <param name="attributes">The attributes to write.</param>
    /// <param name="texture">The texture area for every face, or <see langword="null"/> to keep the textures.</param>
    public static void PaintAll(WadMesh mesh, FaceAttributes attributes, TextureArea? texture)
    {
        for (int i = 0; i < mesh.Polys.Count; i++)
        {
            var face = mesh.Polys[i];
            mesh.Polys[i] = Write(face, texture ?? face.Texture, attributes);
        }
    }

    private static WadPolygon Write(WadPolygon face, TextureArea area, FaceAttributes attributes)
    {
        if (attributes.ApplySheen)
            face.ShineStrength = attributes.ShineStrength;

        if (attributes.ApplyBlend)
        {
            area.BlendMode = attributes.BlendMode;
            area.DoubleSided = attributes.DoubleSided;
        }

        face.Texture = area;
        return face;
    }
}
