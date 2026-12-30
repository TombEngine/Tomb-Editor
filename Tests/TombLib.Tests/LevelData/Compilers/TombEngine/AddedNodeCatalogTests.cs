#nullable enable

using System.IO;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.VisualScripting;
using TombLib.Utils;

namespace TombLib.Tests.LevelData.Compilers.TombEngine;

/// <summary>
/// Node catalogs of an extension: their functions are among those of the program, a build copies their files, and a level that uses them without the extension is built with a warning.
/// </summary>
[TestClass]
[DoNotParallelize]
public class AddedNodeCatalogTests
{
    private const string Owner = "Someone.Doors";
    private const string Copy = "Ext_Someone_Doors_FA9A9EA8_Doors.lua";
    private const string Function = "SomeoneOpenAllDoors";

    [TestMethod]
    public void ABuildCopiesTheCatalogs_AndNamesWhatIsMissingWithoutThem()
    {
        (IReadOnlyList<string> warnings, string[] scripts) = Compile();

        StringAssert.Contains(warnings.Single(static warning => warning.Contains("node catalog", StringComparison.OrdinalIgnoreCase)), Function);
        Assert.IsTrue(scripts.Length > 20);

        With(Node(Function), () =>
        {
            Assert.AreEqual(1, ScriptingUtils.NodeFunctions.Count(static function => function.Signature == Function));
            CollectionAssert.AreEqual(ScriptingUtils.NodeFunctions.OrderBy(static function => function.Section).ToArray(), ScriptingUtils.NodeFunctions);

            (warnings, string[] more) = Compile();

            Assert.IsFalse(warnings.Any(static warning => warning.Contains(Function)));
            CollectionAssert.AreEquivalent(scripts.Append(Copy).ToArray(), more);
        });

        CollectionAssert.AreEquivalent(scripts, Compile().Scripts);
    }

    [TestMethod]
    public void AFunctionThatIsThereAlready_LeavesAllCatalogsOfTheExtensionOut()
        => With(Node(Function) + Node(ScriptingUtils.NodeFunctions[0].Signature), static () =>
        {
            Assert.IsFalse(ScriptingUtils.NodeFunctions.Exists(static function => function.Signature == Function));
            Assert.IsFalse(ScriptingUtils.GetNodeScripts().Any(static script => script.Name == Copy));
            StringAssert.Contains(ScriptingUtils.NodeCatalogProblems.Single(), Owner);
        }, isTaken: true);

    [TestMethod]
    [DataRow("someone.doors")]
    [DataRow("-doors")]
    [DataRow("_doors")]
    [DataRow("zzz")]
    public void TheGameRunsTheScriptOfTheProgramFirst(string owner)
        => With(Node(Function), static () =>
        {
            // The game sorts the names as bytes and runs the last one first.
            string first = ScriptingUtils.GetNodeScripts().Select(static script => script.Name).Max(StringComparer.Ordinal)!;

            Assert.AreEqual("_System.lua", first);
        }, owner: owner);

    [TestMethod]
    public void ExtensionsWithSimilarNames_DoNotReplaceTheCopiesOfEachOther()
    {
        (string Owner, string File)[] catalogs = [("Someone", "Doors_Open.lua"), ("Someone.Doors", "Open.lua"), ("Someone-Doors", "Open.lua"), ("Someone_Doors", "Open.lua")];
        string[] names = GetNames();

        Assert.AreEqual(catalogs.Length, names.Distinct(StringComparer.OrdinalIgnoreCase).Count(), string.Join(", ", names));
        CollectionAssert.AreEqual(names, GetNames(), "A level that is built twice gets the same files.");

        string[] GetNames()
        {
            List<string> found = [];

            foreach ((string owner, string file) in catalogs)
                With(Node(Function), () => found.Add(ScriptingUtils.GetNodeScripts().Single(script => Path.GetFileName(script.Source) == file).Name), owner: owner, file: file);

            return [.. found];
        }
    }

    [TestMethod]
    public void ACatalogThatIsGone_IsNamedAndTheOthersAreCopied()
    {
        string[] scripts = Compile().Scripts;

        With(Node(Function), () =>
        {
            string source = ScriptingUtils.GetNodeScripts().Single(static script => script.Name == Copy).Source;

            File.Move(source, source + ".old");

            (IReadOnlyList<string> warnings, string[] more) = Compile();

            File.Move(source + ".old", source);

            StringAssert.Contains(warnings.Single(static warning => warning.Contains("Doors.lua")), source);
            CollectionAssert.AreEquivalent(scripts, more);
        });
    }

    private static (IReadOnlyList<string> Warnings, string[] Scripts) Compile()
    {
        Level level = CompileLevels.Build(static builder => _ = builder.AddRoom("Hall", 6, 6), TRVersion.Game.TombEngine);
        var set = new VolumeEventSet { Name = "Doors" };

        set.Events[EventType.OnVolumeEnter].Nodes.Add(new TriggerNodeAction { Function = Function });
        level.Settings.VolumeEventSets.Add(set);

        string[] scripts = [];
        CompiledLevel compiled = CompiledLevel.Compile(level, _ =>
        {
            scripts = [.. Directory.GetFiles(Path.Combine(level.Settings.GameDirectory, ScriptingUtils.GameNodeScriptPath)).Select(static file => Path.GetFileName(file))];

            return string.Empty;
        });

        return (compiled.Warnings, scripts);
    }

    private static string Node(string name) => $"""
        -- !Name "Open {name}"
        -- !Section "Doors"

        LevelFuncs.Engine.Node.{name} = function()
        end


        """;

    private static void With(string catalog, Action test, bool isTaken = false, string owner = Owner, string file = "Doors.lua")
    {
        string folder = Directory.CreateTempSubdirectory("te-nodes-").FullName;

        File.WriteAllText(Path.Combine(folder, file), catalog);
        File.WriteAllText(Path.Combine(folder, "Readme.txt"), "No catalog.");

        List<NodeFunction> before = [.. ScriptingUtils.NodeFunctions];

        ScriptingUtils.AddNodeCatalogs(owner, folder);

        try
        {
            Assert.AreEqual(isTaken ? before.Count : before.Count + 1, ScriptingUtils.NodeFunctions.Count);
            test();
        }
        finally
        {
            ScriptingUtils.RemoveNodeCatalogs(owner, folder);
            ScriptingUtils.NodeFunctions.Clear();
            ScriptingUtils.NodeFunctions.AddRange(before);
            Directory.Delete(folder, recursive: true);
        }
    }
}
