namespace TombLib.Theming.Wpf;

/// <summary>
/// A part of an application that adds its own resources to the theme, such as the bridge of a control package or the colours of an
/// editor. The theme service calls every contributor while it builds a theme, before the theme replaces the one on screen.
/// </summary>
public interface IThemeContributor
{
    /// <summary>
    /// Gets the position of the contributor: the lower numbers contribute first, so a later write of the same key wins.
    /// </summary>
    int Order { get; }

    /// <summary>
    /// Adds the resources of the contributor to a theme that is about to be applied.
    /// </summary>
    /// <param name="contribution">The theme and the dictionary that the contributor writes into.</param>
    void Contribute(ThemeContribution contribution);
}
