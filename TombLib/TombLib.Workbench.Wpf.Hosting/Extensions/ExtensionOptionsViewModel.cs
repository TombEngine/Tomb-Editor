using System.Collections.Generic;
using System.Linq;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.WPF.Services.Abstract;

namespace TombLib.Workbench.Wpf.Extensions;

/// <summary>
/// The options of the extensions that run, on the page of the extensions: one group for each extension that has options.
/// </summary>
/// <param name="running">The extensions that run.</param>
/// <param name="colorPicker">Shows the color picker of the program, or <see langword="null"/> for one that keeps no colors of the user.</param>
public sealed class ExtensionOptionsViewModel(IEnumerable<RunningExtension> running, IColorPickerService? colorPicker = null)
{
    /// <summary>Gets the groups, in the order of the extensions.</summary>
    public IReadOnlyList<ExtensionOptionGroup> Groups { get; } =
    [
        .. running
            .Select(static extension => (Extension: extension, Options: extension.Options.Where(static option => option.IsOnPage).ToArray()))
            .Where(static item => item.Options.Length > 0)
            .Select(item => new ExtensionOptionGroup(item.Extension, new ExtensionOptionForm(item.Options, colorPicker)))
    ];

    /// <summary>Connects the buttons of the extensions with what runs them.</summary>
    /// <param name="buttons">Runs the buttons.</param>
    public void ConnectButtons(ExtensionButtons buttons)
    {
        foreach (ExtensionOptionGroup group in Groups)
            group.Form.ConnectButtons((button, values, cancellationToken) => buttons.RunAsync(group.Extension.Manifest.Id, button, values, cancellationToken));
    }

    /// <summary>Shows which buttons still work since the options were open before, each time the page is shown.</summary>
    /// <param name="buttons">Runs the buttons.</param>
    public void ShowRunningButtons(ExtensionButtons buttons)
    {
        foreach (ExtensionOptionGroup group in Groups)
        {
            foreach (ButtonOptionRow row in group.Rows.OfType<ButtonOptionRow>())
                row.Join(button => buttons.IsRunning(group.Extension.Manifest.Id, button));
        }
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
        foreach ((RunningExtension extension, ExtensionOptionRow row) in GetRows())
            row.ShowStored(ExtensionOptionValues.Read(extension.RunSettings?.Options ?? stored, extension.Manifest.Id, row.Option));
    }

    /// <summary>Shows the defaults, which count when they are stored.</summary>
    public void ShowDefaults()
    {
        foreach ((_, ExtensionOptionRow row) in GetRows())
            row.ShowDefault();
    }

    /// <summary>Gets the values that the user has changed and not stored, for <see cref="ExtensionOptionValues.Write"/>. An extension can have changed the others meanwhile, so they are left alone.</summary>
    /// <returns>The options with the ids of their extensions and their values. Those of an extension of the command line are left out, because they are not stored.</returns>
    public IReadOnlyList<(string ExtensionId, ExtensionOption Option, object Value)> GetChanges()
        => [.. GetRows().Where(static item => item.Row.IsChanged && item.Extension.RunSettings is null).Select(static item => (item.Extension.Manifest.Id, item.Row.Option, item.Row.Value))];

    /// <summary>Gives the extensions of the command line the values that the user has changed. The program calls it when it stores the others.</summary>
    public void ApplyForThisRun()
    {
        foreach (var changes in GetRows().Where(static item => item.Row.IsChanged && item.Extension.RunSettings is not null).ToLookup(static item => item.Extension, static item => item.Row))
            _ = changes.Key.RunSettings!.ChangeOptionsAsync(stored => ExtensionOptionValues.Write(stored, [.. changes.Select(row => (changes.Key.Manifest.Id, row.Option, row.Value))]));
    }

    /// <summary>
    /// Puts what the user has changed into the stored values.
    /// </summary>
    /// <param name="stored">The texts that are stored now.</param>
    /// <returns>The texts to store.</returns>
    public IReadOnlyDictionary<string, string> Collect(IReadOnlyDictionary<string, string> stored)
    {
        ApplyForThisRun();

        return ExtensionOptionValues.Write(stored, GetChanges());
    }

    private IEnumerable<(RunningExtension Extension, ExtensionOptionRow Row)> GetRows()
        => Groups.SelectMany(static group => group.Rows.Where(static row => row is not ButtonOptionRow).Select(row => (group.Extension, row)));
}
