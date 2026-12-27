using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.Generic;
using System.Linq;
using TombLib.Extensions;

namespace TombLib.Workbench.Wpf.Extensions;

/// <summary>The row of an option with one of several values, as a drop-down list.</summary>
/// <param name="option">The option.</param>
public partial class ChoiceOptionRow(ChoiceOption option) : ExtensionOptionRow(option)
{
    [ObservableProperty]
    private OptionChoice _selected = option.Choices[0];

    /// <summary>Gets the values that the user can choose.</summary>
    public IReadOnlyList<OptionChoice> Choices { get; } = option.Choices;

    /// <inheritdoc />
    public override object Value { get => Selected.Value; set => Selected = Choices.First(choice => choice.Value.Equals(value)); }
}
