using System.Collections.Generic;
using System.Linq;
using TombLib.Extensions;

namespace TombLib.Workbench.Wpf.Extensions;

/// <summary>
/// The rows for a list of options, which are the options of an extension or the values of a command: in their sections, and gray while their switch is off.
/// </summary>
public sealed class ExtensionOptionForm
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ExtensionOptionForm"/> class, which shows the defaults.
    /// </summary>
    /// <param name="options">The options, in the order of the extension.</param>
    public ExtensionOptionForm(IEnumerable<ExtensionOption> options)
    {
        Rows = [.. options.Select(ExtensionOptionRow.Create)];

        foreach (ExtensionOptionRow row in Rows)
        {
            if (row.Option.EnabledBy is { } enabledBy)
                row.EnableBy(Rows.OfType<SwitchOptionRow>().First(other => other.Option.Name == enabledBy.Name));
        }

        Sections = CreateSections(Rows);
    }

    /// <summary>Gets all rows, in the order of the extension.</summary>
    public IReadOnlyList<ExtensionOptionRow> Rows { get; }

    /// <summary>Gets the rows as they are shown.</summary>
    public IReadOnlyList<ExtensionOptionFormSection> Sections { get; }

    /// <summary>Asks the extension for the entries of its check lists, which can be others each time the options are shown.</summary>
    public void LoadEntries()
    {
        foreach (CheckListOptionRow row in Rows.OfType<CheckListOptionRow>())
            row.LoadEntries();
    }

    // The options of a section are where its first one is. The ones between two sections are in a part without a heading.
    private static List<ExtensionOptionFormSection> CreateSections(IEnumerable<ExtensionOptionRow> rows)
    {
        var parts = new List<(OptionSection? Section, List<ExtensionOptionRow> Rows)>();

        foreach (ExtensionOptionRow row in rows)
        {
            OptionSection? section = row.Option.Section;
            int index = section is not null ? parts.FindIndex(part => part.Section == section) : parts.Count > 0 && parts[^1].Section is null ? parts.Count - 1 : -1;

            if (index < 0)
                parts.Add((section, [row]));
            else
                parts[index].Rows.Add(row);
        }

        return [.. parts.Select(static part => new ExtensionOptionFormSection(part.Section, part.Rows))];
    }
}
