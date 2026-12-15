using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;

namespace TombLib.Tests.Repository;

/// <summary>
/// Keeps the tracked files of the repository free of leftovers: output of test runs, line endings other than LF in the index, non-ASCII
/// characters in source files, and comments that cite plans, phases, steps, review rounds, design or decision ids, dates or package preview versions.
/// The checks read <c>git ls-files</c>, so they see exactly what a clone contains, and they skip the catalog files, which an external team curates.
/// </summary>
[TestClass]
public class RepositoryHygieneTests
{
    private const string PendingCleanupReason = "Enabled once the comment and character sweeps of every project are finished: until then the repository still holds hits.";

    // The catalog files are curated by an external team: their content and line endings are never judged here.
    private static readonly string[] s_externalPrefixes = ["TombLib/TombLib/Catalogs/", "NgXmlBuilder/NG/"];

    private static readonly string[] s_asciiExtensions = [".cs", ".xaml", ".csproj", ".props", ".targets"];

    private static readonly string[] s_commentExtensions = [".cs", ".xaml", ".csproj", ".props", ".targets", ".yml", ".editorconfig"];

    // Source files whose purpose needs non-ASCII characters (test data for encodings and text handling) or that a tool generates.
    private static readonly Dictionary<string, string> s_nonAsciiAllowList = new(StringComparer.Ordinal)
    {
        ["Tests/TombIDE.ScriptingStudio.Tests/Agent/AgentChangeModelTests.cs"] = "Tests text that contains a Hangul filler character.",
        ["Tests/TombIDE.ScriptingStudio.Tests/Automation/FinishingRulesTests.cs"] = "Tests text with accented letters.",
        ["Tests/TombIDE.ScriptingStudio.Tests/Documents/DocumentsCoreTests.cs"] = "Tests text with a non-ASCII letter.",
        ["Tests/TombIDE.ScriptingStudio.Tests/Documents/DraftTests.cs"] = "Tests text with an accented letter.",
        ["Tests/TombLib.Scripting.Tests/IrisScript/Building/NgCenterBuilderTests.cs"] = "Tests file names and text in several scripts.",
        ["Tests/TombLib.Scripting.Tests/IrisScript/CompilerFileCopyTests.cs"] = "Tests file names and text in several scripts.",
        ["Tests/TombLib.Scripting.Tests/IrisScript/IrisScriptDescriptionCatalogServiceTests.cs"] = "Tests the handling of an invalid character in a description.",
        ["Tests/TombLib.Scripting.Wpf.Tests/ScriptEditorAdornmentsTests.cs"] = "Tests text with a zero-width character.",
    };

    // Comments that match a pattern for a reason that is not a plan citation, with the reason.
    private static readonly Dictionary<string, string> s_commentAllowList = new(StringComparer.Ordinal)
    {
        ["TombLib/TombLib/LevelData/Compilers/TombEngine/TombEngineTexInfoManager.cs"] = "Phase 1 and Phase 2 name the stages of the lookup, not a plan.",
    };

