using Nickelony.Toolkit.Commands;
using System.IO;
using System.Numerics;
using TestSupport;
using TombLib.Utils;
using TombLib.Wad;
using WadTool.Commands;

namespace WadTool.Tests.Commands;

/// <summary>
/// The commands that read and change the faces, the vertices and the properties of one mesh, and the lights of a static: what is left out stays, one edit is one step, and a value that the
/// editors do not allow is refused.
/// </summary>
/// <remarks>Every mesh of the fixture has a quad, a triangle with the shine 5, and an additive double-sided quad with the shine 9.</remarks>
[TestClass]
[DoNotParallelize]
public sealed class WadMeshCommandTests : WadCommandTestBase
{
    private static readonly WadObjectIdArgument s_lara = new(WadObjectIdArgument.Moveable, WadFixture.RichMoveableId);
    private static readonly WadObjectIdArgument s_static = new(WadObjectIdArgument.Static, 5);
    private static readonly WadObjectIdArgument s_dynamicStatic = new(WadObjectIdArgument.Static, 6);

    [TestMethod]
    public void TheFacesAreReadWithTheirTexture_AndTheFiltersChooseThem()
    {
        var all = GetFaces(new(s_lara, 1));
        var textures = Get<TextureList>(WadToolCommandIds.TexturesList, new ObjectArguments(s_lara));

        Assert.AreEqual((3, 3, 0, textures.Fingerprint), (all.Total, all.Matches, all.Remaining, all.TexturesFingerprint));
        CollectionAssert.AreEqual(new[] { 4, 3, 4 }, all.Faces.Select(static face => face.Vertices.Count).ToArray());
        CollectionAssert.AreEqual(new[] { 4, 3, 4 }, all.Faces.Select(static face => face.Corners.Count).ToArray());
        Assert.AreEqual((1, true, BlendMode.Additive, 9), (all.Faces[2].Texture, all.Faces[2].DoubleSided, all.Faces[2].BlendMode, all.Faces[2].Shine));
        Assert.AreEqual(1.0f, new Vector3(all.Faces[1].Normal.X, all.Faces[1].Normal.Y, all.Faces[1].Normal.Z).Length(), 0.001f);

        CollectionAssert.AreEqual(new[] { 2 }, Indices(new(s_lara, 1, BlendMode: BlendMode.Additive)));
        CollectionAssert.AreEqual(new[] { 0, 1 }, Indices(new(s_lara, 1, DoubleSided: false)));
        CollectionAssert.AreEqual(new[] { 1, 2 }, Indices(new(s_lara, 1, Shiny: true)));
        CollectionAssert.AreEqual(new[] { 0, 1, 2 }, Indices(new(s_lara, 1, Texture: 1)));
        CollectionAssert.AreEqual(System.Array.Empty<int>(), Indices(new(s_lara, 1, Texture: 0)));
        CollectionAssert.AreEqual(System.Array.Empty<int>(), Indices(new(s_lara, 1, Within: new BoxValue(0, 0, 0, 1, 1, 1))));

        var page = GetFaces(new(s_lara, Skin: true, Offset: 1, Limit: 1));

        Assert.AreEqual((1, 1, 1), (page.Faces.Count, page.Faces[0].Index, page.Remaining));

        AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.MeshGetFaces, new GetFacesArguments(s_lara));
        AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.MeshGetFaces, new GetFacesArguments(s_lara, 1, Skin: true));
        AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.MeshGetFaces, new GetFacesArguments(s_static, Skin: true));
        AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.MeshGetFaces, new GetFacesArguments(s_lara, 1, Limit: 201));
        AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.MeshGetFaces, new GetFacesArguments(s_lara, 1, Texture: 7));
    }

    [TestMethod]
    public void AnAttributeIsWrittenOnTheNamedFaces_AndTheOthersStay()
    {
        string dump = Dump();
        var before = GetFaces(new(s_static));

        var result = Edit(WadToolCommandIds.MeshSetFaces, new SetFacesArguments(s_static, Faces: [0, 2], Shine: 9, Fingerprint: before.Fingerprint));
        var after = GetFaces(new(s_static));

        Assert.AreEqual((true, 1, after.Fingerprint), (result.Changed, result.ChangedFaces, result.Fingerprint), "The face 2 had the shine already.");
        Assert.AreEqual(9, after.Faces[0].Shine);
        AssertSameTexture(before.Faces[0], after.Faces[0]);
        Assert.AreEqual((BlendMode.Additive, true), (after.Faces[2].BlendMode, after.Faces[2].DoubleSided));
        AssertOneStep(dump);

        AssertFails(CommandRunOutcome.Failed, WadToolCommandIds.MeshSetFaces, new SetFacesArguments(s_static, Faces: [0], Shine: 1, Fingerprint: before.Fingerprint));
    }

    [TestMethod]
    public void ATextureOfAnotherObjectGoesOnEveryFace_AndTheAttributesStay()
    {
        var result = Edit(WadToolCommandIds.MeshSetFaces, new SetFacesArguments(
            s_static,
            All: true,
            Texture: new FaceTexture(s_dynamicStatic, Index: 0, Rectangle: new PixelRectangle(32, 8, 16, 24))));

        var faces = GetFaces(new(s_static)).Faces;

        Assert.AreEqual(3, result.ChangedFaces);
        Assert.AreSame(Wad.Statics[new WadStaticId(6)].Mesh.Polys[0].Texture.Texture, Wad.Statics[new WadStaticId(5)].Mesh.Polys[0].Texture.Texture);
        CollectionAssert.AreEqual(new TextureCorner[] { new(32, 32), new(32, 8), new(48, 8), new(48, 32) }, faces[0].Corners.ToArray());
        CollectionAssert.AreEqual(new TextureCorner[] { new(32, 32), new(32, 8), new(48, 8) }, faces[1].Corners.ToArray());
        Assert.AreEqual((BlendMode.Additive, true, 9), (faces[2].BlendMode, faces[2].DoubleSided, faces[2].Shine));
    }

    [TestMethod]
    public void AnImageFileBecomesATextureOfTheWad()
    {
        string file = Path.Combine(Path.GetTempPath(), "WadMeshCommandTests-" + System.Guid.NewGuid().ToString("N") + ".png");

        try
        {
            var image = ImageC.CreateNew(12, 10);
            image.Fill(new ColorC(10, 20, 30, 255));
            image.SaveToFile(file);

            _ = Edit(WadToolCommandIds.MeshSetFaces, new SetFacesArguments(s_lara, 0, Faces: [0], Texture: new FaceTexture(Path: file)));

            var textures = Get<TextureList>(WadToolCommandIds.TexturesList, new ObjectArguments(s_lara)).Textures;

            Assert.IsTrue(textures.Any(static texture => (texture.Width, texture.Height, texture.Polygons, texture.External) == (12, 10, 1, null)));

            AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.MeshSetFaces, new SetFacesArguments(s_lara, 0, Faces: [0], Texture: new FaceTexture(Path: file, Index: 0)));
            AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.MeshSetFaces, new SetFacesArguments(s_lara, 0, Faces: [0], Texture: new FaceTexture(Path: file, Rectangle: new PixelRectangle(0, 0, 13, 5))));
        }
        finally
        {
            File.Delete(file);
        }
    }

    [TestMethod]
    public void BadEditsOfFacesAreRefused()
    {
        SetFacesArguments[] refused =
        [
            new(s_static, Shine: 3),
            new(s_static, Faces: [0], All: true, Shine: 3),
            new(s_static, Faces: [], Shine: 3),
            new(s_static, Faces: [3], Shine: 3),
            new(s_static, Faces: [0]),
            new(s_static, Faces: [0], Shine: 64),
            new(s_static, Faces: [0], BlendMode: BlendMode.Distortion),
            new(s_static, Faces: [0], Texture: new FaceTexture()),
            new(s_static, Faces: [0], Texture: new FaceTexture(Index: 5)),
            new(s_static, Faces: [0], Texture: new FaceTexture(Index: 0, Rectangle: new PixelRectangle(-4, 0, 8, 8))),
            new(s_static, Faces: [0], Texture: new FaceTexture(Index: 0, Rectangle: new PixelRectangle(0, 0, 0, 8)))
        ];

        foreach (var arguments in refused)
            AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.MeshSetFaces, arguments);

        AssertFails(CommandRunOutcome.Failed, WadToolCommandIds.MeshSetFaces, new SetFacesArguments(s_static, Faces: [0], Texture: new FaceTexture(Index: 0, Fingerprint: "old")));
    }

    [TestMethod]
    public void TheVerticesAreReadWithTheirData_AndOnlyWhatIsGivenIsWritten()
    {
        string dump = Dump();
        var before = GetVertices(new(s_lara, 1));

        Assert.AreEqual((6, 6), (before.Total, before.Matches));
        Assert.AreEqual((3, 19), (before.Vertices[1].Glow, before.Vertices[1].Move));
        CollectionAssert.AreEqual(new BoneWeight[] { new(1, 0.75f), new(2, 0.25f) }, before.Vertices[1].Weights.ToArray());
        CollectionAssert.AreEqual(new[] { 1, 2, 4, 5 }, GetVertices(new(s_lara, 1, WeightedTo: 2)).Vertices.Select(static vertex => vertex.Index).ToArray());

        _ = Edit(WadToolCommandIds.MeshSetVertices, new SetVerticesArguments(s_lara, 1, Vertices: [1, 4], Move: 63, Weights: [new(3, 0.5f), new(0, 0.5f)], Fingerprint: before.Fingerprint));

        var after = GetVertices(new(s_lara, 1)).Vertices;

        Assert.AreEqual((3, 63, before.Vertices[1].Shade), (after[1].Glow, after[1].Move, after[1].Shade));
        CollectionAssert.AreEqual(new BoneWeight[] { new(3, 0.5f), new(0, 0.5f) }, after[1].Weights.ToArray());
        CollectionAssert.AreEqual(before.Vertices[2].Weights.ToArray(), after[2].Weights.ToArray());
        AssertOneStep(dump);
    }

    [TestMethod]
    public void AMeshWithoutEffectsGetsOnlyTheListThatIsWritten()
    {
        _ = Edit(WadToolCommandIds.MeshSetVertices, new SetVerticesArguments(s_static, Vertices: [2], Glow: 7));

        var mesh = Wad.Statics[new WadStaticId(5)].Mesh;

        CollectionAssert.AreEqual(new[] { 0, 0, 7, 0, 0, 0 }, mesh.VertexAttributes.ConvertAll(static attributes => attributes.Glow));
        Assert.IsFalse(mesh.HasWeights);

        _ = Edit(WadToolCommandIds.MeshSetVertices, new SetVerticesArguments(s_static, All: true, Shade: new ShadeValue(0.25f, 0.5f, 1)));

        Assert.IsTrue(GetVertices(new(s_static)).Vertices.All(static vertex => vertex.Shade == new ShadeValue(0.25f, 0.5f, 1)));
    }

    [TestMethod]
    public void BadEditsOfVerticesAreRefused()
    {
        SetVerticesArguments[] refused =
        [
            new(s_lara, 1, All: true),
            new(s_lara, 1, Glow: 3),
            new(s_lara, 1, Vertices: [6], Glow: 3),
            new(s_lara, 1, All: true, Glow: 64),
            new(s_lara, 1, All: true, Move: -1),
            new(s_lara, 1, All: true, Shade: new ShadeValue(0, 1.5f, 0)),
            new(s_lara, 1, All: true, Weights: []),
            new(s_lara, 1, All: true, Weights: [new(4, 1)]),
            new(s_lara, 1, All: true, Weights: [new(0, 0.5f)]),
            new(s_lara, 1, All: true, Weights: [new(0, 0.5f), new(0, 0.5f)]),
            new(s_static, All: true, Weights: [new(0, 1)])
        ];

        foreach (var arguments in refused)
            AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.MeshSetVertices, arguments);
    }

    [TestMethod]
    public void ThePropertiesOfAMeshAreWritten_AndSentBackTheyAreNoStep()
    {
        string dump = Dump();
        var result = Edit(WadToolCommandIds.MeshSetProperties, new SetMeshPropertiesArguments(s_lara, 2, Hidden: true, Sphere: new SphereValue(1, 2, 3, 400)));

        Assert.AreEqual((true, new SphereValue(1, 2, 3, 400)), (result.Mesh.Hidden, result.Mesh.Sphere));
        Assert.IsFalse(Edit(WadToolCommandIds.MeshSetProperties, new SetMeshPropertiesArguments(s_lara, 2, Hidden: true, Sphere: result.Mesh.Sphere)).Changed);
        AssertOneStep(dump);

        var fitted = Edit(WadToolCommandIds.MeshSetProperties, new SetMeshPropertiesArguments(s_lara, 2, FitSphere: true, Normals: NormalCalculation.Weighted));
        var mesh = Wad.Moveables[new WadMoveableId(WadFixture.RichMoveableId)].Bones[2].Mesh;

        Assert.AreEqual(mesh.CalculateBoundingSphere().Radius, fitted.Mesh.Sphere.Radius);
        Assert.AreEqual(mesh.VertexPositions.Count, mesh.VertexNormals.Count);

        AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.MeshSetProperties, new SetMeshPropertiesArguments(s_lara, 2));
        AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.MeshSetProperties, new SetMeshPropertiesArguments(s_lara, 2, Sphere: new SphereValue(0, 0, 0, -1)));
        AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.MeshSetProperties, new SetMeshPropertiesArguments(s_lara, 2, Sphere: new SphereValue(0, 0, 0, 1), FitSphere: true));
    }

    [TestMethod]
    public void TheShadesBecomeEffects()
    {
        _ = Edit(WadToolCommandIds.MeshSetVertices, new SetVerticesArguments(s_static, All: true, Shade: new ShadeValue(0.25f, 0.25f, 0.25f)));
        _ = Edit(WadToolCommandIds.MeshSetProperties, new SetMeshPropertiesArguments(s_static, ShadesToEffects: true));

        Assert.IsTrue(GetVertices(new(s_static)).Vertices.All(static vertex => vertex is { Move: > 0, Glow: 0, Shade: null }));
        Assert.IsFalse(Edit(WadToolCommandIds.MeshSetProperties, new SetMeshPropertiesArguments(s_static, ShadesToEffects: true)).Changed, "The shades are gone, and the effects stay.");
    }

    [TestMethod]
    public void AVertexWithoutAUsableNormalIsStillRead()
    {
        var mesh = Wad.Statics[new WadStaticId(5)].Mesh;
        mesh.VertexPositions.Add(new Vector3(5, 5, 5));
        mesh.VertexNormals.Add(new Vector3(float.NaN));
        mesh.VertexColors.Add(Vector3.One);

        Assert.IsNull(GetVertices(new(s_static)).Vertices[^1].Normal);

        _ = Edit(WadToolCommandIds.MeshSetProperties, new SetMeshPropertiesArguments(s_static, Normals: NormalCalculation.Weighted));

        var vertices = GetVertices(new(s_static)).Vertices;

        Assert.AreEqual(new PointValue(0, 0, 0), vertices[^1].Normal, "No face uses the vertex.");
        Assert.AreNotEqual(new PointValue(0, 0, 0), vertices[0].Normal);
    }

    [TestMethod]
    public void TheLightsOfAStaticLightItsVertices_AndComeBack()
    {
        string dump = Dump();
        StaticLight[] lights = [new(0, 0, 1000, 4, 2)];

        var details = Get<ObjectDetails>(WadToolCommandIds.StaticSetLights, new SetStaticLightsArguments(s_static, lights, 51)).Static!;

        Assert.AreEqual(51, details.AmbientLight);
        CollectionAssert.AreEqual(lights, details.Lights.ToArray());

        var mesh = Wad.Statics[new WadStaticId(5)].Mesh;

        Assert.IsTrue(mesh.VertexColors.All(static color => color.X >= 0.1999f) && mesh.VertexColors.Any(static color => color.X > 0.21f));
        AssertOneStep(dump);

        _ = Get<ObjectDetails>(WadToolCommandIds.StaticSetLights, new SetStaticLightsArguments(s_static, details.Lights));
        Assert.AreEqual(1, Steps, "The same lights are no step.");
    }

    [TestMethod]
    public void BadLightsAreRefused()
    {
        AssertFails(CommandRunOutcome.Failed, WadToolCommandIds.StaticSetLights, new SetStaticLightsArguments(s_dynamicStatic, []));
        AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.StaticSetLights, new SetStaticLightsArguments(s_lara, []));
        AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.StaticSetLights, new SetStaticLightsArguments(s_static, [new(0, 0, 0, 257)]));
        AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.StaticSetLights, new SetStaticLightsArguments(s_static, [new(0, 0, 0, 1, 129)]));
        AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.StaticSetLights, new SetStaticLightsArguments(s_static, [], 256));
        AssertFails(CommandRunOutcome.InvalidArguments, WadToolCommandIds.StaticSetLights, new SetStaticLightsArguments(s_static, [.. Enumerable.Repeat(new StaticLight(0, 0, 0), 65)]));
    }

    private static void AssertSameTexture(FaceInfo before, FaceInfo after)
    {
        Assert.AreEqual((before.Texture, before.BlendMode, before.DoubleSided), (after.Texture, after.BlendMode, after.DoubleSided));
        CollectionAssert.AreEqual(before.Corners.ToArray(), after.Corners.ToArray());
    }

    private int[] Indices(GetFacesArguments arguments)
        => [.. GetFaces(arguments).Faces.Select(static face => face.Index)];

    private FacePage GetFaces(GetFacesArguments arguments)
        => Get<FacePage>(WadToolCommandIds.MeshGetFaces, arguments);

    private VertexPage GetVertices(GetVerticesArguments arguments)
        => Get<VertexPage>(WadToolCommandIds.MeshGetVertices, arguments);

    private MeshEditResult Edit(string id, object arguments)
        => Get<MeshEditResult>(id, arguments);
}
