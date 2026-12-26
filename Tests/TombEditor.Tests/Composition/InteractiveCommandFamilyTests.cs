using System.IO;
using System.Text.RegularExpressions;
using TestSupport;
using TombEditor.Commands;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The families of the command table that declare their entries in a block of their own (<see cref="InteractiveCommandTable"/>): each entry is one line of the block, and a body of more than one
/// statement is a method.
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
    public void EveryEntryOfTheFamilyIsOneLineOfItsBlock(CommandType type, string block)
    {
        string text = File.ReadAllText(Path.Combine(Golden.RepositoryRoot, "TombEditor", block)).Replace("\r\n", "\n", StringComparison.Ordinal);
        CommandObj[] commands = [.. CommandHandler.Commands.Where(command => command.Type == type)];

        Assert.IsTrue(commands.Length > 0, type.ToString());

        foreach (CommandObj command in commands)
        {
            Match match = Regex.Match(text, "table\\.Add\\(\"" + Regex.Escape(command.Name) + "\", \"[^\"\n]*\", CommandType\\." + type + ", (?<body>[^\n]*)\\);\n");

            Assert.IsTrue(match.Success, command.Name + ": one line in the block of the type.");

            Assert.IsFalse(match.Groups["body"].Value.Contains('{', StringComparison.Ordinal), command.Name + ": the body is a method of the block.");
        }
    }
}
