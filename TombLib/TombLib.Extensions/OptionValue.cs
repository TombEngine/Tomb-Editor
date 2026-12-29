using System;

namespace TombLib.Extensions;

/// <summary>
/// An option with a value for it, for <see cref="IExtensionOptions.SetAsync(System.Collections.Generic.IReadOnlyList{OptionValue})"/>.
/// </summary>
public sealed class OptionValue
{
    private OptionValue(ExtensionOption option, object value)
    {
        Option = option;
        Value = value;
    }

    /// <summary>Gets the option.</summary>
    public ExtensionOption Option { get; }

    /// <summary>Gets the value, in the type of the option.</summary>
    public object Value { get; }

    /// <summary>
    /// Joins an option and a value.
    /// </summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="option">The option.</param>
    /// <param name="value">The value.</param>
    /// <returns>The two.</returns>
    /// <exception cref="ArgumentNullException">One of the two is <see langword="null"/>.</exception>
    public static OptionValue Create<T>(ExtensionOption<T> option, T value)
        => new(option ?? throw new ArgumentNullException(nameof(option)), value ?? throw new ArgumentNullException(nameof(value)));
}
