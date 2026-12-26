using Nickelony.Toolkit.Commands;
using TombLib.Workbench.Commands;
using TombLib.WPF;

namespace TombEditor.Tests.Composition;

/// <summary>
/// One row of the table that a command group is pinned by: the id of a core, its kind, and the key of its title and of its description below <c>TombEditor.Commands</c>. The first segment of the key
/// is the block of the group in the English file, and <c>Category</c> in that block is the category of the cores.
/// </summary>
/// <param name="Id">The id of the core.</param>
/// <param name="Kind">The kind that the core must have, on purpose.</param>
/// <param name="TextKey">The key of the title, with the block of the group (for example <c>Geometry.Raise</c>); the description has the same key followed by <c>Description</c>.</param>
internal sealed record GroupCommandRow(string Id, CommandKind Kind, string TextKey)
{
    /// <summary>
    /// Checks the rows against the catalog of a host that has the English texts: each id is declared once with its kind, its title and its description are the English texts of
    /// the keys, and no core has availability, a key scope or a checked state of its own.
    /// </summary>
    /// <param name="host">The command host, from a rig that was created with the English texts.</param>
    /// <param name="rows">The table.</param>
    public static void Verify(CommandHost host, IReadOnlyList<GroupCommandRow> rows)
    {
        var localizer = AppLocalization.CreateEnglish().Localizer;

        foreach (GroupCommandRow row in rows)
        {
            Assert.AreEqual(1, host.Catalog.Descriptors.Count(descriptor => descriptor.Id == row.Id), row.Id + " is declared once.");
            Assert.IsTrue(host.Catalog.TryGetDescriptor(row.Id, out CommandDescriptor? descriptor), row.Id);
            Assert.AreEqual(row.Kind, descriptor.Kind, row.Id + ": the kind is pinned on purpose.");

            Assert.IsTrue(localizer.TryGetValue("TombEditor.Commands." + row.TextKey, out string? title), "The English file has no title " + row.TextKey + ".");
            Assert.IsTrue(localizer.TryGetValue("TombEditor.Commands." + row.TextKey + "Description", out string? description), "The English file has no description " + row.TextKey + ".");
            Assert.IsFalse(string.IsNullOrWhiteSpace(title), row.Id);
            Assert.AreEqual(title, descriptor.Title, row.Id);
            Assert.AreEqual(description, descriptor.Description, row.Id);

            string categoryKey = row.TextKey.Split('.')[0] + ".Category";

            Assert.IsTrue(localizer.TryGetValue("TombEditor.Commands." + categoryKey, out string? category), "The English file has no category " + categoryKey + ".");
            Assert.AreEqual(category, descriptor.Category, row.Id);
            Assert.IsNull(descriptor.GetUnavailableReason(), row.Id + " has no availability of its own.");
            Assert.IsTrue(descriptor.IsSupported(), row.Id);
            Assert.IsFalse(descriptor.IsCheckable, row.Id);
        }
    }
}
