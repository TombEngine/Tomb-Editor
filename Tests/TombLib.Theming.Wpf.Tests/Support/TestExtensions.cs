using System.Runtime.CompilerServices;

namespace TombLib.Theming.Wpf.Tests;

/// <summary>
/// Helpers for the assertions of the tests of this project.
/// </summary>
internal static class TestExtensions
{
    /// <summary>
    /// Gets a value that the test expects to exist.
    /// </summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="value">The value.</param>
    /// <param name="expression">The text of the expression, for the message of the failure.</param>
    /// <returns>The value.</returns>
    public static T Required<T>(this T? value, [CallerArgumentExpression(nameof(value))] string? expression = null)
        where T : class
        => value ?? throw new AssertFailedException($"Expected {expression} to have a value.");
}
