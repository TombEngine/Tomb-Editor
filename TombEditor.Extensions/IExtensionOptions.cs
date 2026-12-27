namespace TombEditor.Extensions;

/// <summary>
/// Reads the options of the extension.
/// </summary>
public interface IExtensionOptions
{
    /// <summary>
    /// Gets the value of an option. Ask each time that the value is used, because the user can change it.
    /// </summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="option">The option, which the extension has registered.</param>
    /// <returns>The value of the user, or the default.</returns>
    T Get<T>(ExtensionOption<T> option);
}
