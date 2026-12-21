using System.IO;
using System.Text.RegularExpressions;
using TestSupport;
using TombEditor.Commands;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The families of the legacy table that declare their entries in a block of their own (<see cref="LegacyCommandTable"/>): no entry of the family is left in <c>Command.cs</c>, each entry is one
/// line of the block, and a body of more than one call is a method, so the line is either that method or the one call of <see cref="EditorActions"/> that is the whole body.
/// </summary>
[TestClass]
public class LegacyCommandFamilyTests
{
    /// <summary>Gets the families: the type, and the path of its block below <c>TombEditor</c>.</summary>
    public static IEnumerable<object[]> Families
        =>
        [
            [CommandType.Objects, "Commands/Objects/ObjectLegacyCommands.cs"],
            [CommandType.Lighting, "Commands/Lights/LightLegacyCommands.cs"],
            [CommandType.File, "Commands/LevelFiles/LevelFileLegacyCommands.cs"],
            [CommandType.Edit, "Commands/Objects/EditLegacyCommands.cs"],
            [CommandType.Geometry, "Commands/GeometryLegacyCommands.cs"],
            [CommandType.Sectors, "Commands/SectorLegacyCommands.cs"],
            [CommandType.Textures, "Commands/Texturing/TexturingLegacyCommands.cs"]
        ];

    [TestMethod]
    [DynamicData(nameof(Families))]
    public void EveryEntryOfTheFamilyIsOneLineOfItsBlock_AndAnEditorActionsBodyIsOneCall(CommandType type, string block)
    {
        string commandTable = File.ReadAllText(Path.Combine(Golden.RepositoryRoot, "TombEditor", "Command.cs"));
        string text = File.ReadAllText(Path.Combine(Golden.RepositoryRoot, "TombEditor", block)).Replace("\r\n", "\n", StringComparison.Ordinal);
        CommandObj[] commands = [.. CommandHandler.Commands.Where(command => command.Type == type)];

        StringAssert.DoesNotMatch(commandTable, new Regex("CommandType\\." + type + "\\b"), "The entries of the type " + type + " are declared in " + block + ", not in Command.cs.");
        Assert.IsTrue(commands.Length > 0, type.ToString());

        foreach (CommandObj command in commands)
        {
            Match match = Regex.Match(text, "table\\.Add\\(\"" + Regex.Escape(command.Name) + "\", \"[^\"\n]*\", CommandType\\." + type + ", (?<body>[^\n]*)\\);\n");

            Assert.IsTrue(match.Success, command.Name + ": one line in the block of the type.");

            string body = match.Groups["body"].Value;
            string call = body.StartsWith("args => ", StringComparison.Ordinal) ? body["args => ".Length..] : body;

            // A body of more than one call has a method in the block; a single call of EditorActions with no call in its arguments is the entry itself.
            if (call.StartsWith(nameof(EditorActions) + ".", StringComparison.Ordinal))
                Assert.AreEqual(1, call.Count(static c => c == '('), command.Name + ": one call of EditorActions, with no call in its arguments.");
            else
                Assert.IsFalse(call.Contains('{', StringComparison.Ordinal) || call.Contains(nameof(EditorActions), StringComparison.Ordinal), command.Name + ": the body is a method of the block.");
        }
    }
}
