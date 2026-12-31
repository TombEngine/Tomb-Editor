using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Extensions;
using TombLib.WPF.Services.Abstract;

namespace TombLib.Workbench.Wpf.Extensions;

/// <summary>
/// The rows for a list of options, which are the options of an extension or the values of a command: in their sections, and gray while their switch makes them have no effect.
/// </summary>
public sealed class ExtensionOptionForm
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ExtensionOptionForm"/> class, which shows the defaults.
    /// </summary>
    /// <param name="options">The options, in the order of the extension.</param>
    /// <param name="colorPicker">Shows the color picker of the program, or <see langword="null"/> for one that keeps no colors of the user.</param>
    public ExtensionOptionForm(IEnumerable<ExtensionOption> options, IColorPickerService? colorPicker = null)
    {
        Rows = [.. options.Select(ExtensionOptionRow.Create)];

        if (colorPicker is not null)
        {
            foreach (ColorOptionRow row in Rows.OfType<ColorOptionRow>())
                row.ColorPicker = colorPicker;
        }

        foreach (ExtensionOptionRow row in Rows)
        {
            if (row.Option.EnabledBy is { } enabledBy)
                row.EnableBy(FindSwitch(enabledBy));

            if (row.Option.DisabledBy is { } disabledBy)
                row.DisableBy(FindSwitch(disabledBy));
        }

        Sections = CreateSections(Rows);
    }

    /// <summary>Gets all rows, in the order of the extension.</summary>
    public IReadOnlyList<ExtensionOptionRow> Rows { get; }

    /// <summary>Gets the rows as they are shown.</summary>
    public IReadOnlyList<ExtensionOptionFormSection> Sections { get; }

    /// <summary>
    /// Gives the buttons what they need to run. Without it they do nothing.
    /// </summary>
    /// <param name="run">Runs a button with the values that the rows show, by the names of the options, and gives its answer, or <see langword="null"/> when it was cancelled.</param>
    public void ConnectButtons(Func<ButtonOption, IReadOnlyDictionary<string, object>, CancellationToken, Task<ButtonAnswer?>> run)
    {
        foreach (ButtonOptionRow row in Rows.OfType<ButtonOptionRow>())
            row.Connect(Rows, run);
    }

    /// <summary>Asks the extension for the entries of its check lists, which can be others each time the options are shown.</summary>
    public void LoadEntries()
    {
        foreach (CheckListOptionRow row in Rows.OfType<CheckListOptionRow>())
            row.LoadEntries();
    }

    private SwitchOptionRow FindSwitch(SwitchOption option)
        => Rows.OfType<SwitchOptionRow>().First(other => other.Option.Name == option.Name);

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
