#nullable enable
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace TombLib.Utils;

/// <summary>
/// Starts things through the shell of Windows, so that a program has its window and its rights, a file opens with the program that is associated with it, an address opens in the browser
/// of the user, and a file is shown in Explorer. Nothing is waited for and nothing is read from the program; a program whose output matters is run with
/// <c>Nickelony.Toolkit.Subprocess</c>, which does not use the shell.
/// </summary>
/// <remarks>
/// Every member throws what <see cref="Process.Start(ProcessStartInfo)"/> throws (<see cref="System.ComponentModel.Win32Exception"/>, <see cref="System.InvalidOperationException"/>,
/// <see cref="IOException"/>); the caller decides what to tell the user.
/// </remarks>
public static class ShellLauncher
{
    /// <summary>
    /// Starts a program through the shell, so that it can ask for the rights it needs.
    /// </summary>
    /// <param name="fileName">The path of the program.</param>
    /// <param name="arguments">The arguments, one entry each; they are quoted for the program.</param>
    /// <param name="workingDirectory">The folder to start in, or <see langword="null"/> for the folder of the program.</param>
    public static void Start(string fileName, IReadOnlyList<string> arguments, string? workingDirectory = null)
        => StartAndHold(fileName, arguments, workingDirectory)?.Dispose();

    /// <summary>
    /// Starts a program as <see cref="Start"/> does and keeps hold of it, so that it can be told from other programs later.
    /// </summary>
    /// <param name="fileName">The path of the program.</param>
    /// <param name="arguments">The arguments, one entry each; they are quoted for the program.</param>
    /// <param name="workingDirectory">The folder to start in, or <see langword="null"/> for the folder of the program.</param>
    /// <returns>The program, which the caller disposes, or <see langword="null"/> when the shell does not tell which one it started.</returns>
    public static Process? StartAndHold(string fileName, IReadOnlyList<string> arguments, string? workingDirectory = null)
    {
        var startInfo = new ProcessStartInfo(fileName)
        {
            WorkingDirectory = workingDirectory ?? Path.GetDirectoryName(fileName) ?? string.Empty,
            UseShellExecute = true
        };

        foreach (string argument in arguments)
            startInfo.ArgumentList.Add(argument);

        return Process.Start(startInfo);
    }

    /// <summary>
    /// Opens a file, a folder or an address with what the shell associates with it: a document in its program, a folder in Explorer, an <c>https</c> address in the browser.
    /// </summary>
    /// <param name="target">The path or the address.</param>
    public static void Open(string target)
        => StartCore(new ProcessStartInfo(target) { UseShellExecute = true });

    /// <summary>
    /// Shows a file or a folder in Explorer, in its folder and selected.
    /// </summary>
    /// <param name="path">The path of the file or the folder; a relative path is relative to the current folder.</param>
    public static void Reveal(string path)
        => StartCore(new ProcessStartInfo("explorer.exe") { Arguments = GetRevealArguments(path), UseShellExecute = true });

    /// <summary>
    /// Makes the command line that makes Explorer select a path: <c>/select,"path"</c>, with the quotes around the path only. Explorer reads this one string itself; an argument that is
    /// quoted as a whole (what an argument list makes of <c>/select,"path"</c>) is not understood, and Explorer then shows another folder.
    /// </summary>
    /// <param name="path">The path of the file or the folder.</param>
    /// <returns>The command line, which has the full path.</returns>
    public static string GetRevealArguments(string path)
        => "/select,\"" + Path.GetFullPath(path) + "\"";

    private static void StartCore(ProcessStartInfo startInfo)
    {
        using Process? process = Process.Start(startInfo);
    }
}
