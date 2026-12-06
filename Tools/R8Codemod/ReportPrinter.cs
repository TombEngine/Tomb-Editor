namespace R8Codemod;

/// <summary>Prints a report: the files with their counts, the refusals, and the totals by project.</summary>
internal static class ReportPrinter
{
    /// <summary>Prints the report of a run.</summary>
    /// <param name="report">The report.</param>
    /// <param name="write">Whether the run wrote the files; a dry run says so.</param>
    /// <param name="verbose">Whether to print every edit and every refusal; otherwise the refusals are summarised by reason.</param>
    /// <param name="output">Where to print.</param>
    public static void Print(CodemodReport report, bool write, bool verbose, TextWriter output)
    {
        output.WriteLine(write ? "R8 codemod: files written." : "R8 codemod: dry run, nothing is written.");
        output.WriteLine();

        foreach (FileOutcome file in report.Files.Where(static file => file.Result.Edits.Count > 0 || file.Result.Refusals.Count > 0))
        {
            output.WriteLine($"{file.RelativePath}: {Describe(file.Result)}");

            if (!verbose)
                continue;

            foreach (Edit edit in file.Result.Edits)
                output.WriteLine($"    line {edit.Line}: {edit.Before}  ->  {edit.After}");

            foreach (Refusal refusal in file.Result.Refusals)
                output.WriteLine($"    line {refusal.Line}: REFUSED {refusal.Text}: {refusal.Reason}");
        }

        PrintRefusals(report, verbose, output);
        PrintProjects(report, output);

        foreach (string problem in report.Problems)
            output.WriteLine($"ERROR {problem}");
    }

    private static string Describe(RewriteResult result)
    {
        var parts = new List<string>();

        AddCount(parts, "alias", result.Edits.Count(static edit => edit.Kind == UseKind.Alias));
        AddCount(parts, "defaults", result.Edits.Count(static edit => edit.Kind == UseKind.Defaults));
        AddCount(parts, "xmlns removed", result.NamespacesRemoved);
        AddCount(parts, "xmlns kept", result.NamespacesKept);
        AddCount(parts, "refused", result.Refusals.Count);

        return string.Join(", ", parts);
    }

    private static void AddCount(List<string> parts, string name, int count)
    {
        if (count > 0)
            parts.Add($"{name} {count}");
    }

    private static void PrintRefusals(CodemodReport report, bool verbose, TextWriter output)
    {
        var groups = report.Files
            .SelectMany(static file => file.Result.Refusals.Select(refusal => (file.RelativePath, Refusal: refusal)))
            .GroupBy(static pair => pair.Refusal.Reason, StringComparer.Ordinal)
            .OrderByDescending(static group => group.Count())
            .ThenBy(static group => group.Key, StringComparer.Ordinal)
            .ToArray();

        if (groups.Length == 0)
            return;

        output.WriteLine();
        output.WriteLine("Refused (left as they are):");

        foreach (var group in groups)
        {
            output.WriteLine($"  {group.Count()} x {group.Key}");

            foreach (var pair in verbose ? group : group.Take(3))
                output.WriteLine($"      {pair.RelativePath}:{pair.Refusal.Line}  {pair.Refusal.Text}");

            if (!verbose && group.Count() > 3)
                output.WriteLine($"      ... and {group.Count() - 3} more (--verbose lists them)");
        }
    }

    private static void PrintProjects(CodemodReport report, TextWriter output)
    {
        output.WriteLine();
        output.WriteLine("By project (found = rewritten + refused, the number that the host guard tests count):");
        output.WriteLine($"  {"project",-8} {"alias found",12} {"rewritten",10} {"refused",8}   {"defaults found",15} {"rewritten",10} {"refused",8}   {"xmlns removed",14} {"files changed",14}");

        foreach (string project in RepositoryLayout.ProjectNames)
        {
            FileOutcome[] files = [.. report.Files.Where(file => file.Project == project)];

            if (files.Length == 0)
                continue;

            int aliasEdits = files.Sum(static file => file.Result.Edits.Count(static edit => edit.Kind == UseKind.Alias));
            int aliasRefused = files.Sum(static file => file.Result.Refusals.Count(static refusal => refusal.Kind == UseKind.Alias));
            int defaultsEdits = files.Sum(static file => file.Result.Edits.Count(static edit => edit.Kind == UseKind.Defaults));
            int defaultsRefused = files.Sum(static file => file.Result.Refusals.Count(static refusal => refusal.Kind == UseKind.Defaults));

            output.WriteLine(
                $"  {project,-8} {aliasEdits + aliasRefused,12} {aliasEdits,10} {aliasRefused,8}   {defaultsEdits + defaultsRefused,15} {defaultsEdits,10} {defaultsRefused,8}   "
                + $"{files.Sum(static file => file.Result.NamespacesRemoved),14} {files.Count(static file => file.Changed),14}");
        }
    }
}
