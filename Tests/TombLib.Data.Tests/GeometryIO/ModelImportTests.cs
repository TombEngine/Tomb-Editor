#nullable enable

using System.Globalization;
using System.Numerics;
using System.Text;
using TestSupport;
using TombLib.Data.Tests.Infrastructure;
using TombLib.GeometryIO;
using TombLib.Utils;
using TombLib.Wad;
using static TestSupport.Invariant;

namespace TombLib.Data.Tests.GeometryIO;

/// <summary>What becomes of a 3D file: the model that the importer reads, and the meshes of a wad that are made from it.</summary>
[TestClass]
public sealed class ModelImportTests
{
    private static readonly string s_goldenFolder = Path.Combine(Golden.RepositoryRoot, "Tests", "TombLib.Data.Tests", "GeometryIO", "Goldens");

    // No more than four bones hold a vertex here, and one of them hardly.
    private static readonly float[][] s_weightsOfFourBones = [[1, 0, 0, 0, 0], [0, 0.25f, 0, 0.75f, 0], [0.4f, 0.1f, 0.2f, 0, 0.3f], [0, 0.5f, 0.002f, 0.498f, 0]];

    private string _folder = string.Empty;

    [TestInitialize]
    public void CreateFolder()
        => _folder = Directory.CreateTempSubdirectory("ModelImport-").FullName;

    [TestCleanup]
    public void DeleteFolder()
        => Directory.Delete(_folder, true);

    [TestMethod]
    [DataRow("Defaults")]
    [DataRow("FileOrder")]
    [DataRow("Turned")]
    [DataRow("Untextured")]
    public void AModelWithSeveralMaterialsIsReadAsTheGoldenSays(string settings)
        => VerifyModel("Parts." + settings, ModelFiles.WriteParts(_folder), Settings(settings));

    [TestMethod]
    [DataRow("Defaults", false)]
    [DataRow("Defaults", true)]
    [DataRow("Turned", false)]
    [DataRow("Untextured", false)]
    public void AModelWithSeveralMaterialsBecomesTheMeshesOfTheGolden(string settings, bool mergeIntoOne)
        => VerifyMeshes("Parts." + settings + (mergeIntoOne ? ".Merged" : string.Empty), ModelFiles.WriteParts(_folder), Settings(settings), mergeIntoOne);

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void EachObjectOfAFileIsOneMesh_WhateverItsMaterialsAndFaces(bool sortByName)
    {
        List<WadMesh> meshes = ReadMeshes(ModelFiles.WriteBones(_folder), new IOGeometrySettings { SortByName = sortByName }, false);

        // The faces are named by the number of their corners.
        Assert.AreEqual("Bone_1:34 Bone_2:333 Bone_10:3434", string.Join(' ', meshes.Select(static mesh => mesh.Name + ":" + string.Concat(mesh.Polys.Select(static polygon => CornersOf(polygon).Count())))));
    }

    [TestMethod]
    [DataRow(true, false)]
    [DataRow(true, true)]
    [DataRow(false, false)]
    [DataRow(false, true)]
    public void AnObjectWhoseMaterialsDoNotAllHaveColorsIsReadWithoutColors(bool isFirstColored, bool mergeIntoOne)
    {
        string path = ModelFiles.WriteHalfColored(_folder, isFirstColored);
        WadMesh mesh = ReadMeshes(path, new IOGeometrySettings { ProcessUntexturedGeometry = true }, mergeIntoOne).Single();

        Assert.AreEqual(2, mesh.Polys.Count);
        Assert.AreEqual(0, mesh.VertexColors.Count);
    }

    [TestMethod]
    public void ASkinnedModelIsReadAsTheGoldenSays()
        => VerifyModel("Skinned", ModelFiles.WriteSkinned(_folder, s_weightsOfFourBones), new IOGeometrySettings());

    [TestMethod]
    public void ASkinnedModelBecomesTheMeshOfTheGolden()
        => VerifyMeshes("Skinned", ModelFiles.WriteSkinned(_folder, s_weightsOfFourBones), new IOGeometrySettings(), false);

    // A wad has room for four bones on a vertex.
    [TestMethod]
    public void AVertexThatFiveBonesHoldKeepsTheFourStrongest()
    {
        string path = ModelFiles.WriteSkinned(_folder, [[0.4f, 0.3f, 0.15f, 0.1f, 0.05f], [0.05f, 0.1f, 0.15f, 0.3f, 0.4f], [0.2f, 0.2f, 0.2f, 0.2f, 0.2f], [0.5f, 0.003f, 0.2f, 0.2f, 0.097f]]);
        List<VertexWeight> weights = ReadMeshes(path, new IOGeometrySettings(), true).Single().VertexWeights;

        // The faces name the vertices in the order of the file. The bones stay in their order, the last one first.
        Assert.AreEqual("3:0.1053 2:0.1579 1:0.3158 0:0.4211", Describe(weights[0]));
        Assert.AreEqual("4:0.4211 3:0.3158 2:0.1579 1:0.1053", Describe(weights[1]));
        Assert.AreEqual("4:0.2500 3:0.2500 2:0.2500 1:0.2500", Describe(weights[2]));
        Assert.AreEqual("4:0.0973 3:0.2006 2:0.2006 0:0.5015", Describe(weights[3]));
    }

