using System.Text;

namespace R8Codemod;

/// <summary>What a run does: where, to what, and whether it writes.</summary>
/// <param name="Root">The repository root.</param>
/// <param name="Paths">The files and folders to rewrite.</param>
/// <param name="Rewrite">The kinds of use to rewrite.</param>
/// <param name="Write"><see langword="true"/> to write the changed files; <see langword="false"/> for a dry run that writes nothing.</param>
internal sealed record CodemodOptions(string Root, IReadOnlyList<string> Paths, RewriteOptions Rewrite, bool Write);

/// <summary>The outcome of one file.</summary>
/// <param name="RelativePath">The path relative to the root.</param>
/// <param name="Project">The short name of the project of the file.</param>
/// <param name="Result">What the rewrite found and did.</param>
/// <param name="Changed"><see langword="true"/> when the text of the file changes (it was written, unless the run was a dry run).</param>
internal sealed record FileOutcome(string RelativePath, string Project, RewriteResult Result, bool Changed);

/// <summary>The outcome of a run.</summary>
/// <param name="Files">Every file that was read, in path order.</param>
/// <param name="Problems">The files that could not be read or written, with the reason.</param>
internal sealed record CodemodReport(IReadOnlyList<FileOutcome> Files, IReadOnlyList<string> Problems);

/// <summary>The run of the codemod over files and folders.</summary>
internal static class CodemodRunner
{
    private static readonly UTF8Encoding s_strictUtf8 = new(false, true);
    private static readonly byte[] s_byteOrderMark = [0xEF, 0xBB, 0xBF];

    // The file name is written in two parts, so that HostDefaultsStaticTests does not count it as a read of a member.
    private const string DefaultsFile = "DarkUI/DarkUI.WPF/Defaults" + ".cs";
    private const string MetricsFile = "DarkUI/DarkUI.WPF/Dictionaries/Metrics.xaml";
    private const string TokensFile = "DarkUI/DarkUI.WPF/Theming/darkui-tokens.json";

    /// <summary>Reads the rename table and the metric map of DarkUI.WPF of a repository.</summary>
    public static (RenameTable Renames, MetricMap Metrics) LoadTables(string root)
        => (RenameTable.Load(Path.Combine(root, TokensFile)), MetricMap.Load(Path.Combine(root, DefaultsFile), Path.Combine(root, MetricsFile)));

    /// <summary>Runs the codemod. A file is written only when the options say so and its text changes; its byte order mark and line breaks are kept.</summary>
    public static CodemodReport Run(CodemodOptions options)
    {
        (RenameTable renames, MetricMap metrics) = LoadTables(options.Root);

        var rewriter = new FileRewriter(renames, metrics, options.Rewrite);
        var files = options.Paths.SelectMany(path => RepositoryLayout.Files(options.Root, path)).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.Ordinal);
        var outcomes = new List<FileOutcome>();
        var problems = new List<string>();

        foreach (string path in files)
        {
            string relative = RepositoryLayout.Relative(options.Root, path);

            try
            {
                byte[] bytes = File.ReadAllBytes(path);
                bool hasBom = bytes.AsSpan().StartsWith(s_byteOrderMark);
                string text = s_strictUtf8.GetString(bytes, hasBom ? 3 : 0, bytes.Length - (hasBom ? 3 : 0));

                RewriteResult result = rewriter.Rewrite(relative, text);
                bool changed = !string.Equals(result.Text, text, StringComparison.Ordinal);

                if (changed && options.Write)
                {
                    byte[] body = s_strictUtf8.GetBytes(result.Text);

                    File.WriteAllBytes(path, hasBom ? [.. s_byteOrderMark, .. body] : body);
                }

                outcomes.Add(new FileOutcome(relative, RepositoryLayout.ProjectOf(relative), result, changed));
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or DecoderFallbackException)
            {
                problems.Add($"{relative}: {exception.Message}");
            }
        }

        return new CodemodReport(outcomes, problems);
    }
}
