#nullable enable

using Assimp;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using TombLib.GeometryIO;
using TombLib.Wad.AnimationEditing;
using TombLib.Wad.SkeletonEditing;

namespace TombLib.Wad.ModelFiles;

/// <summary>Makes the scene of a moveable for the exporters of Assimp: a node per bone with its mesh, and the key frames as tracks of the nodes.</summary>
internal static class MoveableSceneBuilder
{
    /// <summary>The game frames per second.</summary>
    public const int FramesPerSecond = 30;

    // The importer counts the nodes that have a mesh as the bones, so a bone without one gets a face that nobody sees.
    private static readonly Vector3[] s_pointFace = [Vector3.Zero, Vector3.Zero, Vector3.Zero];

    /// <summary>Makes the scene.</summary>
    /// <param name="name">The name of the model, for the node that holds the bones.</param>
    /// <param name="moveable">The moveable, which gives the skeleton and the pose of the model.</param>
    /// <param name="animations">The animations to write, with key frames for every bone.</param>
    /// <param name="model">The meshes, one for each bone, and their materials.</param>
    /// <param name="settings">The export settings.</param>
    /// <param name="ticksPerSecond">The unit of the times of the keys: <see cref="FramesPerSecond"/> for game frames, or 1 for the exporters that write the times as seconds without converting them.</param>
    /// <returns>The scene.</returns>
    public static Scene Build(string name, WadMoveable moveable, IReadOnlyList<WadAnimation> animations, IOModel model, IOGeometrySettings settings, int ticksPerSecond)
    {
        var axes = new ModelAxes(settings);
        var scene = new Scene { RootNode = new Node(name) };
        var materials = AddMaterials(scene, model);

        // The words of FBX for 30 frames per second, and for units of a meter, which are those of glTF: a program shows both files in the same size.
        scene.Metadata.Add("TimeMode", new Metadata.Entry(MetaDataType.Int32, 6));
        scene.Metadata.Add("UnitScaleFactor", new Metadata.Entry(MetaDataType.Double, 100.0));

        var nodes = AddBones(scene, moveable, axes);

        for (int i = 0; i < nodes.Count; i++)
            AddMeshes(scene, nodes[i], model.Meshes[i], materials, settings, axes);

        var names = GetUniqueNames(animations);

        for (int i = 0; i < animations.Count; i++)
            scene.Animations.Add(CreateAnimation(names[i], animations[i], nodes, moveable, axes, ticksPerSecond));

        return scene;
    }

    /// <summary>
    /// Gets the names of the bones in the file: the number of the bone first, because the importer puts the bones in the order of their names, and because several bones may have one name.
    /// </summary>
    /// <param name="bones">The bones.</param>
    /// <returns>The names.</returns>
    public static IReadOnlyList<string> GetBoneNames(IReadOnlyList<WadBone> bones)
    {
        string format = "D" + Math.Max(2, (bones.Count - 1).ToString(CultureInfo.InvariantCulture).Length);

        // The letter is there because the names of Collada may not begin with a digit.
        return [.. bones.Select((bone, index) => "B" + index.ToString(format, CultureInfo.InvariantCulture) + "_" + ToPlainName(bone.Name, "Bone"))];
    }

    /// <summary>Replaces the characters of a name that a file format or the path of a texture may not take.</summary>
    /// <param name="name">The name.</param>
    /// <param name="fallback">The name to take for an empty one.</param>
    /// <returns>The name, of plain letters, digits, hyphens and underscores.</returns>
    public static string ToPlainName(string? name, string fallback)
        => string.IsNullOrWhiteSpace(name) ? fallback : string.Concat(name.Trim().Select(static letter => char.IsAsciiLetterOrDigit(letter) || letter is '-' or '_' ? letter : '_'));

    /// <summary>Gets the pose that the model has in the file outside its animations: the first key frame, as the previews show the model, or the rest pose without one.</summary>
    /// <param name="moveable">The moveable.</param>
    /// <returns>The key frame.</returns>
    public static WadKeyFrame GetPose(WadMoveable moveable)
        => moveable.Animations.SelectMany(static animation => animation.KeyFrames).FirstOrDefault(keyFrame => keyFrame.Angles.Count == moveable.Bones.Count)
            ?? KeyFrameEdits.CreateRestPose(moveable.Bones.Count);

