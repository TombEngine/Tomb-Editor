using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.Generic;
using System.Linq;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;

namespace TombLib.Workbench.Wpf.Extensions;

/// <summary>
/// One option of an extension on the page of the extensions. Each kind of option has a row of its own, which the page shows with its own control.
/// </summary>
/// <param name="option">The option.</param>
public abstract class ExtensionOptionRow(ExtensionOption option) : ObservableObject
{
    /// <summary>Gets the option.</summary>
    public ExtensionOption Option => option;

    /// <summary>Gets the title of the option.</summary>
    public string Title => option.Title;

    /// <summary>Gets or sets the value that the row shows, in the type of the option.</summary>
    public abstract object Value { get; set; }

    /// <summary>
    /// Makes the row of an option.
    /// </summary>
    /// <param name="option">The option.</param>
    /// <returns>The row, with the default of the option.</returns>
    public static ExtensionOptionRow Create(ExtensionOption option)
    {
        ExtensionOptionRow row = option switch
        {
            SwitchOption item => new SwitchOptionRow(item),
            NumberOption item => new NumberOptionRow(item),
            ChoiceOption item => new ChoiceOptionRow(item),
            FileOption item => new FileOptionRow(item),
            _ => new TextOptionRow(option)
        };

        row.Value = ExtensionOptionValues.GetDefault(option);

        return row;
    }
}

/// <summary>The row of an option that is on or off.</summary>
/// <param name="option">The option.</param>
public sealed partial class SwitchOptionRow(SwitchOption option) : ExtensionOptionRow(option)
{
    [ObservableProperty]
    private bool _isOn;

    /// <inheritdoc />
    public override object Value { get => IsOn; set => IsOn = (bool)value; }
}

/// <summary>The row of an option with a number.</summary>
/// <param name="option">The option.</param>
public sealed partial class NumberOptionRow(NumberOption option) : ExtensionOptionRow(option)
{
    [ObservableProperty]
    private double _number;

    /// <summary>Gets the option with its limits.</summary>
    public NumberOption Details { get; } = option;

    /// <inheritdoc />
    public override object Value { get => Number; set => Number = (double)value; }
}

/// <summary>The row of an option with a text.</summary>
/// <param name="option">The option.</param>
public sealed partial class TextOptionRow(ExtensionOption option) : ExtensionOptionRow(option)
{
    [ObservableProperty]
    private string _text = string.Empty;

    /// <inheritdoc />
    public override object Value { get => Text; set => Text = (string)value; }
}

/// <summary>The row of an option with one of several values.</summary>
/// <param name="option">The option.</param>
public sealed partial class ChoiceOptionRow(ChoiceOption option) : ExtensionOptionRow(option)
{
    [ObservableProperty]
    private OptionChoice _selected = option.Choices[0];

    /// <summary>Gets the values that the user can choose.</summary>
    public IReadOnlyList<OptionChoice> Choices { get; } = option.Choices;

    /// <inheritdoc />
    public override object Value { get => Selected.Value; set => Selected = Choices.First(choice => choice.Value.Equals(value)); }
}
