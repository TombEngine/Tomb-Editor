#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using TombLib.GeometryIO;
using TombLib.Utils;

namespace TombLib.Wad.ModelFiles;

/// <summary>What <see cref="MoveableFile.Write"/> wrote.</summary>
/// <param name="AnimationCount">The number of animations in the file.</param>
/// <param name="SkippedAnimations">The names of the chosen animations that have no key frames for the bones of the model, so nothing could be written of them.</param>
/// <param name="Textures">The files of the textures next to the model.</param>
public sealed record MoveableFileResult(int AnimationCount, IReadOnlyList<string> SkippedAnimations, IReadOnlyList<string> Textures);

/// <summary>
/// Writes a whole moveable to a 3D file: its skeleton as nodes, the mesh of each bone, and its animations as tracks of the nodes. The formats without animations get the meshes in the pose of the
/// first key frame.
/// </summary>
public static class MoveableFile
{
    // The pages hold the textures of all meshes, so they are larger than those of a single mesh.
    private const int TexturePageSize = 1024;

    // The names of the exporters of Assimp.
    private const string FbxFormat = "fbx";
    private const string ColladaFormat = "collada";

    private static readonly Dictionary<string, string> s_assimpFormats = new(StringComparer.OrdinalIgnoreCase)
    {
        [".gltf"] = "gltf2",
        [".fbx"] = FbxFormat,
        [".dae"] = ColladaFormat
    };

    /// <summary>Gets the formats that a moveable is written to, the recommended one first and those without animations last.</summary>
    public static IReadOnlyList<FileFormat> FileExtensions { get; } =
    [
        new("glTF 2.0", "gltf"),
        new("Filmbox", "fbx"),
        new("Collada", "dae"),
        new("Wavefront Object (no animations)", "obj"),
        new("Metasequoia (no animations)", "mqo"),
        new("X3D Extensible 3D (no animations)", "x3d")
    ];

    /// <summary>Tells whether a file can hold the skeleton and the animations of a moveable.</summary>
    /// <param name="path">The file.</param>
    /// <returns><see langword="false"/> for the formats of plain meshes.</returns>
    public static bool HasAnimations(string path)
        => s_assimpFormats.ContainsKey(Path.GetExtension(path));

    /// <summary>Gets a name for the file of a model, without the characters that the exporters or the file system cannot handle.</summary>
    /// <param name="name">The name of the model.</param>
    /// <returns>The name, without an extension.</returns>
    public static string GetFileName(string name)
        => MoveableSceneBuilder.ToPlainName(name, "Model");

    /// <summary>Writes a moveable, replacing the file.</summary>
    /// <param name="path">The file, whose extension chooses the format; its textures go next to it, with its name.</param>
    /// <param name="name">The name of the model in the file.</param>
    /// <param name="moveable">The moveable.</param>
    /// <param name="animations">The animations to write, which a format without animations leaves out.</param>
    /// <param name="settings">The export settings.</param>
    /// <returns>What was written.</returns>
    /// <exception cref="NotSupportedException">The format of the file is not one of <see cref="FileExtensions"/>.</exception>
    /// <exception cref="InvalidDataException">The moveable has no bones.</exception>
    /// <exception cref="IOException">The file could not be written.</exception>
    public static MoveableFileResult Write(string path, string name, WadMoveable moveable, IReadOnlyList<WadAnimation> animations, IOGeometrySettings settings)
    {
        if (!FileExtensions.Matches(path))
            throw new NotSupportedException("A model is not written to ." + Path.GetExtension(path).TrimStart('.') + " files.");

        if (moveable.Bones.Count == 0)
            throw new InvalidDataException("The model has no bones.");

        // The textures belong to the file, so that models in one folder do not replace the textures of each other.
        string textureName = GetFileName(Path.GetFileNameWithoutExtension(path));

        return HasAnimations(path)
            ? WriteScene(path, name, textureName, moveable, animations, settings)
            : WriteMeshes(path, textureName, moveable, settings);
    }

