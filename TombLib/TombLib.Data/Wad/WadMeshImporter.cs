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
    /// <returns>The mesh, or <see langword="null"/> if the file could not be read or has no mesh.</returns>
    public static WadMesh? ImportMerged(string fileName, IOGeometrySettings settings, TextureArea placeholderTexture)
        => Import(fileName, settings, true, placeholderTexture)?.FirstOrDefault();

    /// <summary>Reads each mesh of a file.</summary>
    /// <param name="fileName">The path of the file, whose extension chooses the importer.</param>
    /// <param name="settings">What is turned, scaled and kept.</param>
    /// <param name="placeholderTexture">The texture for faces without one.</param>
    /// <returns>The meshes in the order of the importer, or <see langword="null"/> if the file could not be read.</returns>
    public static List<WadMesh>? ImportEach(string fileName, IOGeometrySettings settings, TextureArea placeholderTexture)
        => Import(fileName, settings, false, placeholderTexture);

    private static List<WadMesh>? Import(string fileName, IOGeometrySettings settings, bool mergeIntoOne, TextureArea placeholderTexture)
    {
        if (placeholderTexture.TextureIsUnavailable)
            placeholderTexture = WadMesh.EmptyTextureArea;

        if (!TryReadModel(fileName, settings, out IOModel? model, out bool recalculateNormals))
            return null;

        var meshes = new List<WadMesh>();
        ImportedWadMesh? mesh = null;

        for (int i = 0; i < model.Meshes.Count; i++)
        {
            IOMesh source = model.Meshes[i];

            if (mesh is null || !mergeIntoOne)
                mesh = new ImportedWadMesh(string.IsNullOrEmpty(source.Name) ? "ImportedMesh" + i : source.Name, settings.MappedUV, placeholderTexture);

            mesh.Add(source);

            if (!mergeIntoOne || i == model.Meshes.Count - 1)
                meshes.Add(mesh.Finish(recalculateNormals));
        }

        return meshes;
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
