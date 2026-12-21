using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using TombEditor.Commands;
using TombLib.Workbench.Commands;

namespace TombEditor.Tests.Composition;

/// <summary>
/// Checks the legacy ids that a command group claims: the group claims exactly the expected ids, each is declared once, as the legacy contributor declares a command (Interactive, the friendly name
/// as the title, the type as the category, no availability of its own), and the legacy contributor leaves it out.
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
            CollectionAssert.DoesNotContain(declaredByLegacy, id);
        }
    }
}