    private static MoveableFileResult WriteScene(string path, string name, string textureName, WadMoveable moveable, IReadOnlyList<WadAnimation> animations, IOGeometrySettings settings)
    {
        var written = animations.Where(animation => animation.KeyFrames.Count > 0 && animation.KeyFrames.TrueForAll(keyFrame => keyFrame.Angles.Count == moveable.Bones.Count)).ToList();

        var model = WadMesh.PrepareForExport(path, settings, [.. moveable.Bones.Select(static bone => bone.Mesh ?? new WadMesh())], textureName, TexturePageSize);
        string format = s_assimpFormats[Path.GetExtension(path)];
        bool isCollada = format == ColladaFormat;
        var scene = MoveableSceneBuilder.Build(GetFileName(name), moveable, written, model, settings, isCollada ? 1 : MoveableSceneBuilder.FramesPerSecond);

        using (var context = AssimpRuntime.CreateContext())
        {
            // The native exporters give no reason, which is most often a file that is read-only or in use.
            if (!context.ExportFile(scene, path, format))
                throw new IOException("The file could not be written.");
        }

        if (isCollada)
            CorrectCollada(path);
        else if (format == FbxFormat && written.Count > 0)
            SmoothRotations(path);

        WadMesh.SaveTextures(model);

        return new(written.Count, [.. animations.Except(written).Select(static animation => animation.Name)], GetTextures(model));
    }

    private static MoveableFileResult WriteMeshes(string path, string textureName, WadMoveable moveable, IOGeometrySettings settings)
    {
        var names = MoveableSceneBuilder.GetBoneNames(moveable.Bones);
        var transforms = MoveableSceneBuilder.GetTransforms(moveable, MoveableSceneBuilder.GetPose(moveable));
        List<WadMesh> meshes = [];

        for (int i = 0; i < moveable.Bones.Count; i++)
        {
            if (moveable.Bones[i].Mesh is not { } source || source.Polys.Count == 0)
                continue;

            var mesh = source.Clone();
            mesh.Name = names[i];

            for (int k = 0; k < mesh.VertexPositions.Count; k++)
                mesh.VertexPositions[k] = System.Numerics.Vector3.Transform(mesh.VertexPositions[k], transforms[i]);

            for (int k = 0; k < mesh.VertexNormals.Count; k++)
                mesh.VertexNormals[k] = System.Numerics.Vector3.TransformNormal(mesh.VertexNormals[k], transforms[i]);

            meshes.Add(mesh);
        }

        if (meshes.Count == 0)
            throw new InvalidDataException("The model has no faces, and the format holds nothing else.");

        var exporter = BaseGeometryExporter.CreateForFile(path, settings, static _ => string.Empty);
        var model = WadMesh.PrepareForExport(path, settings, meshes, textureName, TexturePageSize);

        WadMesh.SaveTextures(model);
        exporter.ExportToFile(model, path);

        return new(0, [], GetTextures(model));
    }

    private static IReadOnlyList<string> GetTextures(IOModel model)
        => [.. model.Materials.Select(static material => material.Path).Distinct()];

    private static void SmoothRotations(string path)
    {
        byte[] file = File.ReadAllBytes(path);
        FbxRotationCurves.Smooth(file);
        File.WriteAllBytes(path, file);
    }

    // The Collada exporter turns the names of the textures into paths of its own, and gives the tracks of a bone the same ids in every animation.
    private static void CorrectCollada(string path)
    {
        var document = XDocument.Load(path);

        foreach (var texture in document.Descendants().Where(static element => element.Name.LocalName == "init_from" && element.Value.EndsWith(".png", StringComparison.OrdinalIgnoreCase)))
            texture.Value = Path.GetFileName(texture.Value);

        int number = 0;

        foreach (var animation in document.Descendants().Where(static element => element.Name.LocalName == "animation"))
        {
            string prefix = "A" + number++.ToString(CultureInfo.InvariantCulture) + "_";

            foreach (var attribute in animation.DescendantsAndSelf().Attributes())
            {
                if (attribute.Name.LocalName == "id")
                    attribute.Value = prefix + attribute.Value;
                else if (attribute.Name.LocalName == "source" && attribute.Value.StartsWith('#'))
                    attribute.Value = "#" + prefix + attribute.Value[1..];
            }
        }

        document.Save(path);
    }
}
