using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using System.IO;
using System.Text.RegularExpressions;
using TestSupport;
using TombEditor.Commands;

namespace TombEditor.Tests.Composition;

/// <summary>
/// The checks that the tests of a command group which claims interactive commands share: the group claims exactly the expected ids, and each is declared once, with the descriptor of an entry of the
/// table (Interactive, the friendly name as the title, the type as the category, no availability of its own, supported) (<see cref="Verify"/>); and the entries of a family are one line each in the
/// block of the family (<see cref="ReadOneLineEntries"/>, <see cref="AssertNoStatementBodies"/>).
/// </summary>
internal static class InteractiveClaim
{
    /// <summary>
    /// Checks the claim of a group against the catalog of a rig.
    /// </summary>
    /// <typeparam name="TGroup">The contributor of the group.</typeparam>
    /// <param name="rig">The rig, whose container registers the group.</param>
    /// <param name="expected">The interactive ids that the group claims.</param>
    public static void Verify<TGroup>(GroupHostRig rig, IReadOnlyCollection<string> expected)
        where TGroup : ICommandGroup
    {
        var group = rig.Services.GetServices<ICommandGroup>().OfType<TGroup>().Single();

        CollectionAssert.AreEquivalent(expected.ToArray(), group.ClaimedIds.ToArray(), typeof(TGroup).Name);

        foreach (string id in expected)
        {
            CommandObj command = CommandHandler.GetCommand(id);

            Assert.AreEqual(1, rig.Host.Catalog.Descriptors.Count(descriptor => descriptor.Id == id), id + " is declared once.");
            Assert.IsTrue(rig.Host.Catalog.TryGetDescriptor(id, out CommandDescriptor? descriptor), id);
            Assert.AreEqual(CommandKind.Interactive, descriptor.Kind, id + ": an interactive id stays Interactive.");
            Assert.AreEqual(command.FriendlyName, descriptor.Title, id);
            Assert.AreEqual(command.Type.ToString(), descriptor.Category, id);
            Assert.IsNull(descriptor.GetUnavailableReason(), id + ": the availability rules of the interactive commands gate the surfaces only.");
            Assert.IsTrue(descriptor.IsSupported(), id);
        }
    }

    /// <summary>
    /// Reads the entries of a type from the block of its family: each is one line, <c>table.Add("Name", "Title", CommandType.Type, body);</c>.
    /// </summary>
    /// <param name="type">The type of the family.</param>
    /// <param name="blockPath">The path of the file of the block below <c>TombEditor</c>, one segment for each folder.</param>
    /// <returns>The body of each entry that the block declares with a literal name, by name.</returns>
    public static IReadOnlyDictionary<string, string> ReadOneLineEntries(CommandType type, params string[] blockPath)
    {
        string block = File.ReadAllText(Path.Combine([Golden.RepositoryRoot, "TombEditor", .. blockPath])).Replace("\r\n", "\n", StringComparison.Ordinal);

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
