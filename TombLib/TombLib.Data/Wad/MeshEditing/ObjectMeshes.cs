#nullable enable

using TombLib.Utils;

namespace TombLib.Wad.MeshEditing;

/// <summary>The meshes of the moveables and statics of a wad, each named by its object and its index, as the mesh list of the mesh editor names them.</summary>
public static class ObjectMeshes
{
    /// <summary>
    /// Puts a mesh into its place in an object of a wad: the mesh of a bone of a moveable (<paramref name="index"/> below the number of its meshes), the skin of a moveable
    /// (<paramref name="index"/> equal to the number of its meshes) or the mesh of a static (any index). The object gets a new version, so the views draw it again.
    /// </summary>
    /// <param name="wad">The wad.</param>
    /// <param name="id">The id of the moveable or static.</param>
    /// <param name="index">The index of the mesh in the object.</param>
    /// <param name="mesh">The mesh.</param>
    /// <returns>
    /// Whether the place held another mesh than <paramref name="mesh"/>, or <see langword="null"/> when the wad has no moveable or static with the id, which leaves the wad as it
    /// was.
    /// </returns>
    public static bool? Put(Wad2 wad, IWadObjectId id, int index, WadMesh mesh)
    {
        switch (wad.TryGet(id))
        {
            case WadMoveable moveable when moveable.Meshes.Count == index:
            {
                bool replaced = !ReferenceEquals(moveable.Skin, mesh);
                moveable.Skin = mesh;
                moveable.Version = DataVersion.GetNext();
                return replaced;
            }

            case WadMoveable moveable:
            {
                bool replaced = !ReferenceEquals(moveable.Bones[index].Mesh, mesh);
                moveable.Bones[index].Mesh = mesh;
                moveable.Version = DataVersion.GetNext();
                return replaced;
            }

            case WadStatic staticMesh:
            {
                bool replaced = !ReferenceEquals(staticMesh.Mesh, mesh);
                staticMesh.Mesh = mesh;
                staticMesh.Version = DataVersion.GetNext();
                return replaced;
            }

            default:
                return null;
        }
    }
}
