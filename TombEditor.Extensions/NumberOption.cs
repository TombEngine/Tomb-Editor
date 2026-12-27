namespace TombEditor.Extensions;

/// <summary>
/// An option that is a number in a range.
/// </summary>
/// <param name="Name">The name of the option inside the extension.</param>
/// <param name="Title">The title that the user sees.</param>
/// <param name="Default">The value until the user changes it.</param>
/// <param name="Minimum">The smallest value.</param>
/// <param name="Maximum">The largest value.</param>
public sealed record NumberOption(string Name, string Title, double Default, double Minimum, double Maximum) : ExtensionOption<double>(Name, Title, Default)
{
    /// <summary>Gets how far one step of the arrows goes.</summary>
    public double Step { get; init; } = 1;

    /// <summary>Gets the number of digits after the point; none makes it a whole number.</summary>
    public int Decimals { get; init; }

    /// <summary>Gets the unit that is shown after the number, such as <c>seconds</c>.</summary>
    public string Unit { get; init; } = string.Empty;
}
