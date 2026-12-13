using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Toolkit.Localization;
using TombLib.WPF;

namespace TestSupport;

/// <summary>
/// The key check of the Toolkit for the views that read the texts of the suite through the <c>Localize</c> extension of TombLib.WPF: every key that a XAML file
/// asks for resolves in the English files, so a missing text fails a test and not a screen.
/// </summary>
/// <remarks>
/// This file is linked into the test projects of the applications. The keys are scoped as <see cref="LocalizeExtension"/> scopes them: the class name of the file as
/// written, then <see cref="AppLocalization.ResolveKey"/> drops one suffix.
/// </remarks>
internal static class XamlLocalizationKeys
{
    private static readonly LocalizerOptions s_unscoped = new() { TypeNameSuffixes = [] };

    /// <summary>
    /// Finds the folder of the repository, the one that holds <c>Tomb Editor.sln</c>.
    /// </summary>
    /// <returns>The full path of the folder.</returns>
    public static string FindRepositoryRoot()
    {
        for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Tomb Editor.sln")))
                return directory.FullName;
        }

        throw new AssertFailedException("The folder of the repository was not found above " + AppContext.BaseDirectory + ".");
    }

    /// <summary>
    /// Finds the keys that the XAML files of folders ask for, as a lookup reads them.
    /// </summary>
    /// <param name="folders">The folders, relative to the repository root.</param>
    /// <returns>The absolute keys.</returns>
    public static IReadOnlyList<string> FindKeys(params string[] folders)
    {
        string root = FindRepositoryRoot();

        return
        [
            .. folders.SelectMany(folder => Directory.EnumerateFiles(Path.Combine(root, folder), "*.xaml", SearchOption.AllDirectories))
                .Where(static file => !IsBuildOutput(file))
                .SelectMany(static file => LocalizationKeyCheck.FindKeysInXaml(File.ReadAllText(file), s_unscoped))
                .Select(AppLocalization.ResolveKey)
        ];
    }

    /// <summary>
    /// Checks keys against the English files beside TombLib.WPF.dll, and fails with the keys that do not resolve.
    /// </summary>
    /// <param name="keys">The absolute keys.</param>
    /// <param name="minimumCount">The fewest keys that the scan must have found, so a scan that finds nothing does not pass.</param>
    public static void AssertAllResolve(IReadOnlyCollection<string> keys, int minimumCount)
    {
        Assert.IsTrue(keys.Count >= minimumCount, "The scan found only " + keys.Count + " keys.");

        Localizer localizer = AppLocalization.CreateLocalizer(AppLocalization.FindFolder());

        Assert.IsTrue(localizer.LoadLanguage("en"), "The English files were not found in " + AppLocalization.FindFolder() + ".");

        KeyCheckReport report = LocalizationKeyCheck.Check(localizer, keys);

        Assert.AreEqual(string.Empty, string.Join(", ", report.Unresolved), "Keys that the views ask for and the language files do not have.");
    }

    private static bool IsBuildOutput(string file)
        => file.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar, StringComparison.Ordinal)
            || file.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar, StringComparison.Ordinal);
}
