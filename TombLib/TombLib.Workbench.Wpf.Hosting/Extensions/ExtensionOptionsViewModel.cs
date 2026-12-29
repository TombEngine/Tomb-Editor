using System.Collections.Generic;
using System.Linq;
using TombLib.Extensions;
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

    /// <summary>Connects the buttons of the extensions with what runs them.</summary>
    /// <param name="buttons">Runs the buttons.</param>
    public void ConnectButtons(ExtensionButtons buttons)
    {
        foreach (ExtensionOptionGroup group in Groups)
            group.Form.ConnectButtons((button, values, cancellationToken) => buttons.RunAsync(group.Extension.Manifest.Id, button, values, cancellationToken));
    }

    /// <summary>Asks the extensions for the entries of their check lists, each time the page is shown.</summary>
    public void LoadEntries()
    {
        foreach (ExtensionOptionGroup group in Groups)
            group.Form.LoadEntries();
    }

    /// <summary>
    /// Shows the stored values. A value that the user has changed and not stored stays.
    /// </summary>
    /// <param name="stored">The texts of <see cref="IExtensionSettings.Options"/>.</param>
    public void Show(IReadOnlyDictionary<string, string> stored)
    {
        foreach ((string extensionId, ExtensionOptionRow row) in GetRows())
            row.ShowStored(ExtensionOptionValues.Read(stored, extensionId, row.Option));
    }

    /// <summary>Shows the defaults, which count when they are stored.</summary>
    public void ShowDefaults()
    {
        foreach ((_, ExtensionOptionRow row) in GetRows())
            row.ShowDefault();
    }

    /// <summary>Gets the values that the user has changed and not stored, for <see cref="ExtensionOptionValues.Write"/>. An extension can have changed the others meanwhile, so they are left alone.</summary>
    /// <returns>The options with the ids of their extensions and their values.</returns>
    public IReadOnlyList<(string ExtensionId, ExtensionOption Option, object Value)> GetChanges()
        => [.. GetRows().Where(static item => item.Row.IsChanged).Select(static item => (item.ExtensionId, item.Row.Option, item.Row.Value))];

    /// <summary>
    /// Puts what the user has changed into the stored values.
    /// </summary>
    /// <param name="stored">The texts that are stored now.</param>
    /// <returns>The texts to store.</returns>
    public IReadOnlyDictionary<string, string> Collect(IReadOnlyDictionary<string, string> stored)
        => ExtensionOptionValues.Write(stored, GetChanges());

    private IEnumerable<(string ExtensionId, ExtensionOptionRow Row)> GetRows()
        => Groups.SelectMany(static group => group.Rows.Where(static row => row is not ButtonOptionRow).Select(row => (group.Extension.Manifest.Id, row)));
}
