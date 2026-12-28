using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using TombLib.Extensions;

namespace TombLib.Workbench.Wpf.Extensions;

/// <summary>The row of an option with one of several values, as radio buttons (<see cref="ChoiceStyle.Buttons"/>).</summary>
public sealed class ChoiceButtonsRow : ChoiceOptionRow
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ChoiceButtonsRow"/> class.
    /// </summary>
    /// <param name="option">The option.</param>
    public ChoiceButtonsRow(ChoiceOption option)
        : base(option)
        => Buttons = [.. option.Choices.Select(choice => new ChoiceButton(this, choice))];

    /// <summary>Gets the radio buttons, one for each choice.</summary>
    public IReadOnlyList<ChoiceButton> Buttons { get; }

    /// <inheritdoc />
    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);

        if (e.PropertyName != nameof(Selected))
            return;

        foreach (ChoiceButton button in Buttons)
            button.Refresh();
    }
}

/// <summary>One radio button of a <see cref="ChoiceButtonsRow"/>.</summary>
/// <param name="row">The row.</param>
/// <param name="choice">The choice that the button stands for.</param>
public sealed class ChoiceButton(ChoiceButtonsRow row, OptionChoice choice) : ObservableObject
{
    /// <summary>Gets the choice.</summary>
    public OptionChoice Choice => choice;

    /// <summary>Gets or sets a value indicating whether the choice is the selected one. Only the button of another choice ends that.</summary>
    public bool IsSelected
    {
        get => row.Selected == choice;
        set
        {
            if (value)
                row.Selected = choice;
        }
    }

    /// <summary>Tells the view that another choice may be selected.</summary>
    internal void Refresh()
        => OnPropertyChanged(nameof(IsSelected));
}
