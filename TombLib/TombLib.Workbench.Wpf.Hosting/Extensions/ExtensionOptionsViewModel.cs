using System.Collections.Generic;
using System.Linq;
using TombLib.Extensions.Hosting;

namespace TombLib.Workbench.Wpf.Extensions;

/// <summary>
/// The options of the extensions that run, on the page of the extensions: one group for each extension that has options.
/// </summary>
/// <param name="running">The extensions that run.</param>
public sealed class ExtensionOptionsViewModel(IEnumerable<RunningExtension> running)
{
    /// <summary>Gets the groups, in the order of the extensions.</summary>
    public IReadOnlyList<ExtensionOptionGroup> Groups { get; } =
    [
        .. running
            .Where(static extension => extension.Options.Count > 0)
            .Select(static extension => new ExtensionOptionGroup(extension, new ExtensionOptionForm(extension.Options)))
    ];

    /// <summary>Asks the extensions for the entries of their check lists, each time the page is shown.</summary>
    public void LoadEntries()
    {
        foreach (ExtensionOptionGroup group in Groups)
            group.Form.LoadEntries();
    }

    /// <summary>
    /// Shows the stored values.
    /// </summary>
    /// <param name="stored">The texts of <see cref="IExtensionSettings.Options"/>; none shows the defaults.</param>
    public void Show(IReadOnlyDictionary<string, string> stored)
    {
        foreach ((string extensionId, ExtensionOptionRow row) in GetRows())
            row.Value = ExtensionOptionValues.Read(stored, extensionId, row.Option);
    }

    /// <summary>
    /// Gets what the rows show, for the settings.
    /// </summary>
    /// <param name="stored">The texts that are stored now.</param>
    /// <returns>The texts to store.</returns>
    public IReadOnlyDictionary<string, string> Collect(IReadOnlyDictionary<string, string> stored)
        => ExtensionOptionValues.Write(stored, GetRows().Select(static item => (item.ExtensionId, item.Row.Option, item.Row.Value)));

    private IEnumerable<(string ExtensionId, ExtensionOptionRow Row)> GetRows()
        => Groups.SelectMany(static group => group.Rows.Select(row => (group.Extension.Manifest.Id, row)));
}