    [TestMethod]
    public void AnAnimationIsReadAsTheGoldenSays()
        => VerifyModel("Animated", ModelFiles.WriteAnimated(_folder), new IOGeometrySettings { ProcessGeometry = false, ProcessAnimations = true });

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void AVertexThatTheFileHasSeveralTimesIsThereOnce(bool isSkinned)
    {
        // The triangle of the skinned model has the places of three corners of the square; the second one follows other bones there.
        string path = isSkinned
            ? ModelFiles.WriteSkinned(_folder, [[1, 0, 0, 0, 0], [0, 0.25f, 0, 0.75f, 0], [0.5f, 0, 0.25f, 0, 0.25f], [0, 0.5f, 0, 0.5f, 0], [1, 0, 0, 0, 0], [0, 0.5f, 0, 0.5f, 0], [0.5f, 0, 0.25f, 0, 0.25f]])
            : ModelFiles.WriteDoubledVertices(_folder);
        IOModel source = ReadModel(path, new IOGeometrySettings());
        WadMesh mesh = ReadMeshes(path, new IOGeometrySettings(), true).Single();
        var expected = new List<(Vector3 Position, Vector3 Normal, Vector3 Color, string Bones)>();
        var corners = new List<int>();

        // The plain rule: a corner takes the first vertex that is equal to it in everything, or adds one.
        foreach (IOMesh part in source.Meshes)
        {
            foreach (int index in ReadPolygons(part).SelectMany(static polygon => polygon.Indices))
            {
                var position = Round(part.Positions[index]);
                var normal = Round(part.Normals[index]);
                Vector3 color = isSkinned ? Vector3.Zero : part.Colors[index].To3();
                string bones = isSkinned ? string.Join(' ', part.Weights[index].OrderByDescending(static bone => bone.Key).Select(static bone => I(bone.Key) + ":" + F(bone.Value))) : string.Empty;
                int known = expected.FindIndex(other => other.Position == position && other.Normal == normal && other.Color == color && other.Bones == bones);

                if (known < 0)
                {
                    known = expected.Count;
                    expected.Add((position, normal, color, bones));
                }

                corners.Add(known);
            }
        }

        int cornerCount = source.Meshes.Sum(static part => part.Positions.Count);
        int placeCount = expected.Select(static vertex => vertex.Position).Distinct().Count();

        Assert.IsTrue(expected.Count < cornerCount, "The model has doubled vertices.");
        Assert.IsTrue(expected.Count > placeCount, "The model has different vertices at one place.");

        CollectionAssert.AreEqual(corners, mesh.Polys.SelectMany(CornersOf).ToList());
        CollectionAssert.AreEqual(expected.ConvertAll(static vertex => Bits(vertex.Position)), mesh.VertexPositions.ConvertAll(Bits));
        CollectionAssert.AreEqual(expected.ConvertAll(static vertex => Bits(vertex.Normal)), mesh.VertexNormals.ConvertAll(Bits));

        if (isSkinned)
            CollectionAssert.AreEqual(expected.ConvertAll(static vertex => vertex.Bones), mesh.VertexWeights.ConvertAll(BonesOf));
        else
            CollectionAssert.AreEqual(expected.ConvertAll(static vertex => Bits(vertex.Color)), mesh.VertexColors.ConvertAll(Bits));

        static string BonesOf(VertexWeight weight)
            => string.Join(' ', Enumerable.Range(0, 4).Where(index => weight.Weight[index] > 0.0f).Select(index => I(weight.Index[index]) + ":" + F(weight.Weight[index])));

        static Vector3 Round(Vector3 value)
            => new((float)Math.Round(value.X, 3), (float)Math.Round(value.Y, 3), (float)Math.Round(value.Z, 3));

        // Tells zero from negative zero, which count as equal.
        static (int, int, int) Bits(Vector3 value)
            => (BitConverter.SingleToInt32Bits(value.X), BitConverter.SingleToInt32Bits(value.Y), BitConverter.SingleToInt32Bits(value.Z));
    }

    private static IOGeometrySettings Settings(string name)
        => name switch
        {
            "Defaults" => new IOGeometrySettings(),
            "FileOrder" => new IOGeometrySettings { SortByName = false, UseVertexColor = false, WrapUV = false },
            "Turned" => new IOGeometrySettings { SwapYZ = true, FlipX = true, FlipUV_V = false, InvertFaces = true, MappedUV = false, Scale = 2.0f },
            "Untextured" => new IOGeometrySettings { ProcessUntexturedGeometry = true },
            _ => throw new ArgumentOutOfRangeException(nameof(name), name, null)
        };

    private static void VerifyModel(string name, string path, IOGeometrySettings settings)
        => Golden.Verify(s_goldenFolder, "Model." + name, Describe(ReadModel(path, settings)));

