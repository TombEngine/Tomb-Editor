#nullable enable

using System.Numerics;
using TombLib.Wad;

namespace WadTool
{
    /// <summary>A bone of the skeleton editor with its place in the view. The mesh of the bone is the one to edit and save.</summary>
    /// <param name="bone">The bone.</param>
    /// <param name="skinMesh">The mesh of the skin that stands in for the dummy mesh of the bone in the view, or <see langword="null"/>.</param>
    public class WadMeshBoneNode(WadBone bone, WadMesh? skinMesh = null)
    {
        public WadBone Bone { get; } = bone;
        public Matrix4x4 GlobalTransform { get; set; } = Matrix4x4.Identity;

        /// <summary>Gets the mesh that the view shows, which is only to look at: the mesh of the bone, or the one of the skin that stands in for it.</summary>
        public WadMesh DisplayMesh => _skinMesh ?? Bone.Mesh;

        private WadMesh? _skinMesh = skinMesh;

        /// <summary>Gives the bone another mesh. The view shows it, unless the skin stands in for a dummy mesh and the new one is the same dummy.</summary>
        /// <param name="mesh">The mesh.</param>
        public void ReplaceMesh(WadMesh mesh)
        {
            if (_skinMesh is not null && mesh.Hash != Bone.Mesh.Hash)
                _skinMesh = null;

            Bone.Mesh = mesh;
        }
    }
}
