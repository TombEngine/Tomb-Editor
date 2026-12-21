using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using System.IO;
using System.Text.RegularExpressions;
using TestSupport;
using TombEditor.Commands;
using TombLib.Workbench.Commands;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The checks that the tests of a command group which claims legacy commands share: the group claims exactly the expected ids, each is declared once, as the legacy contributor declares a command
/// (Interactive, the friendly name as the title, the type as the category, no availability of its own, supported), and the legacy contributor leaves it out (<see cref="Verify"/>); and the entries of
/// a family are one line each in the block of the family, none in <c>Command.cs</c> (<see cref="ReadOneLineEntries"/>, <see cref="AssertNoStatementBodies"/>).
/// </summary>
internal static class LegacyClaim
{
    /// <summary>
    /// Checks the claim of a group against the catalog of a rig.
    /// </summary>
    /// <typeparam name="TGroup">The contributor of the group.</typeparam>
    /// <param name="rig">The rig, whose container registers the group.</param>
    /// <param name="expected">The legacy ids that the group claims.</param>
    public static void Verify<TGroup>(GroupHostRig rig, IReadOnlyCollection<string> expected)
        where TGroup : ICommandGroup
    {
        var group = rig.Services.GetServices<ICommandGroup>().OfType<TGroup>().Single();
        var legacy = rig.Services.GetServices<ICommandContributor>().OfType<LegacyCommandContributor>().Single();
        string[] declaredByLegacy = [.. legacy.CreateCommands(rig.Host).Select(static descriptor => descriptor.Id)];

        CollectionAssert.AreEquivalent(expected.ToArray(), group.ClaimedIds.ToArray(), typeof(TGroup).Name);

        foreach (string id in expected)
        {
            CommandObj command = CommandHandler.GetCommand(id);

            Assert.AreEqual(1, rig.Host.Catalog.Descriptors.Count(descriptor => descriptor.Id == id), id + " is declared once.");
            Assert.IsTrue(rig.Host.Catalog.TryGetDescriptor(id, out CommandDescriptor? descriptor), id);
            Assert.AreEqual(CommandKind.Interactive, descriptor.Kind, id + ": a legacy id stays Interactive.");
            Assert.AreEqual(command.FriendlyName, descriptor.Title, id);
            Assert.AreEqual(command.Type.ToString(), descriptor.Category, id);
            Assert.IsNull(descriptor.GetUnavailableReason(), id + ": the legacy availability rules gate the surfaces only.");
            Assert.IsTrue(descriptor.IsSupported(), id);
            CollectionAssert.DoesNotContain(declaredByLegacy, id, id + " is left out by the legacy contributor.");
        }
    }

    /// <summary>
    /// Checks that <c>Command.cs</c> declares no entry of a type and reads the entries of the type from the block of its family: each is one line, <c>table.Add("Name", "Title", CommandType.Type, body);</c>.
    /// </summary>
    /// <param name="type">The type of the family.</param>
    /// <param name="blockPath">The path of the file of the block below <c>TombEditor</c>, one segment for each folder.</param>
    /// <returns>The body of each entry that the block declares with a literal name, by name.</returns>
    public static IReadOnlyDictionary<string, string> ReadOneLineEntries(CommandType type, params string[] blockPath)
    {
        string commandTable = File.ReadAllText(Path.Combine(Golden.RepositoryRoot, "TombEditor", "Command.cs"));
        string block = File.ReadAllText(Path.Combine([Golden.RepositoryRoot, "TombEditor", .. blockPath])).Replace("\r\n", "\n", StringComparison.Ordinal);

        StringAssert.DoesNotMatch(commandTable, new Regex("CommandType\\." + type + "\\b"), "The entries of the type " + type + " are declared in the block of the family, not in Command.cs.");

        return Regex.Matches(block, "table\\.Add\\(\"(?<name>\\w+)\", \"[^\"\n]*\", CommandType\\." + type + ", (?<body>[^\n]*)\\);\n")
            .ToDictionary(static match => match.Groups["name"].Value, static match => match.Groups["body"].Value, StringComparer.Ordinal);
    }

    /// <summary>
    /// Checks that no entry of a block has a body of statements: a body of more than one call is a method of the block, and the entry calls it.
    /// </summary>
    /// <param name="entries">The entries, from <see cref="ReadOneLineEntries"/>.</param>
    public static void AssertNoStatementBodies(IReadOnlyDictionary<string, string> entries)
    {
        foreach ((string name, string body) in entries)
            Assert.IsFalse(body.StartsWith("args => {", StringComparison.Ordinal) || body.StartsWith("delegate", StringComparison.Ordinal), name + ": a body of more than one call is a method of the block.");
    }
}
