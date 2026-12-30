#nullable enable

using TombLib.Extensions;
using TombLib.Extensions.GameData;
using TombLib.Wad;
using WadTool.Extensions;

namespace WadTool.ExtensionHosting;

/// <summary>
/// A mesh that an extension read from a file or made from data. It can go into several slots, so each of them gets a copy.
/// </summary>
/// <param name="Mesh">The mesh.</param>
/// <param name="PageSize">The size of the largest picture that its faces can share, which belongs to the engine that the mesh was read for.</param>
internal sealed record ReadMesh(WadMesh Mesh, int PageSize) : IWadMesh
{
    /// <inheritdoc />
    public string Name => Mesh.Name;

    /// <inheritdoc />
    public int PolygonCount => Mesh.Polys.Count;

    /// <inheritdoc />
    public ExtensionMesh Read()
        => WadModelReader.ReadMesh(Mesh);
}
