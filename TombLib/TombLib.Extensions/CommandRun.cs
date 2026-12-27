using System.Threading;

namespace TombLib.Extensions;

/// <summary>
/// One run of a command of an extension: what the program gives to <see cref="ExtensionCommand.RunAsync"/>. A later version of the library can tell more about the run here, and the commands
/// that exist keep working.
/// </summary>
public sealed class CommandRun
{
    /// <summary>Gets the token that is cancelled when the run should end early. A command that takes long hands it on or looks at it.</summary>
    public CancellationToken CancellationToken { get; init; }
}