    /// <summary>Gets the transforms of the bones in a key frame: from the space of each mesh into that of the object.</summary>
    /// <param name="moveable">The moveable.</param>
    /// <param name="keyFrame">The key frame.</param>
    /// <returns>The transform of each bone.</returns>
    public static IReadOnlyList<Matrix4x4> GetTransforms(WadMoveable moveable, WadKeyFrame keyFrame)
    {
        var parents = GetParents(moveable);
        var transforms = new Matrix4x4[moveable.Bones.Count];

        for (int i = 0; i < transforms.Length; i++)
        {
            transforms[i] = Matrix4x4.CreateFromQuaternion(GetRotation(keyFrame, i)) * Matrix4x4.CreateTranslation(GetJoint(moveable, keyFrame, i));

            if (parents[i] is { } parent)
                transforms[i] *= transforms[parent];
        }

        return transforms;
    }

    private static IReadOnlyList<int?> GetParents(WadMoveable moveable)
        => SkeletonEdits.GetParents([.. moveable.Bones.Select(static bone => bone.OpCode)]);

    private static Vector3 GetJoint(WadMoveable moveable, WadKeyFrame keyFrame, int bone)
        => bone == 0 ? keyFrame.Offset : moveable.Bones[bone].Translation;

    private static Quaternion GetRotation(WadKeyFrame keyFrame, int bone)
    {
        var angles = keyFrame.Angles[bone].RotationVectorInRadians;

        return Quaternion.CreateFromYawPitchRoll(angles.Y, angles.X, angles.Z);
    }

    private static List<Node> AddBones(Scene scene, WadMoveable moveable, ModelAxes axes)
    {
        var names = GetBoneNames(moveable.Bones);
        var parents = GetParents(moveable);
        var pose = GetPose(moveable);
        List<Node> nodes = [];

        for (int i = 0; i < moveable.Bones.Count; i++)
        {
            // A bone of a broken skeleton hangs on nothing, and stays with the model.
            var parent = parents[i] is { } index ? nodes[index] : scene.RootNode;

            var node = new Node(names[i], parent)
            {
                // Assimp has the translation in the last column.
                Transform = Matrix4x4.Transpose(Matrix4x4.CreateFromQuaternion(axes.Turn(GetRotation(pose, i))) * Matrix4x4.CreateTranslation(axes.PositionToFile(GetJoint(moveable, pose, i))))
            };

            parent.Children.Add(node);
            nodes.Add(node);
        }

        return nodes;
    }

    // The materials that the faces use, with their index in the scene.
    private static Dictionary<IOMaterial, int> AddMaterials(Scene scene, IOModel model)
    {
        Dictionary<IOMaterial, int> indices = [];

        foreach (var source in model.UsedMaterials)
        {
            var material = new Material
            {
                Name = source.Name,
                ColorDiffuse = Vector4.One,
                IsTwoSided = source.DoubleSided,
                TextureDiffuse = new TextureSlot(
                    Path.GetFileName(source.Path), TextureType.Diffuse, 0, TextureMapping.FromUV, 0, 1.0f, TextureOperation.Multiply, TextureWrapMode.Clamp, TextureWrapMode.Clamp, 0)
            };

            // Only glTF has a word for it: without it, the transparent pixels of the textures are drawn in the color that they hide.
            material.AddProperty(new MaterialProperty("$mat.gltf.alphaMode", source.AdditiveBlending ? "BLEND" : "MASK"));

            indices.Add(source, scene.MaterialCount);
            scene.Materials.Add(material);
        }

        // The faces of the bones without a mesh need a material too.
        if (scene.MaterialCount == 0)
            scene.Materials.Add(new Material { Name = Graphics.Material.Material_Opaque });

        return indices;
    }

