using System.Linq;
using System.Numerics;
using System.Reflection;
using TestSupport;
using TombLib.Wad;

namespace TombLib.Data.Tests.Wad;

/// <summary>A mesh takes over the content of a copy that was made of it before.</summary>
[TestClass]
public sealed class WadMeshContentTests
{
    [TestMethod]
    public void TheContentOfACopyBringsEveryPropertyBack()
    {
        var texture = WadFixture.CheckerTexture(32, 32);
        var mesh = WadFixture.Mesh("Mesh", 5, texture, 1, WadMeshLightingType.VertexColors, skinned: true);
        mesh.GenerateMissingVertexData();
        PropertyInfo[] properties = [.. typeof(WadMesh).GetProperties().Where(static property => property.CanWrite)];
        object[] before = [.. properties.Select(property => property.GetValue(mesh))];
        var hash = mesh.Hash;
        var copy = mesh.Clone();

        foreach (var property in properties)
            property.SetValue(mesh, property.GetValue(new WadMesh { Name = "Other", Hidden = !copy.Hidden }));

        mesh.TakeContent(copy);

        Assert.AreEqual(hash, mesh.Hash);

        foreach (var (property, value) in properties.Zip(before))
        {
            if (value is System.Collections.ICollection values)
                CollectionAssert.AreEqual(values, (System.Collections.ICollection)property.GetValue(mesh), property.Name);
            else
                Assert.AreEqual(value, property.GetValue(mesh), property.Name);
        }
    }

    [TestMethod]
    public void AMeshWithoutVertices_HasAnEmptyBox()
        => Assert.AreEqual(default, new WadMesh().CalculateBoundingBox(Matrix4x4.Identity));
}
