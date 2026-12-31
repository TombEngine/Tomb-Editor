using TestSupport;
using TombLib.Wad;
using WadTool.Features.Dialogs.MeshEditor;

namespace WadTool.Tests.Features.Dialogs.MeshEditor;

/// <summary>
/// The mesh list of the mesh editor: focusing an object selects its first mesh and opens the way to it, the search by name wraps around, and the mesh that the editor shows goes
/// back into the place of the selected node.
/// </summary>
[TestClass]
public sealed class MeshEditorTreeTests
{
    [TestMethod]
    public void FocusingAnObjectSelectsItsFirstMesh_OpensTheWayToIt_AndScrollsToIt()
    {
        var wad = Wad();
        var tree = new MeshEditorTree(wad);
        int scrolls = 0;
        tree.EnsureSelectionVisible += () => scrolls++;
        tree.Build();

        tree.Focus(new WadStaticId(6));

        var statics = tree.RootNodes[1];
        var staticNode = statics.Children[1];
        Assert.IsTrue(staticNode.Children.Single().IsSelected);
        Assert.IsTrue(staticNode.IsExpanded && statics.IsExpanded);
        Assert.IsFalse(tree.RootNodes[0].IsExpanded, "The other group stays closed.");
        Assert.AreEqual(1, scrolls);

        tree.Focus(new WadSpriteSequenceId(463));

        Assert.AreEqual(1, scrolls, "An object without meshes in the list selects nothing.");
    }

    [TestMethod]
    public void TheSearchSelectsTheNextNodeWhoseTextHoldsTheText_AndStartsAgainAtTheTopAfterTheLast()
    {
        var tree = new MeshEditorTree(Wad());
        tree.Build();
        tree.SearchText = "s5";

        tree.SearchCommand.Execute(null);
        var first = tree.Leaves.Single(node => node.IsSelected);
        first.IsSelected = false;

        tree.SearchCommand.Execute(null);

        Assert.AreEqual("S5", first.Text);
        Assert.IsTrue(tree.RootNodes[1].IsExpanded && tree.RootNodes[1].Children[0].IsExpanded, "The way to the match is open.");
        Assert.IsTrue(first.IsSelected, "The only match is found again after the end of the list.");
    }

    [TestMethod]
    public void AMeshPutIntoTheSelectedNodeTakesThePlaceOfTheOldOneInItsObject()
    {
        var wad = Wad();
        var tree = new MeshEditorTree(wad);
        tree.Build();
        var replacement = WadFixture.Mesh("New", 4, WadFixture.CheckerTexture(8, 8), 1, WadMeshLightingType.Normals);

        Assert.IsFalse(tree.Put(replacement), "Before a mesh is selected nothing is put.");

        var node = tree.RootNodes[1].Children[0].Children.Single();
        tree.CurrentNode = node;

        Assert.IsTrue(tree.Put(replacement));
        Assert.AreSame(replacement, wad.Statics[new WadStaticId(5)].Mesh);
        Assert.AreSame(replacement, node.WadMesh);
    }

    private static Wad2 Wad()
    {
        var texture = WadFixture.CheckerTexture(32, 32);
        var wad = new Wad2();
        wad.Moveables.Add(new WadMoveableId(35), WadFixture.SimpleMoveable(35, texture, texture));
        wad.Statics.Add(new WadStaticId(5), WadFixture.Static(5, texture, WadMeshLightingType.Normals));
        wad.Statics.Add(new WadStaticId(6), WadFixture.Static(6, texture, WadMeshLightingType.Normals));
        return wad;
    }
}
