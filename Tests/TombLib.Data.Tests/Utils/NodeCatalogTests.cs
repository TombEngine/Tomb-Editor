using System.IO;
using TombLib.LevelData.VisualScripting;
using TombLib.Utils;

namespace TombLib.Data.Tests.Utils;

/// <summary>An error in a node catalog costs the rest of its nodes, and the reader says in which file it is.</summary>
[TestClass]
public sealed class NodeCatalogTests
{
    private const string Good = """
        -- !Name "Open {0}"
        -- !Section "Doors"
        -- !Arguments "Moveables"

        LevelFuncs.Engine.Node.{0} = function(name)
        end

        """;

    private const string WithoutAnEqualsSign = """
        -- !Name "Broken"
        -- !Section "Doors"

        LevelFuncs.Engine.Node.Broken()

        """;

    [TestMethod]
    public void AnErrorInOneFile_IsNamedAndLeavesTheOtherFiles()
    {
        string folder = Directory.CreateTempSubdirectory("te-nodes-").FullName;

        try
        {
            File.WriteAllText(Path.Combine(folder, "First.lua"), Node("Before") + WithoutAnEqualsSign + Node("After"));
            File.WriteAllText(Path.Combine(folder, "Second.lua"), Node("Other"));

            var problems = new List<string>();
            List<NodeFunction> functions = ScriptingUtils.ReadNodeCatalogs(folder, problems);

            CollectionAssert.AreEquivalent(new[] { "Before", "Other" }, functions.Select(static function => function.Signature).ToArray());
            StringAssert.StartsWith(problems.Single(), "The node catalog First.lua has an error, so some of its nodes are missing: ");
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [TestMethod]
    public void TheCatalogsOfTheProgram_HaveNoErrors()
        => Assert.AreEqual(0, ScriptingUtils.NodeCatalogProblems.Count, string.Join(Environment.NewLine, ScriptingUtils.NodeCatalogProblems));

    private static string Node(string name)
        => Good.Replace("{0}", name, StringComparison.Ordinal);
}
