using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TombLib.Workbench.Settings;

namespace TombLib.Workbench.Wpf.Options;

/// <summary>
/// The kind of control that a setting gets in the Options window, from the type of its value and its editor hint (plan T16, T43).
/// </summary>
public enum OptionKind
{
    /// <summary>A check box.</summary>
    Toggle,

    /// <summary>A numeric box with the range of the hint.</summary>
    Number,

    /// <summary>A text box.</summary>
    Text,

    /// <summary>A list of the values of the hint.</summary>
    Choice,

    /// <summary>An editable list of the installed fonts.</summary>
    Font
}

/// <summary>
/// One setting in the Options window: the control, the text, the default, the "modified" marker and the reset (plan phase 8).
/// </summary>
/// <remarks>
/// The value that the control shows is a draft: nothing reaches the files until the window applies. The control binds to the typed accessors
/// (<see cref="ToggleValue"/>, <see cref="NumberValue"/>, <see cref="TextValue"/>), which convert to the type of the declaration, so the XAML needs no converter.
/// </remarks>
public sealed partial class OptionItemViewModel : ObservableObject
{
    private readonly OptionsViewModel _owner;
    private IReadOnlyList<string>? _fontChoices;

    [ObservableProperty]
    private bool _isVisible = true;

    [ObservableProperty]
    private bool _isEnabled = true;

    [ObservableProperty]
    private string _note = string.Empty;

    /// <summary>
    /// Gets a value indicating whether the setting applies to this project at all (a switch of a compiler that the engine does not have is hidden, not grayed).
    /// </summary>
    public bool IsApplicable { get; internal set; } = true;

    internal OptionItemViewModel(OptionsViewModel owner, SettingDescriptor descriptor, string title, string description, IReadOnlyList<OptionChoice>? choiceItems = null)
    {
        _owner = owner;

        Descriptor = descriptor;
        Title = title;
        Description = description;
        Kind = KindOf(descriptor);

        if (descriptor.Editor is SettingEditorHint.Range range)
        {
            Minimum = range.Minimum;
            Maximum = range.Maximum;
            Step = range.Step;
        }

        Choices = descriptor.Editor is SettingEditorHint.Choice choice ? choice.Values : [];
        ChoiceItems = choiceItems ?? [.. Choices.Select(static value => new OptionChoice(value, value))];
        ResetCommand = new RelayCommand(Reset, () => IsModified);
    }

    /// <summary>
    /// Gets the declaration of the setting.
    /// </summary>
    public SettingDescriptor Descriptor { get; }

    /// <summary>
    /// Gets the title of the setting.
    /// </summary>
    public string Title { get; }

    /// <summary>
    /// Gets the description, which the window shows under the control and searches.
    /// </summary>
    public string Description { get; }

    /// <summary>
    /// Gets the kind of the control.
    /// </summary>
    public OptionKind Kind { get; }

    /// <summary>
    /// Gets the smallest value of a numeric setting.
    /// </summary>
    public double Minimum { get; }

    /// <summary>
    /// Gets the largest value of a numeric setting.
    /// </summary>
    public double Maximum { get; } = double.MaxValue;

    /// <summary>
    /// Gets the step of a numeric setting.
    /// </summary>
    public double Step { get; } = 1.0;

    /// <summary>
    /// Gets the number of decimals that a numeric setting shows.
    /// </summary>
    public int DecimalPlaces => Descriptor.ValueType == typeof(double) ? DecimalPlacesOf(Step) : 0;

    /// <summary>
    /// Gets the values of a setting with a list.
    /// </summary>
    public IReadOnlyList<string> Choices { get; }

    /// <summary>
    /// Gets the entries of the drop-down of a setting with a list: each value with the text that the control shows for it.
    /// </summary>
    public IReadOnlyList<OptionChoice> ChoiceItems { get; }