    // Each pattern is applied to the text of one comment. A bare letter and number (F3, Ctrl+F, [N-1]) never matches on its own: an id
    // counts only inside a parenthetical that also holds a plan word, or as one of the forms listed here.
    private static readonly (string Name, Regex Pattern)[] s_commentPatterns =
    [
        ("plan", Create(@"\b(?:rewrite|redesign|modernization|parity|integration|R[0-9]+|DarkUI|scripting studio) plan\b|\bplan[ ,]+(?:step|steps|section|sections|phase|phases)\b|\(plan\b|\bplan [A-Z][0-9]+\b|\b(?:in|of) the plan\b")),
        ("phase", Create(@"\b[Pp]hase [0-9]+\b")),
        ("step", Create(@"\b[Ss]tep [0-9]+\.[0-9]+\b")),
        ("decisions", Create(@"\bDECISIONS(?:-SUITE)?\b")),
        ("owner", Create(@"\bowner (?:round|item|items|choice|decision|decisions|feedback|rule|review|request)\b")),
        ("round", Create(@"\b(?:review|feedback|owner) rounds? ?[0-9]*\b|\bround [0-9]+\b")),
        ("lane", Create(@"\b(?:lane|spike|checkpoint|survey) [A-Z]?[0-9]+\b")),
        ("tag", Create(@"\[[A-Z]{3,}[A-Z0-9]*-[A-Z0-9-]+\]")),
        ("preview", Create(@"\bpreview\.[0-9]+|\bToolkit [0-9]+\.[0-9]+|\b83\.[0-9]+\b")),
        ("date", Create(@"\b20[0-9]{2}-[01][0-9]-[0-3][0-9]\b")),
        ("id", Create(@"\((?=[^()]*\b(?:plan|phase|step|slice|round|review|design|decisions?|DECISIONS|owner|finding|lane|spike|report|table)\b)(?=[^()]*(?:\b[A-Z]{1,2}[0-9]{1,3}[a-z]?\b|\b[A-Z]\.[0-9]{1,3}\b|\b[0-9]+\.[0-9]+[a-z]?\b))[^()]*\)")),
    ];

    private static readonly Regex s_slashComment = Create(@"(?<![:""'])//.*$", RegexOptions.Multiline);

    private static readonly Regex s_xmlComment = Create(@"<!--.*?-->", RegexOptions.Singleline);

    private static readonly Regex s_hashComment = Create(@"^[ \t]*#.*$", RegexOptions.Multiline);

    private static readonly Lazy<string> s_repositoryRoot = new(FindRepositoryRoot);

    private static readonly Lazy<IReadOnlyList<TrackedFile>> s_trackedFiles = new(ListTrackedFiles);

    [TestMethod]
    public void TrackedTextFiles_AreStoredWithLfLineEndings()
    {
        string[] offending = s_trackedFiles.Value
            .Where(file => !IsExternal(file.Path))
            .Where(file => file.IndexEol is "i/crlf" or "i/mixed" or "i/cr")
            .Select(file => $"{file.Path} ({file.IndexEol})")
            .ToArray();

        Assert.AreEqual(0, offending.Length, "Tracked text files that the index stores with other line endings than LF:" + Environment.NewLine + Describe(offending));
    }

    [TestMethod]
    public void TrackedFiles_HoldNoTestRunOutput()
    {
        string[] offending = s_trackedFiles.Value
            .Where(file => file.Path.Split('/').Any(segment => segment.Equals("TestResults", StringComparison.OrdinalIgnoreCase)))
            .Select(file => file.Path)
            .ToArray();

        Assert.AreEqual(0, offending.Length, "Test run output must not be tracked:" + Environment.NewLine + Describe(offending));
    }