    private static void VerifyMeshes(string name, string path, IOGeometrySettings settings, bool mergeIntoOne)
        => Golden.Verify(s_goldenFolder, "Meshes." + name, Describe(ReadMeshes(path, settings, mergeIntoOne)));

    private static IOModel ReadModel(string path, IOGeometrySettings settings)
        => BaseGeometryImporter.CreateForFile(path, settings, static texture => new WadTexture(ImageC.FromFile(texture))).ImportFromFile(path);

    private static List<WadMesh> ReadMeshes(string path, IOGeometrySettings settings, bool mergeIntoOne)
        => mergeIntoOne ? [WadMeshImporter.ImportMerged(path, settings, TextureArea.None, int.MaxValue)!] : WadMeshImporter.ImportEach(path, settings, TextureArea.None, int.MaxValue)!;

    private static IEnumerable<IOPolygon> ReadPolygons(IOMesh mesh)
        => mesh.Submeshes.Values.SelectMany(static submesh => submesh.Polygons);

    private static IEnumerable<int> CornersOf(WadPolygon polygon)
        => polygon.Shape == WadPolygonShape.Quad ? [polygon.Index0, polygon.Index1, polygon.Index2, polygon.Index3] : [polygon.Index0, polygon.Index1, polygon.Index2];

    private static string Describe(IOModel model)
    {
        var text = new StringBuilder();

        foreach (IOMaterial material in model.Materials)
            Line($"material {material.Name} picture={Name(material.Texture)} additive={material.AdditiveBlending} doubleSided={material.DoubleSided} shininess={I(material.Shininess)}");

        foreach (IOMesh mesh in model.Meshes)
        {
            Line($"mesh {mesh.Name} normals from the file={mesh.HasFileNormals}");
            Line("  positions " + string.Join(' ', mesh.Positions.Select(static value => V(value, 3))));
            Line("  normals " + string.Join(' ', mesh.Normals.Select(static value => V(value, 3))));
            Line("  uv " + string.Join(' ', mesh.UV.Select(static value => V(value, 2))));
            Line("  colors " + string.Join(' ', mesh.Colors.Select(static value => V(value.To3(), 3) + "/" + F(value.W, 3))));
            Line("  weights " + string.Join(" | ", mesh.Weights.Select(static bones => string.Join(' ', bones.Select(static bone => I(bone.Key) + ":" + F(bone.Value))))));

            foreach (IOSubmesh submesh in mesh.Submeshes.Values)
                Line($"  faces of {submesh.Material.Name}: " + string.Join(' ', submesh.Polygons.Select(static polygon => $"{polygon.Shape}({string.Join(',', polygon.Indices)})")));
        }

        foreach (IOAnimation animation in model.Animations)
        {
            Line($"animation {animation.Name} meshes={I(animation.NumNodes)}");

            foreach (IOFrame frame in animation.Frames)
                Line($"  offset {V(frame.Offset, 2)} angles {string.Join(' ', frame.Angles.Select(static angle => V(angle, 2)))}");
        }

        return text.ToString();

        void Line(string line)
            => text.Append(line).Append('\n');
    }

    private static string Describe(IReadOnlyList<WadMesh> meshes)
    {
        var text = new StringBuilder();

        foreach (WadMesh mesh in meshes)
        {
            Line($"mesh {mesh.Name} lighting={mesh.LightingType} box={V(mesh.BoundingBox.Minimum, 3)}{V(mesh.BoundingBox.Maximum, 3)} sphere={V(mesh.BoundingSphere.Center, 2)} {F(mesh.BoundingSphere.Radius, 2)}");
            Line("  positions " + string.Join(' ', mesh.VertexPositions.Select(static value => V(value, 3))));
            Line("  normals " + string.Join(' ', mesh.VertexNormals.Select(static value => V(value, 3))));
            Line("  colors " + string.Join(' ', mesh.VertexColors.Select(static value => V(value, 3))));
            Line("  weights " + string.Join(" | ", mesh.VertexWeights.Select(Describe)));

            foreach (WadPolygon polygon in mesh.Polys)
            {
                TextureArea area = polygon.Texture;

                Line($"  {polygon.Shape} {string.Join(',', CornersOf(polygon))} shine={I(polygon.ShineStrength)} picture={Name(area.Texture)} {area.BlendMode} doubleSided={area.DoubleSided} " +
                    $"uv={V(area.TexCoord0, 2)}{V(area.TexCoord1, 2)}{V(area.TexCoord2, 2)}{V(area.TexCoord3, 2)} parent={V(area.ParentArea.Start, 2)}{V(area.ParentArea.End, 2)}");
            }
        }

        return text.ToString();

        void Line(string line)
            => text.Append(line).Append('\n');
    }

    private static string Describe(VertexWeight weight)
        => string.Join(' ', weight.Index.Zip(weight.Weight, static (bone, value) => I(bone) + ":" + F(value)));

    private static string Name(Texture? texture)
        => texture?.Image is { } image ? string.Create(CultureInfo.InvariantCulture, $"{image.Width}x{image.Height}") : "none";
}
