#nullable enable

namespace TombEditor;

/// <summary>
/// The work of an extension that runs a command of the editor (<see cref="LegacyUndoBridge.BeginRun(string, UndoWork)"/>).
/// </summary>
/// <param name="Author">The id of the extension, to which the step of the command belongs.</param>
internal sealed record UndoWork(string Author)
{
    /// <summary>
    /// Gets what the command is a part of, such as one run of a command of the extension, or <see langword="null"/>. The command joins the newest step when that has the same owner and nothing else came
    /// after it.
    /// </summary>
    public object? Owner { get; init; }

    /// <summary>Gets the title of the step, or <see langword="null"/> for that of the command.</summary>
    public string? Title { get; init; }
}
