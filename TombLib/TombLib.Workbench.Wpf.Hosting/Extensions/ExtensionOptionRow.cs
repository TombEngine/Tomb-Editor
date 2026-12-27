using CommunityToolkit.Mvvm.ComponentModel;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;

namespace TombLib.Workbench.Wpf.Extensions;

/// <summary>
/// One option of an extension on the page of the extensions, or one value of a command. Each kind of option has a row of its own, which is shown with its own control.
/// </summary>
/// <param name="option">The option.</param>
public abstract class ExtensionOptionRow(ExtensionOption option) : ObservableObject
{
    private SwitchOptionRow? _switch;

    /// <summary>Gets the option.</summary>
    public ExtensionOption Option => option;

    /// <summary>Gets the title of the option.</summary>
    public string Title => option.Title;

    /// <summary>Gets what the option says about itself; empty when it says nothing.</summary>
    public string Description => option.Description;

    /// <summary>Gets a value indicating whether the option hangs on a switch, below which it is indented.</summary>
    public bool HasSwitch => _switch is not null;

    /// <summary>Gets a value indicating whether the option has an effect: its switch is on and has an effect itself.</summary>
    public bool IsEnabled => _switch is null or { IsOn: true, IsEnabled: true };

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
            ChoiceOption { Style: ChoiceStyle.Buttons } item => new ChoiceButtonsRow(item),
            ChoiceOption item => new ChoiceOptionRow(item),
            CheckListOption item => new CheckListOptionRow(item),
            FileOption item => new FileOptionRow(item),
            _ => new TextOptionRow(option)
        };

        row.Value = ExtensionOptionValues.GetDefault(option);

        return row;
    }

    /// <summary>
    /// Lets the row be gray while a switch is off (<see cref="ExtensionOption.EnabledBy"/>).
    /// </summary>
    /// <param name="switchRow">The row of the switch, which lives as long as this one.</param>
    internal void EnableBy(SwitchOptionRow switchRow)
    {
        _switch = switchRow;

        switchRow.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(SwitchOptionRow.IsOn) or nameof(IsEnabled))
                OnPropertyChanged(nameof(IsEnabled));
        };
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
