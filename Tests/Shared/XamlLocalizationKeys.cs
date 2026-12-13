using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Toolkit.Localization;
using TombLib.WPF;

namespace TestSupport;

/// <summary>
/// The key check of the Toolkit for the views that read the texts of the suite through the <c>Localize</c> extension of TombLib.WPF: every key that a XAML file
/// asks for resolves in the English files, so a missing text fails a test and not a screen.
/// </summary>
/// <remarks>
/// This file is linked into the test projects of the applications. The keys are scoped by the code that scopes them at run time,
/// <see cref="LocalizeExtension.ScopeKey(string, string, string)"/> over the <c>x:Class</c> of the file, then <see cref="AppLocalization.ResolveKey"/> drops one suffix.
/// </remarks>
internal static partial class XamlLocalizationKeys
{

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
                .SelectMany(static file => FindKeysInXaml(File.ReadAllText(file)))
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

        // The check counts a plural object (key.other) as resolved, but the indexer that the views bind to never selects a plural form.
        string[] plurals = [.. keys.Distinct().Where(key => !localizer.TryGetValue(key, out _))];

        Assert.AreEqual(string.Empty, string.Join(", ", plurals), "Keys that name a plural object, which a view shows as its last segment.");
    }

    // The keys of the Localize extensions of one file, with the prefix (tomb:, tombLib:) of any namespace; a file without x:Class keeps only its absolute keys.
    private static IEnumerable<string> FindKeysInXaml(string xaml)
    {
        Match classMatch = ClassAttribute().Match(xaml);
        string? fullName = classMatch.Success ? classMatch.Groups["class"].Value : null;
        int lastDot = fullName?.LastIndexOf('.') ?? -1;

        foreach (Match match in LocalizeExtensionUse().Matches(xaml))
        {
            string key = match.Groups["key"].Value;

            if (key.StartsWith('~'))
                yield return key.TrimStart('~');
            else if (fullName is not null)
                yield return LocalizeExtension.ScopeKey(lastDot < 0 ? null : fullName[..lastDot], fullName[(lastDot + 1)..], key);
        }
    }

    [GeneratedRegex(""""x:Class\s*=\s*"(?<class>[^"]+)"""", RegexOptions.CultureInvariant)]
    private static partial Regex ClassAttribute();

    [GeneratedRegex("""\{\s*(?:[\w.-]+:)?Localize(?:Extension)?\s+(?:Key\s*=\s*)?(?<key>[^\s,}]+)""", RegexOptions.CultureInvariant)]
    private static partial Regex LocalizeExtensionUse();

    private static bool IsBuildOutput(string file)
        => file.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar, StringComparison.Ordinal)
            || file.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar, StringComparison.Ordinal);
}
