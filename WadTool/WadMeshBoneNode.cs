#nullable enable

using System.Collections.Generic;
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
        public WadMesh DisplayMesh => SkinMesh ?? Bone.Mesh;

        /// <summary>Gets the mesh of the skin that stands in for the dummy mesh of the bone in the view, or <see langword="null"/>.</summary>
        public WadMesh? SkinMesh { get; private set; } = skinMesh;

        /// <summary>Gets or sets the rotations that a deleted bone had in the key frames, which an undo of the deletion puts back.</summary>
        public IReadOnlyList<WadKeyFrameRotation?> DeletedRotations { get; set; } = [];

        /// <summary>Gives the bone another mesh. The view shows it, unless the skin stands in for a dummy mesh and the new one is the same dummy.</summary>
        /// <param name="mesh">The mesh.</param>
        public void ReplaceMesh(WadMesh mesh)
        {
            if (SkinMesh is not null && mesh.Hash != Bone.Mesh.Hash)
                SkinMesh = null;

            Bone.Mesh = mesh;
        }

        /// <summary>Gives the bone the meshes back that it had before.</summary>
        /// <param name="mesh">The mesh of the bone.</param>
        /// <param name="skinMesh">The mesh of the skin that stood in for it, or <see langword="null"/>.</param>
        public void RestoreMesh(WadMesh mesh, WadMesh? skinMesh)
        {
            Bone.Mesh = mesh;
            SkinMesh = skinMesh;
        }
    }
}
