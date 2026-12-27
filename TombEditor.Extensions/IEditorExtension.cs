namespace TombEditor.Extensions;

/// <summary>
/// The entry of an extension. An extension has exactly one public class that implements it.
/// </summary>
/// <remarks>
/// The constructor of the class names the services of the editor that the extension uses, and the editor passes them in: <see cref="IOpenLevel"/>,
/// <see cref="ILevelHistory"/>, <see cref="ILevelBuilds"/>, <see cref="ICommandStates"/>, <see cref="IExtensionMessages"/>, <see cref="IExtensionOptions"/>, <see cref="IExtensionTexts"/> and <see cref="IExtensionFiles"/>.
/// </remarks>
public interface IEditorExtension
{
    /// <summary>
    /// Tells the editor what the extension adds. The editor calls it once, on the UI thread, before the main window opens. No level can be relied on yet.
    /// </summary>
    /// <param name="registration">Takes what the extension adds. It is of no use after the call.</param>
    /// <remarks>An exception ends the start of the extension: the editor starts without it, turns it off and tells the user.</remarks>
    void Register(IExtensionRegistration registration);
}
