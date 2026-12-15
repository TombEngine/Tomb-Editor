using System.Windows;
using System.Windows.Controls;

namespace TombLib.Workbench.Wpf.Options;

/// <summary>
/// Picks the control of a setting by its kind (plan T16, T43): the window declares one template for each kind and nothing else.
/// </summary>
public sealed class OptionControlSelector : DataTemplateSelector
{
    /// <summary>Gets or sets the template of a toggle.</summary>
    public DataTemplate? ToggleTemplate { get; set; }

    /// <summary>Gets or sets the template of a number.</summary>
    public DataTemplate? NumberTemplate { get; set; }

    /// <summary>Gets or sets the template of a text.</summary>
    public DataTemplate? TextTemplate { get; set; }

    /// <summary>Gets or sets the template of a list of values.</summary>
    public DataTemplate? ChoiceTemplate { get; set; }

    /// <summary>Gets or sets the template of a font.</summary>
    public DataTemplate? FontTemplate { get; set; }

    /// <inheritdoc/>
    public override DataTemplate? SelectTemplate(object? item, DependencyObject container)
        => item is OptionItemViewModel option
            ? option.Kind switch
            {
                OptionKind.Toggle => ToggleTemplate,
                OptionKind.Number => NumberTemplate,
                OptionKind.Choice => ChoiceTemplate,
                OptionKind.Font => FontTemplate,
                _ => TextTemplate
            }
            : base.SelectTemplate(item, container);
}
