using System.Numerics;
using TombLib.LevelData.Lighting;
using TombLib.Wad;

namespace TombLib.Data.Tests.LevelData.Lighting;

/// <summary>The shades that a static gets from its lights, which the static editor and the agent commands share.</summary>
[TestClass]
public sealed class StaticLightingTests
{
    private const float Tolerance = 0.0001f;

    [TestMethod]
    public void ALightShinesOnWhatFacesIt_WeakerWithTheDistance_UpToItsRadius()
    {
        // One sector is 1024 units, so the light of radius 1 above the origin is at half its strength at 512 units.
        var wadStatic = Static(Vector3.Zero, Vector3.UnitY, new WadLight(new Vector3(0.0f, 512.0f, 0.0f), 1.0f, 0.5f));

        AddVertex(wadStatic.Mesh, Vector3.Zero, -Vector3.UnitY);
        AddVertex(wadStatic.Mesh, new Vector3(0.0f, -512.0f, 0.0f), Vector3.UnitY);
        AddVertex(wadStatic.Mesh, Vector3.Zero, Vector3.Zero);

        StaticLighting.Apply(wadStatic);

        Assert.AreEqual(4, wadStatic.Mesh.VertexColors.Count);
        Assert.AreEqual(0.2f + 0.25f, wadStatic.Mesh.VertexColors[0].X, Tolerance);
        Assert.AreEqual(0.2f, wadStatic.Mesh.VertexColors[1].X, Tolerance, "The vertex faces away.");
        Assert.AreEqual(0.2f, wadStatic.Mesh.VertexColors[2].X, Tolerance, "The vertex is at the end of the radius.");
        Assert.AreEqual(0.2f, wadStatic.Mesh.VertexColors[3].X, Tolerance, "A vertex without a normal has the ambient light only.");
    }

    [TestMethod]
    public void TheShadeEndsAtWhite_AndTheOldShadesAreReplaced()
    {
        var wadStatic = Static(Vector3.Zero, Vector3.UnitY, new WadLight(new Vector3(0.0f, 1.0f, 0.0f), 4.0f, 100.0f));
        wadStatic.Mesh.VertexColors.Add(new Vector3(0.1f, 0.2f, 0.3f));

        StaticLighting.Apply(wadStatic);

        Assert.AreEqual(1, wadStatic.Mesh.VertexColors.Count);
        Assert.AreEqual(Vector3.One, wadStatic.Mesh.VertexColors[0]);
    }

    [TestMethod]
    public void AMovedStaticIsLitWhereItStands()
    {
        var wadStatic = Static(Vector3.Zero, Vector3.UnitY, new WadLight(new Vector3(0.0f, 512.0f, 0.0f), 1.0f, 0.5f));

        StaticLighting.Apply(wadStatic, Matrix4x4.CreateTranslation(0.0f, -5000.0f, 0.0f));
        Assert.AreEqual(0.2f, wadStatic.Mesh.VertexColors[0].X, Tolerance);

        StaticLighting.Apply(wadStatic, null, Matrix4x4.CreateRotationX(float.Pi));
        Assert.AreEqual(0.2f, wadStatic.Mesh.VertexColors[0].X, Tolerance, "The normal turned away from the light.");
    }

    private static WadStatic Static(Vector3 position, Vector3 normal, WadLight light)
    {
        var wadStatic = new WadStatic(new WadStaticId(1)) { Mesh = new WadMesh(), AmbientLight = 51 };

        wadStatic.Lights.Add(light);
        AddVertex(wadStatic.Mesh, position, normal);

        return wadStatic;
    }

    private static void AddVertex(WadMesh mesh, Vector3 position, Vector3 normal)
    {
        mesh.VertexPositions.Add(position);
        mesh.VertexNormals.Add(normal);
    }
}
