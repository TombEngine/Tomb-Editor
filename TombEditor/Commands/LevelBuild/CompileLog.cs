#nullable enable

using System;
using System.Collections.Generic;
using TombLib.Utils;

namespace TombEditor.Commands.LevelBuild;

/// <summary>
/// The log of one compile: the progress reporter that the compiler writes to, which keeps every message as a line instead of showing it. The lines of a message of several lines are joined
/// with a space, and empty messages are left out.
/// </summary>
/// <remarks>The compilers report from worker threads as well (the rooms of a Tomb Engine level are built in parallel), so the log takes one line at a time.</remarks>
public sealed class CompileLog : IProgressReporter
{
    private static readonly char[] s_lineBreaks = ['\r', '\n'];

    private readonly List<CompileLogEntry> _entries = [];
    private readonly object _lock = new();

    /// <summary>Gets a copy of the lines of the log, in the order they were reported.</summary>
    public IReadOnlyList<CompileLogEntry> Entries
    {
        get
        {
            lock (_lock)
                return [.. _entries];
        }
    }

    /// <summary>Adds an error: a problem that stopped the compile or kept it from starting.</summary>
    /// <param name="message">The text of the error.</param>
    public void ReportError(string message)
        => Add(CompileLogKind.Error, message);

    /// <inheritdoc />
    public void ReportWarn(string message)
        => Add(CompileLogKind.Warning, message);

    /// <inheritdoc />
    public void ReportInfo(string message)
        => Add(CompileLogKind.Info, message);

    /// <inheritdoc />
    public void ReportProgress(float progress, string message)
        => Add(CompileLogKind.Info, message);

    // The compilers ask no question; the loaders of the level, which can, do not run in a compile.
    /// <inheritdoc />
    public void RaiseDialog(IDialogDescription description) { }

    private void Add(CompileLogKind kind, string? message)
    {
        if (string.IsNullOrWhiteSpace(message))
            return;

        string line = string.Join(' ', message.Split(s_lineBreaks, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

        lock (_lock)
            _entries.Add(new CompileLogEntry(_entries.Count, kind, line));
    }
}
