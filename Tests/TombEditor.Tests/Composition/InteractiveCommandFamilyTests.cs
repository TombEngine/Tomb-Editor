using System.IO;
using System.Text.RegularExpressions;
using TestSupport;
using TombEditor.Commands;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The families of the command table that declare their entries in a block of their own (<see cref="InteractiveCommandTable"/>): each entry is one line of the block, and a body of more than one call
/// is a method, so the line is either that method or the one call of <see cref="EditorActions"/> that is the whole body.
/// </summary>
[TestClass]
public class InteractiveCommandFamilyTests
{
    /// <summary>Gets the families: the type, and the path of its block below <c>TombEditor</c>.</summary>
    public static IEnumerable<object[]> Families
        =>
        [
            [CommandType.Objects, "Commands/Objects/ObjectInteractiveCommands.cs"],
            [CommandType.Lighting, "Commands/Lights/LightInteractiveCommands.cs"],
            [CommandType.File, "Commands/LevelFiles/LevelFileInteractiveCommands.cs"],
            [CommandType.Edit, "Commands/Objects/EditInteractiveCommands.cs"],
            [CommandType.Geometry, "Commands/GeometryInteractiveCommands.cs"],
            [CommandType.Sectors, "Commands/SectorInteractiveCommands.cs"],
            [CommandType.Textures, "Commands/Texturing/TexturingInteractiveCommands.cs"]
        ];

    [TestMethod]
    [DynamicData(nameof(Families))]
    public void EveryEntryOfTheFamilyIsOneLineOfItsBlock_AndAnEditorActionsBodyIsOneCall(CommandType type, string block)
    {
        string text = File.ReadAllText(Path.Combine(Golden.RepositoryRoot, "TombEditor", block)).Replace("\r\n", "\n", StringComparison.Ordinal);
        CommandObj[] commands = [.. CommandHandler.Commands.Where(command => command.Type == type)];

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
