using System;

namespace TombLib.Extensions;

/// <summary>
/// Writes to the log file of the program, between the lines of the program and of the other extensions. Each line carries <c>Extension</c> and the id of the extension, which the program sets.
/// Only the program implements it, and a later version can add members.
/// </summary>
/// <remarks>
/// It can be called on any thread and does not throw. The user chooses in the options which levels the file has. An extension that writes very many lines in a short time loses the rest of them, and the log says
/// how many. What the user has to know belongs into <see cref="IExtensionMessages"/>.
/// </remarks>
/// <example>
/// <code>
/// log.Info($"{count} files were copied to {folder}.");
///
/// catch (IOException exception)
/// {
///     log.Error("The copy failed.", exception);
/// }
/// </code>
/// </example>
public interface IExtensionLog
{
    /// <summary>Writes something that happened as it should.</summary>
    /// <param name="text">The text.</param>
    void Info(string text);

    /// <summary>Writes something that did not go as it should, while the work went on.</summary>
    /// <param name="text">The text.</param>
    /// <param name="exception">What was thrown, which is written with its stack, or <see langword="null"/>.</param>
    void Warning(string text, Exception? exception = null);

    /// <summary>Writes something that failed.</summary>
    /// <param name="text">The text.</param>
    /// <param name="exception">What was thrown, which is written with its stack, or <see langword="null"/>.</param>
    void Error(string text, Exception? exception = null);
}
