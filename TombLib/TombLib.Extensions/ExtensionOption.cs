namespace TombLib.Extensions;

/// <summary>
/// An option of an extension, described as plain data. The program shows it in the options, below the list of the extensions, and stores its value. The kinds are
/// <see cref="SwitchOption"/>, <see cref="NumberOption"/>, <see cref="TextOption"/>, <see cref="ChoiceOption"/> and <see cref="FileOption"/>.
/// </summary>
/// <param name="Name">The name of the option inside the extension: letters, digits, <c>-</c> and <c>_</c>. Keep it, because the value is stored under it.</param>
/// <param name="Title">The title that the user sees.</param>
public abstract record ExtensionOption(string Name, string Title);

/// <summary>
/// An option with a value of a type, which <see cref="IExtensionOptions"/> reads.
/// </summary>
/// <typeparam name="T">The type of the value.</typeparam>
/// <param name="Name">The name of the option inside the extension.</param>
/// <param name="Title">The title that the user sees.</param>
/// <param name="Default">The value until the user changes it.</param>
public abstract record ExtensionOption<T>(string Name, string Title, T Default) : ExtensionOption(Name, Title);
