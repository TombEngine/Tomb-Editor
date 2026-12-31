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
    private SwitchOptionRow? _enabledBy;
    private SwitchOptionRow? _disabledBy;
    private object? _stored;

    /// <summary>Gets the option.</summary>
    public ExtensionOption Option => option;

    /// <summary>Gets the title of the option.</summary>
    public string Title => option.Title;

    /// <summary>Gets what the option says about itself; empty when it says nothing.</summary>
    public string Description => option.Description;

    /// <summary>Gets a value indicating whether the option hangs on a switch, below which it is indented.</summary>
    public bool HasSwitch => _enabledBy is not null || _disabledBy is not null;

    /// <summary>Gets a value indicating whether the option has an effect: its switch is on, or off for one that the switch replaces, and has an effect itself.</summary>
    public bool IsEnabled => _enabledBy is null or { IsOn: true, IsEnabled: true } && _disabledBy is null or { IsOn: false, IsEnabled: true };

    /// <summary>Gets or sets the value that the row shows, in the type of the option.</summary>
    public abstract object Value { get; set; }

    /// <summary>Gets a value indicating whether the row shows another value than the stored one.</summary>
    public bool IsChanged => !Value.Equals(_stored);

    /// <summary>
    /// Shows the stored value, unless the user has changed the one that the row shows.
    /// </summary>
    /// <param name="value">The value.</param>
    public void ShowStored(object value)
    {
        if (IsChanged)
        {
            _stored = value;
        }
        else
        {
            Value = value;
            KeepAsStored();
        }
    }

    /// <summary>Shows the default, which is a change of the user also when the row has shown it before: the settings can hold another value by now.</summary>
    public void ShowDefault()
    {
        Value = ExtensionOptionValues.GetDefault(option);
        _stored = null;
    }

    /// <summary>Takes the value that the row shows for the stored one. A row can write the same value in another way.</summary>
    protected void KeepAsStored()
        => _stored = Value;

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
            ColorOption item => new ColorOptionRow(item),
            FileOption item => new FileOptionRow(item),
            ButtonOption item => new ButtonOptionRow(item),
            _ => new TextOptionRow(option)
        };

        if (row is not ButtonOptionRow)
            row.Value = ExtensionOptionValues.GetDefault(option);

        row.KeepAsStored();

        return row;
    }

    /// <summary>
    /// Lets the row be gray while a switch is off (<see cref="ExtensionOption.EnabledBy"/>).
    /// </summary>
    /// <param name="switchRow">The row of the switch, which lives as long as this one.</param>
    internal void EnableBy(SwitchOptionRow switchRow)
    {
        _enabledBy = switchRow;
        Follow(switchRow);
    }

    /// <summary>
    /// Lets the row be gray while a switch is on (<see cref="ExtensionOption.DisabledBy"/>).
    /// </summary>
    /// <param name="switchRow">The row of the switch, which lives as long as this one.</param>
    internal void DisableBy(SwitchOptionRow switchRow)
    {
        _disabledBy = switchRow;
        Follow(switchRow);
    }

    private void Follow(SwitchOptionRow switchRow)
        => switchRow.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(SwitchOptionRow.IsOn) or nameof(IsEnabled))
                OnPropertyChanged(nameof(IsEnabled));
        };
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
