#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombEditor.Features.Dialogs.Options;

namespace TombEditor.Features.Extensions;

/// <summary>
/// The options of the extensions that run, as rows of the options window: one group for each extension that has options.
/// </summary>
public sealed class ExtensionOptionRows
{
    private readonly List<Row> _rows = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="ExtensionOptionRows"/> class.
    /// </summary>
    /// <param name="running">The extensions that run.</param>
    public ExtensionOptionRows(IEnumerable<RunningExtension> running)
    {
        var groups = new List<OptionGroup>();

        foreach (RunningExtension extension in running.Where(static extension => extension.Options.Count > 0))
        {
            var group = new OptionGroup { Header = extension.Manifest.Name };

            foreach (ExtensionOption option in extension.Options)
            {
                var row = new Row(extension.Manifest.Id, option, CreateItem(option));

                _rows.Add(row);
                group.Items.Add(row.Item);
            }

            groups.Add(group);
        }

        Groups = groups;
    }

    /// <summary>Gets the groups, in the order of the extensions.</summary>
    public IReadOnlyList<OptionGroup> Groups { get; }

    /// <summary>
    /// Shows the stored values in the rows.
    /// </summary>
    /// <param name="stored">The texts of <see cref="Settings.ExtensionSettings.Options"/>; none shows the defaults.</param>
    public void Show(IReadOnlyDictionary<string, string> stored)
    {
        foreach (Row row in _rows)
        {
            object value = ExtensionOptionValues.Read(stored, row.ExtensionId, row.Option);

            row.Item.Value = row.Item.Items is { } choices ? choices.Cast<Choice>().FirstOrDefault(choice => choice.Value.Equals(value)) : value;
        }
    }

    /// <summary>
    /// Gets what the rows show, for the settings.
    /// </summary>
    /// <param name="stored">The texts that are stored now.</param>
    /// <returns>The texts to store.</returns>
    public IReadOnlyDictionary<string, string> Collect(IReadOnlyDictionary<string, string> stored)
        => ExtensionOptionValues.Write(stored, _rows.Select(static row => (row.ExtensionId, row.Option, GetValue(row))));

    private static object GetValue(Row row)
        => (row.Item.Value is Choice choice ? choice.Value : row.Item.Value) ?? ExtensionOptionValues.GetDefault(row.Option);

    private static OptionItem CreateItem(ExtensionOption option) => option switch
    {
        SwitchOption => new() { Kind = OptionKind.Bool, Label = option.Title },
        NumberOption number => new()
        {
            Kind = OptionKind.Number,
            Label = option.Title,
            Minimum = number.Minimum,
            Maximum = number.Maximum,
            Increment = number.Step,
            DecimalPlaces = number.Decimals,
            Suffix = number.Unit.Length > 0 ? number.Unit : null
        },
        ChoiceOption choice => new() { Kind = OptionKind.Combo, Label = option.Title, Items = [.. choice.Choices.Select(static item => new Choice(item.Value, item.Title))] },
        _ => new() { Kind = OptionKind.Text, Label = option.Title }
    };

    private sealed record Row(string ExtensionId, ExtensionOption Option, OptionItem Item);

    // The list of a choice shows the text of its items.
    private sealed record Choice(string Value, string Title)
    {
        public override string ToString() => Title;
    }
}
