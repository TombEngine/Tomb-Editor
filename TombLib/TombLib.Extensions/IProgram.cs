using System;

namespace TombLib.Extensions;

/// <summary>
/// The program in which the extension runs.
/// </summary>
public interface IProgram
{
    /// <summary>Gets the name of the program in the description file of an extension, such as <c>TombEditor</c>, <c>WadTool</c>, <c>SoundTool</c> or <c>TombIDE</c>.</summary>
    string Id { get; }

    /// <summary>Gets the name of the program that the user sees, such as <c>Tomb Editor</c>.</summary>
    string Name { get; }

    /// <summary>
    /// Raised once on the UI thread when the main window is shown and the user can work. An extension that does something by itself, such as watching a folder, starts it here.
    /// </summary>
    event Action Ready;

    /// <summary>
    /// Raised once on the UI thread when the user has closed the program, after the question about unsaved changes. The program waits for the handlers and ends then, so an extension stops its work
    /// here and closes its files. It is not raised when the program crashes.
    /// </summary>
    event Action Ending;
}
