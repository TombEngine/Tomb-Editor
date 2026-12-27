using System;

namespace TombEditor.Extensions;

/// <summary>
/// Takes what an extension adds to the editor.
/// </summary>
public interface IExtensionRegistration
{
    /// <summary>
    /// Adds a command.
    /// </summary>
    /// <param name="command">The command.</param>
    /// <exception cref="ArgumentException">The name is not valid, the title is empty, or the extension has a command of that name.</exception>
    void Add(ExtensionCommand command);
}
