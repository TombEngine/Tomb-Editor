#nullable enable

using NLog;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using TombLib.GeometryIO;
using TombLib.GeometryIO.Importers;
using TombLib.Utils;

namespace TombLib.Wad;

/// <summary>Reads the meshes of 3D files as meshes of a wad.</summary>
public static class WadMeshImporter
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    /// <summary>Reads all meshes of a file as one mesh.</summary>
    /// <param name="fileName">The path of the file, whose extension chooses the importer.</param>
    /// <param name="settings">What is turned, scaled and kept.</param>
    /// <param name="placeholderTexture">The texture for faces without one.</param>
    /// <param name="uvMappedPageSize">The width and height of the largest picture that the faces of a UV-mapped mesh can share in the engine of the wad.</param>
    /// <returns>The mesh, or <see langword="null"/> if the file could not be read or has no mesh.</returns>
    public static WadMesh? ImportMerged(string fileName, IOGeometrySettings settings, TextureArea placeholderTexture, int uvMappedPageSize)
        => Import(fileName, settings, true, placeholderTexture, uvMappedPageSize)?.FirstOrDefault();

    /// <summary>Reads each object of a file as a mesh, also when it has several materials.</summary>
    /// <param name="fileName">The path of the file, whose extension chooses the importer.</param>
    /// <param name="settings">What is turned, scaled and kept.</param>
    /// <param name="placeholderTexture">The texture for faces without one.</param>
    /// <param name="uvMappedPageSize">The width and height of the largest picture that the faces of a UV-mapped mesh can share in the engine of the wad.</param>
    /// <returns>The meshes in the order of the importer, or <see langword="null"/> if the file could not be read.</returns>
    public static List<WadMesh>? ImportEach(string fileName, IOGeometrySettings settings, TextureArea placeholderTexture, int uvMappedPageSize)
        => Import(fileName, settings, false, placeholderTexture, uvMappedPageSize);

    private static List<WadMesh>? Import(string fileName, IOGeometrySettings settings, bool mergeIntoOne, TextureArea placeholderTexture, int uvMappedPageSize)
    {
        if (placeholderTexture.TextureIsUnavailable)
            placeholderTexture = WadMesh.EmptyTextureArea;

        if (!TryReadModel(fileName, settings, out IOModel? model, out bool recalculateNormals))
            return null;

        if (mergeIntoOne)
            return model.Meshes.Count == 0 ? [] : [CreateMesh(model.Meshes[0], model.Meshes, 0)];

        // Meshes can be sorted by name, so the parts of an object are not always beside each other.
        ILookup<IOMesh, IOMesh> parts = model.Meshes.ToLookup(static mesh => mesh.PartOf ?? mesh);

        return [.. model.Meshes.Where(static mesh => mesh.PartOf is null).Select((first, i) => CreateMesh(first, parts[first], i))];

        WadMesh CreateMesh(IOMesh first, IEnumerable<IOMesh> sources, int number)
        {
            var mesh = new ImportedWadMesh(string.IsNullOrEmpty(first.Name) ? "ImportedMesh" + number : first.Name, settings.MappedUV ? uvMappedPageSize : 0, placeholderTexture);

            foreach (IOMesh source in sources)
                mesh.Add(source);

            return mesh.Finish(recalculateNormals);
        }
    }

    private static bool TryReadModel(string fileName, IOGeometrySettings settings, [NotNullWhen(true)] out IOModel? model, out bool recalculateNormals)
    {
        model = null;
        recalculateNormals = false;

        try
        {
            var importer = BaseGeometryImporter.CreateForFile(fileName, settings, path => ReadTexture(path, settings.KeepTexturesExternal));
            model = importer.ImportFromFile(fileName);

            // Files of Metasequoia rarely have normals.
            recalculateNormals = importer is MetasequoiaImporter;

            return true;
        }
        catch (Exception exception)
        {
            s_logger.Error(exception, "Geometry import failed!");
            return false;
        }
    }

    private static WadTexture ReadTexture(string path, bool keepExternal)
    {
        ImageC image = ImageC.FromFile(path);

        // A texture that knows its file stays outside of the wad.
        if (!keepExternal)
            image.FileName = string.Empty;

        return new WadTexture(image) { AbsolutePath = image.FileName };
    }
}
