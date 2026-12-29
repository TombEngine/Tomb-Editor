#nullable enable

namespace TombLib.WPF.Dialogs.Licenses;

/// <summary>A row of the table with the components of a program.</summary>
/// <param name="component">The component.</param>
/// <param name="notStated">The text for a license that no source states.</param>
public sealed class ShippedComponentItemViewModel(ShippedComponent component, string notStated)
{
    /// <summary>Gets the component.</summary>
    public ShippedComponent Component { get; } = component;

    /// <summary>Gets the name, with the version when the list has one.</summary>
    public string Name { get; } = component.Version is { } version ? component.Name + " " + version : component.Name;

    /// <summary>Gets the license.</summary>
    public string License { get; } = component.License ?? notStated;

    /// <summary>Gets the copyright lines, in one line.</summary>
    public string Copyright { get; } = string.Join("; ", component.Copyright);

    /// <summary>Gets what a screen reader says for the row.</summary>
    public string AccessibleName => string.Join(", ", Copyright.Length > 0 ? [Name, License, Copyright] : new[] { Name, License });
}