    [TestMethod]
    [Ignore(PendingCleanupReason)]
    public void SourceFiles_UseAsciiCharactersOnly()
    {
        List<string> offending = [];

        foreach (TrackedFile file in s_trackedFiles.Value)
        {
            if (IsExternal(file.Path) || !HasExtension(file.Path, s_asciiExtensions) || s_nonAsciiAllowList.ContainsKey(file.Path))
                continue;

            if (file.Path.EndsWith(".Designer.cs", StringComparison.OrdinalIgnoreCase))
                continue;

            string text = ReadText(file.Path);

            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] > 127 && text[i] != '﻿')
                {
                    int line = text.Take(i).Count(character => character == '\n') + 1;
                    offending.Add($"{file.Path}:{line} (U+{(int)text[i]:X4})");
                    break;
                }
            }
        }

        Assert.AreEqual(0, offending.Count, "Source files with non-ASCII characters:" + Environment.NewLine + Describe(offending));
    }

    [TestMethod]
    [Ignore(PendingCleanupReason)]
    public void Comments_DoNotCitePlansOrHistory()
    {
        List<string> offending = [];

        foreach (TrackedFile file in s_trackedFiles.Value)
        {
            if (IsExternal(file.Path) || file.Path.StartsWith("Libs/", StringComparison.Ordinal) || !HasExtension(file.Path, s_commentExtensions))
                continue;

            if (file.Path.EndsWith("RepositoryHygieneTests.cs", StringComparison.Ordinal) || s_commentAllowList.ContainsKey(file.Path))
                continue;

            string text = ReadText(file.Path);

            foreach (string comment in ReadComments(file.Path, text))
            {
                foreach ((string name, Regex pattern) in s_commentPatterns)
                {
                    Match match = pattern.Match(comment);

                    if (match.Success)
                    {
                        offending.Add($"{file.Path}: {name}: \"{match.Value}\"");
                        break;
                    }
                }
            }
        }

        Assert.AreEqual(0, offending.Count, "Comments that cite plans, phases, steps, rounds, ids, dates or preview versions (" + offending.Count + "):" + Environment.NewLine + Describe(offending));
    }

    private static Regex Create(string pattern, RegexOptions options = RegexOptions.None)
        => new(pattern, options | RegexOptions.CultureInvariant);

    private static IEnumerable<string> ReadComments(string path, string text)
    {
        if (path.EndsWith(".cs", StringComparison.Ordinal))
            return s_slashComment.Matches(text).Select(match => match.Value);

        if (path.EndsWith(".yml", StringComparison.Ordinal) || path.EndsWith(".editorconfig", StringComparison.Ordinal))
            return s_hashComment.Matches(text).Select(match => match.Value);

        return s_xmlComment.Matches(text).Select(match => match.Value);
    }

    private static bool IsExternal(string path)
        => s_externalPrefixes.Any(prefix => path.StartsWith(prefix, StringComparison.Ordinal));

    private static bool HasExtension(string path, string[] extensions)
        => extensions.Any(extension => path.EndsWith(extension, StringComparison.OrdinalIgnoreCase));

    private static string ReadText(string relativePath)
        => File.ReadAllText(Path.Combine(s_repositoryRoot.Value, relativePath), Encoding.UTF8);

    private static string Describe(IEnumerable<string> lines)
    {
        string[] all = lines.ToArray();
        string joined = string.Join(Environment.NewLine, all.Take(60));

        return all.Length > 60 ? joined + Environment.NewLine + $"... and {all.Length - 60} more." : joined;
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Tomb Editor.sln")))
                return directory.FullName;

            directory = directory.Parent;
        }

        throw new InvalidOperationException("The repository root (the folder of Tomb Editor.sln) was not found above " + AppContext.BaseDirectory);
    }

    private static IReadOnlyList<TrackedFile> ListTrackedFiles()
    {
        var startInfo = new ProcessStartInfo("git")
        {
            WorkingDirectory = s_repositoryRoot.Value,
            RedirectStandardOutput = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
        };

        startInfo.ArgumentList.Add("ls-files");
        startInfo.ArgumentList.Add("--eol");
        startInfo.ArgumentList.Add("-z");

        string output;

        try
        {
            using Process process = Process.Start(startInfo) ?? throw new InvalidOperationException("git did not start.");

            output = process.StandardOutput.ReadToEnd();
            process.WaitForExit();

            if (process.ExitCode != 0)
                Assert.Inconclusive("git ls-files failed: the folder is not a clone of the repository.");
        }
        catch (System.ComponentModel.Win32Exception)
        {
            Assert.Inconclusive("git is not available, so the tracked files cannot be listed.");
            throw;
        }

        // Each entry is "i/lf    w/crlf  attr/text=auto<TAB>path".
        List<TrackedFile> files = [];

        foreach (string entry in output.Split('\0', StringSplitOptions.RemoveEmptyEntries))
        {
            int tab = entry.IndexOf('\t');

            if (tab < 0)
                continue;

            string indexEol = entry[..tab].Split(' ', StringSplitOptions.RemoveEmptyEntries)[0];

            files.Add(new TrackedFile(entry[(tab + 1)..], indexEol));
        }

        return files;
    }

    private sealed record TrackedFile(string Path, string IndexEol);
}