    /// <summary>
    /// Gets the fonts of a font setting: the installed ones, and the current value when it names a font that is not installed (a hand edit of the file), so the list always shows it.
    /// </summary>
    public IReadOnlyList<string> FontChoices
    {
        get
        {
            if (_fontChoices is not null)
                return _fontChoices;

            string current = TextValue;
            IReadOnlyList<string> installed = _owner.InstalledFonts;

            _fontChoices = current.Length == 0 || installed.Contains(current, StringComparer.Ordinal) ? installed : [current, .. installed];

            return _fontChoices;
        }
    }

    /// <summary>
    /// Gets the command that puts the default (or, for the project scope, the value of the user) back.
    /// </summary>
    public IRelayCommand ResetCommand { get; }

    /// <summary>
    /// Gets the value that the control shows, of the type of the declaration.
    /// </summary>
    public object? Value
    {
        get => _owner.GetDraftOrStored(this);
        set
        {
            if (Equals(value, Value))
                return;

            _owner.SetDraft(this, value);
        }
    }

    /// <summary>
    /// Gets or sets the value of a toggle.
    /// </summary>
    public bool ToggleValue
    {
        get => Value is true;
        set => Value = value;
    }

    /// <summary>
    /// Gets or sets the value of a numeric setting.
    /// </summary>
    public double NumberValue
    {
        get => Value is null ? 0.0 : Convert.ToDouble(Value, CultureInfo.InvariantCulture);
        set => Value = Descriptor.ValueType == typeof(double) ? value : Convert.ChangeType(Math.Round(value), Descriptor.ValueType, CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Gets or sets the value of a text or list setting.
    /// </summary>
    public string TextValue
    {
        get => Value as string ?? string.Empty;
        set => Value = value;
    }

    /// <summary>
    /// Gets a value indicating whether the setting differs from its default, or from what it inherits, so the window marks it.
    /// </summary>
    public bool IsModified => _owner.IsModified(this);

    /// <summary>
    /// Gets the text under the control that says what the default is.
    /// </summary>
    public string DefaultText => _owner.DescribeBaseline(this);

    /// <summary>
    /// Gets the reason that the value is refused, or an empty text.
    /// </summary>
    public string Error => _owner.GetError(this);

    /// <summary>
    /// Gets a value indicating whether the value is refused.
    /// </summary>
    public bool HasError => Error.Length > 0;

    internal void Refresh()
    {
        OnPropertyChanged(nameof(Value));
        OnPropertyChanged(nameof(ToggleValue));
        OnPropertyChanged(nameof(NumberValue));
        OnPropertyChanged(nameof(TextValue));
        // The list holds the stored value, which a switch of the scope or a hand edit can change; a name that differs from an installed one in case is listed too, because the selection matches exactly.
        _fontChoices = null;
        OnPropertyChanged(nameof(FontChoices));
        OnPropertyChanged(nameof(IsModified));
        OnPropertyChanged(nameof(DefaultText));
        OnPropertyChanged(nameof(Error));
        OnPropertyChanged(nameof(HasError));
        ResetCommand.NotifyCanExecuteChanged();
    }

    internal void Reset()
        => _owner.ResetItem(this);

    // The decimals a step needs, up to three: 0.5 shows one, 0.25 two.
    private static int DecimalPlacesOf(double step)
    {
        var places = 0;

        while (places < 3 && Math.Abs(step - Math.Round(step)) > 1e-9)
        {
            step *= 10.0;
            places++;
        }

        return places;
    }

    private static OptionKind KindOf(SettingDescriptor descriptor)
    {
        if (descriptor.Editor is SettingEditorHint.Choice)
            return OptionKind.Choice;

        if (descriptor.Editor is SettingEditorHint.Font)
            return OptionKind.Font;

        Type type = descriptor.ValueType;

        if (type == typeof(bool))
            return OptionKind.Toggle;

        return type == typeof(int) || type == typeof(double) || type == typeof(long) || type == typeof(float) ? OptionKind.Number : OptionKind.Text;
    }
}