    private static void AddMeshes(Scene scene, Node node, IOMesh source, IReadOnlyDictionary<IOMaterial, int> materials, IOGeometrySettings settings, ModelAxes axes)
    {
        // A mesh without own colors has the neutral one at every vertex, which a file does not need.
        bool hasColors = settings.UseVertexColor && source.Colors.Exists(static color => color != Vector4.One);
        bool isEmpty = true;

        foreach (var (material, submesh) in source.Submeshes.Where(static submesh => submesh.Value.Polygons.Count > 0))
        {
            var mesh = new Mesh(node.Name, PrimitiveType.Triangle) { MaterialIndex = materials[material] };

            foreach (var polygon in submesh.Polygons)
            {
                int first = mesh.VertexCount;

                foreach (int index in settings.InvertFaces ? polygon.Indices.AsEnumerable().Reverse() : polygon.Indices)
                {
                    mesh.Vertices.Add(axes.PositionToFile(source.Positions[index]));
                    mesh.TextureCoordinateChannels[0].Add(new Vector3(source.UV[index].X, 1.0f - source.UV[index].Y, 0.0f));

                    if (source.Normals.Count == source.Positions.Count)
                        mesh.Normals.Add(NormalizeOrUp(axes.Turn(source.Normals[index])));

                    if (hasColors)
                        mesh.VertexColorChannels[0].Add(ToFileColor(source.Colors[index]));
                }

                mesh.Faces.Add(new Face([.. Enumerable.Range(first, polygon.Indices.Count)]));

                if (polygon.Indices.Count > 3)
                    mesh.PrimitiveType |= PrimitiveType.Polygon;
            }

            Add(mesh);
        }

        if (isEmpty)
        {
            var mesh = new Mesh(node.Name, PrimitiveType.Triangle) { MaterialIndex = 0 };

            mesh.Vertices.AddRange(s_pointFace);
            mesh.Normals.AddRange([Vector3.UnitY, Vector3.UnitY, Vector3.UnitY]);
            mesh.TextureCoordinateChannels[0].AddRange(s_pointFace);
            mesh.Faces.Add(new Face([0, 1, 2]));
            Add(mesh);
        }

        void Add(Mesh mesh)
        {
            mesh.UVComponentCount[0] = 2;
            node.MeshIndices.Add(scene.MeshCount);
            scene.Meshes.Add(mesh);
            isEmpty = false;
        }
    }

    private static Animation CreateAnimation(string name, WadAnimation source, IReadOnlyList<Node> nodes, WadMoveable moveable, ModelAxes axes, int ticksPerSecond)
    {
        // The importers of the 3D programs, and that of WadTool, take no animation without a length.
        IReadOnlyList<WadKeyFrame> keyFrames = source.KeyFrames.Count == 1 ? [source.KeyFrames[0], source.KeyFrames[0]] : source.KeyFrames;
        double ticksPerKeyFrame = Math.Max((int)source.FrameRate, 1) * (double)ticksPerSecond / FramesPerSecond;
        var animation = new Animation { Name = name, TicksPerSecond = ticksPerSecond, DurationInTicks = (keyFrames.Count - 1) * ticksPerKeyFrame };

        for (int i = 0; i < nodes.Count; i++)
        {
            var channel = new NodeAnimationChannel { NodeName = nodes[i].Name };
            var previous = Quaternion.Identity;

            for (int k = 0; k < keyFrames.Count; k++)
            {
                double time = k * ticksPerKeyFrame;
                var rotation = axes.Turn(GetRotation(keyFrames[k], i));

                // Both signs are the same rotation; with the sign of the key before, the way between the two is the short one, as in the game.
                if (Quaternion.Dot(previous, rotation) < 0.0f)
                    rotation = -rotation;

                previous = rotation;

                channel.PositionKeys.Add(new VectorKey(time, axes.PositionToFile(GetJoint(moveable, keyFrames[k], i)), AnimationInterpolation.Linear));
                channel.RotationKeys.Add(new QuaternionKey(time, rotation, AnimationInterpolation.Linear));

                // The Collada exporter leaves out a track that has not all three at each key.
                channel.ScalingKeys.Add(new VectorKey(time, Vector3.One, AnimationInterpolation.Linear));
            }

            animation.NodeAnimationChannels.Add(channel);
        }

        return animation;
    }

    // A name that an earlier animation has gets a number, because the programs and the importer choose an animation by its name.
    private static IReadOnlyList<string> GetUniqueNames(IReadOnlyList<WadAnimation> animations)
    {
        HashSet<string> taken = new(StringComparer.OrdinalIgnoreCase);
        List<string> names = [];

        foreach (var animation in animations)
        {
            string name = string.IsNullOrWhiteSpace(animation.Name) ? "Animation" : animation.Name.Trim();
            string unique = name;

            for (int number = 2; !taken.Add(unique); number++)
                unique = name + " (" + number.ToString(CultureInfo.InvariantCulture) + ")";

            names.Add(unique);
        }

        return names;
    }

    private static Vector3 NormalizeOrUp(Vector3 normal)
        => normal.LengthSquared() > 0.0f ? Vector3.Normalize(normal) : Vector3.UnitY;

    // The neutral light of a wad is 1 and its brightest is 2, which is 1 in the files.
    private static Vector4 ToFileColor(Vector4 color)
        => new(Vector3.Clamp(new Vector3(color.X, color.Y, color.Z) / 2.0f, Vector3.Zero, Vector3.One), color.W);
}
