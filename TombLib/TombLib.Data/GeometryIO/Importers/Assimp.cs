#nullable enable

using Assimp;
using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using TombLib.Utils;
using TombLib.Wad;

namespace TombLib.GeometryIO.Importers;

/// <summary>Reads the 3D files that Assimp knows, which are most of them.</summary>
/// <param name="settings">What is read, and how it is turned and scaled.</param>
/// <param name="getTextureCallback">Loads the picture of a material.</param>
public class AssimpImporter(IOGeometrySettings settings, BaseGeometryImporter.GetTextureDelegate getTextureCallback) : BaseGeometryImporter(settings, getTextureCallback)
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    /// <inheritdoc/>
    public override IOModel ImportFromFile(string filename)
    {
        using var context = AssimpRuntime.CreateContext();

        // Disable merging similar materials because we encode double-sided attrib in the material name.
        // Also we disable triangulation because legacy meshes still need quads.
        Scene scene = context.ImportFile(filename, PostProcessPreset.TargetRealTimeFast ^ PostProcessSteps.Triangulate);

        var model = new IOModel();

        if (_settings.ProcessGeometry)
        {
            Dictionary<int, Texture> textures = ReadMaterials(scene, filename, model);
            ReadMeshes(scene, textures, new AssimpFileNormals(context, filename), FindObjects(scene, filename), model);
        }

        if (_settings.ProcessAnimations && scene.HasAnimations && scene.AnimationCount > 0)
            model.Animations.AddRange(new AssimpAnimationReader(scene, _settings).Read());

        return model;
    }

    // Adds the materials that have a picture to the model. Returns the pictures by the number of the material in the file.
    private Dictionary<int, Texture> ReadMaterials(Scene scene, string filename, IOModel model)
    {
        string folder = Path.GetDirectoryName(filename) ?? string.Empty;
        var textures = new Dictionary<int, Texture>();
        var embeddedTextures = new Dictionary<EmbeddedTexture, WadTexture>(ReferenceEqualityComparer.Instance);

        for (int i = 0; i < scene.Materials.Count; i++)
        {
            Material source = scene.Materials[i];
            string? diffusePath = source.HasTextureDiffuse ? source.TextureDiffuse.FilePath : null;

            if (string.IsNullOrWhiteSpace(diffusePath))
                continue;

            if ((GetTexture(folder, diffusePath) ?? ReadEmbeddedTexture(scene, diffusePath, embeddedTextures)) is not { } texture)
            {
                s_logger.Warn("Texture for material " + source.Name + " is missing. Meshes referencing this material won't be imported.");
                continue;
            }

            textures.Add(i, texture);

            model.Materials.Add(new IOMaterial(source.HasName ? source.Name : "Material_" + i)
            {
                Texture = texture,
                AdditiveBlending = IsAdditive(source),
                DoubleSided = IsDoubleSided(source),
                Shininess = GetShininess(source, filename)
            });
        }

        return textures;
    }

    private static WadTexture? ReadEmbeddedTexture(Scene scene, string path, Dictionary<EmbeddedTexture, WadTexture> known)
    {
        if (scene.TextureCount == 0 || scene.GetEmbeddedTexture(path) is not { } embedded)
            return null;

        if (!known.TryGetValue(embedded, out WadTexture? texture))
        {
            texture = new WadTexture(DecodeEmbeddedTexture(embedded));
            known.Add(embedded, texture);
        }

        return texture;
    }

    internal static ImageC DecodeEmbeddedTexture(EmbeddedTexture texture)
    {
        if (texture.IsCompressed)
        {
            using var stream = new MemoryStream(texture.CompressedData, writable: false);
            return ImageC.FromStream(stream);
        }

        var pixels = texture.NonCompressedData;

        if (texture.Width <= 0 || texture.Height <= 0 || pixels is null ||
            (long)texture.Width * texture.Height != pixels.Length || pixels.Length > Array.MaxLength / 4)
            throw new InvalidDataException("Invalid dimensions for the embedded texture.");

        var image = ImageC.CreateNew(texture.Width, texture.Height);
        var buffer = image.ToByteArray();

        for (int i = 0; i < pixels.Length; i++)
        {
            var pixel = pixels[i];
            int offset = i * 4;
            buffer[offset] = pixel.B;
            buffer[offset + 1] = pixel.G;
            buffer[offset + 2] = pixel.R;
            buffer[offset + 3] = pixel.A;
        }

        return image;
    }

    private static bool IsAdditive(Material material)
        => (material.HasBlendMode && material.BlendMode == Assimp.BlendMode.Additive) || material.Opacity < 1.0f
            || material.Name.StartsWith(Graphics.Material.Material_AdditiveBlending)
            || material.Name.StartsWith(Graphics.Material.Material_AdditiveBlendingDoubleSided);

    private static bool IsDoubleSided(Material material)
        => (material.HasTwoSided && material.IsTwoSided)
            || material.Name.StartsWith(Graphics.Material.Material_OpaqueDoubleSided)
            || material.Name.StartsWith(Graphics.Material.Material_AdditiveBlendingDoubleSided);

    private static int GetShininess(Material material, string filename)
    {
        if (!material.HasShininess)
            return 0;

        // Assimp gives the number of the file, and formats count differently.
        return Path.GetExtension(filename).ToLower() == ".obj" ? (int)(material.Shininess * 1023.0f) : (int)material.Shininess;
    }

    /// <summary>
    /// Finds out which meshes are one object of the file. Assimp makes a mesh for each material of an object, and splits it again into faces with three and with more corners.
    /// </summary>
    /// <returns>The number of the object for each mesh of the scene. Meshes with the same number belong together.</returns>
    private static int[] FindObjects(Scene scene, string filename)
    {
        int[] objects = [.. Enumerable.Range(0, scene.MeshCount)];
        var assigned = new HashSet<int>();

        // The root node is an object in glTF files. Elsewhere it can hold the meshes of a file that has no objects, and only the name tells what belongs together.
        bool isRootAnObject = Path.GetExtension(filename).ToLowerInvariant() is ".gltf" or ".glb";

        JoinMeshes(scene.RootNode);

        return objects;

        void JoinMeshes(Node node)
        {
            var firstMeshes = new Dictionary<string, int>();

            // Several nodes can show the same mesh, which stays one.
            foreach (int index in node.MeshIndices.Where(assigned.Add))
            {
                string name = node.Parent is not null || isRootAnObject ? string.Empty : scene.Meshes[index].Name;

                if (!firstMeshes.TryAdd(name, index))
                    objects[index] = firstMeshes[name];
            }

            foreach (Node child in node.Children)
                JoinMeshes(child);
        }
    }

    private void ReadMeshes(Scene scene, Dictionary<int, Texture> textures, AssimpFileNormals fileNormals, int[] objects, IOModel model)
    {
        List<string> boneNames = GetLinearizedBoneList(scene);
        var meshes = new List<IOMesh>();
        var firstMeshes = new Dictionary<int, IOMesh>();

        for (int i = 0; i < scene.MeshCount; i++)
        {
            Mesh source = scene.Meshes[i];

            if (!HasUsableFaces(source))
                continue;

            if (!textures.TryGetValue(source.MaterialIndex, out Texture? texture))
            {
                Warn(source, "does have material index " + source.MaterialIndex + " which is unsupported or can't be found.");

                if (!_settings.ProcessUntexturedGeometry)
                    continue;
            }

            if (FindMaterial(scene, source, model) is not { } material || !HasConsistentData(source))
                continue;

            var mesh = new IOMesh(source.Name) { HasFileNormals = fileNormals.Has(source) };
            var submesh = new IOSubmesh(material);
            mesh.Submeshes.Add(material, submesh);

            ReadVertices(source, texture, mesh);
            ReadWeights(source, boneNames, mesh);
            ReadFaces(source, submesh);

            if (!firstMeshes.TryAdd(objects[i], mesh))
                mesh.PartOf = firstMeshes[objects[i]];

            meshes.Add(mesh);
        }

        model.Meshes.AddRange(_settings.SortByName ? meshes.OrderBy(static mesh => mesh.Name, new CustomComparer<string>(NaturalComparer.Do)) : meshes);
    }

    private bool HasUsableFaces(Mesh mesh)
    {
        if (!mesh.HasFaces || !mesh.HasVertices || mesh.VertexCount < 3)
        {
            Warn(mesh, "has no faces or wrong vertex count.");
            return false;
        }

        if (mesh.TextureCoordinateChannelCount == 0 || !mesh.HasTextureCoords(0))
        {
            Warn(mesh, "has no texture assigned.");
            return _settings.ProcessUntexturedGeometry;
        }

        return true;
    }

    private IOMaterial? FindMaterial(Scene scene, Mesh mesh, IOModel model)
    {
        if (model.Materials.Find(material => material.Name.Equals(scene.Materials[mesh.MaterialIndex].Name)) is { } known)
            return known;

        s_logger.Warn("Can't find material with specified index (" + mesh.MaterialIndex + "). Probably you're missing textures or using non-diffuse materials only for this mesh.");

        return _settings.ProcessUntexturedGeometry ? new IOMaterial(mesh.Name) : null;
    }

    private bool HasConsistentData(Mesh mesh)
    {
        if ((!HasColors(mesh) || mesh.VertexCount == mesh.VertexColorChannels[0].Count) && (!mesh.HasNormals || mesh.VertexCount == mesh.Normals.Count))
            return true;

        Warn(mesh, "data structure is inconsistent.");
        return false;
    }

    private bool HasColors(Mesh mesh)
        => _settings.UseVertexColor && mesh.VertexColorChannelCount > 0 && mesh.HasVertexColors(0);

    private void ReadVertices(Mesh source, Texture? texture, IOMesh mesh)
    {
        bool hasColors = HasColors(source);
        List<Vector3>? coordinates = source.HasTextureCoords(0) && source.VertexCount == source.TextureCoordinateChannels[0].Count ? source.TextureCoordinateChannels[0] : null;

        for (int i = 0; i < source.VertexCount; i++)
        {
            mesh.Positions.Add(ApplyAxesTransforms(source.Vertices[i]));

            if (source.HasNormals)
                mesh.Normals.Add(ApplyAxesTransforms(source.Normals[i]));

            Vector2 uv = coordinates is null ? Vector2.Zero : new Vector2(coordinates[i].X, coordinates[i].Y);
            mesh.UV.Add(texture is null ? uv : ApplyUVTransform(uv, texture.Image.Width, texture.Image.Height));

            if (hasColors)
                mesh.Colors.Add(ApplyColorTransform(source.VertexColorChannels[0][i]));
        }

        if (!source.HasNormals)
            mesh.CalculateNormals();
    }

    private static void ReadWeights(Mesh source, List<string> boneNames, IOMesh mesh)
    {
        if (!source.HasBones || !source.Bones.Exists(static bone => bone.HasVertexWeights))
            return;

        var weights = new List<KeyValuePair<int, float>>[source.VertexCount];

        for (int i = 0; i < weights.Length; i++)
            weights[i] = [];

        foreach (Bone bone in source.Bones)
        {
            if (!bone.HasVertexWeights)
                continue;

            int boneIndex = bone.Name is { } name ? boneNames.IndexOf(name) : -1;

            foreach (Assimp.VertexWeight weight in bone.VertexWeights)
            {
                if (weight.VertexID >= weights.Length)
                {
                    s_logger.Warn("Bone \"" + (bone.Name ?? "") + "\" has incorrect vertex ID " + weight.VertexID.ToString() + " for mesh \"" + (source.Name ?? "") + ".");
                    continue;
                }

                weights[weight.VertexID].Add(new KeyValuePair<int, float>(boneIndex, weight.Weight));
            }
        }

        mesh.Weights.AddRange(weights.Select(static bones => bones.OrderByDescending(static bone => bone.Key).ToList()));
    }

    // Faces with less than three or more than four corners are left out.
    private void ReadFaces(Mesh source, IOSubmesh submesh)
    {
        foreach (Face face in source.Faces)
        {
            if (face.IndexCount is not (3 or 4))
                continue;

            var polygon = new IOPolygon(face.IndexCount == 3 ? IOPolygonShape.Triangle : IOPolygonShape.Quad);
            polygon.Indices.AddRange(face.Indices);

            if (_settings.InvertFaces)
                polygon.Indices.Reverse();

            submesh.Polygons.Add(polygon);
        }
    }

    private static void Warn(Mesh mesh, string problem)
        => s_logger.Warn("Mesh \"" + (mesh.Name ?? "") + "\" " + problem);

    private static List<string> GetLinearizedBoneList(Scene scene)
    {
        var boneNames = new HashSet<string>();

        // Collect all unique bone names from all meshes
        foreach (var mesh in scene.Meshes)
        {
            foreach (var bone in mesh.Bones)
            {
                boneNames.Add(bone.Name);
            }
        }

        var orderedBones = new List<string>();

        // Traverse hierarchy and add only nodes that are bones
        TraverseBoneNodes(scene.RootNode, boneNames, orderedBones);

        // Sort bones by name
        orderedBones = orderedBones.OrderBy(m => m, new CustomComparer<string>(NaturalComparer.Do)).ToList();
        return orderedBones;
    }

    private static void TraverseBoneNodes(Node node, HashSet<string> boneNames, List<string> output)
    {
        if (boneNames.Contains(node.Name))
        {
            output.Add(node.Name);
        }

        foreach (var child in node.Children)
        {
            TraverseBoneNodes(child, boneNames, output);
        }
    }
}
