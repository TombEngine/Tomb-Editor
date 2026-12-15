namespace R8Codemod;

internal static class Program
{
    private const string Usage = """
        R8 codemod (DARKUI-WPF-R8-PLAN.md, section 2.9)

        Usage: dotnet run --project Tools/R8Codemod -- [options] <file-or-folder>...

        Rewrites the host XAML and C# files to the keys of DarkUI.WPF:
          - the old alias keys of darkui-tokens.json to the token keys ({DynamicResource Old}, {StaticResource Old}, and the C# string
            forms that the HostAliasReadTests guard counts), when the new key has the same value on every theme;
          - x:Static uses of a member of Defaults to a StaticResource of the Metric_ resource of the member, also in property elements, and removes the xmlns that becomes unused.
        What it will not rewrite it reports as refused, with the reason. It is idempotent, and it never touches DarkUI/DarkUI.WPF.

        Options:
          --write          write the changed files (the default is a dry run that prints the counts and writes nothing)
          --aliases        only the alias key renames
          --defaults       only the Defaults rewrites
          --verbose        print every edit and every refusal
          --strict         exit with 1 when anything is refused
          --root <folder>  the repository root (default: the folder with Tomb Editor.slnx at or above the current folder)
          --help           this text

        A folder is searched like the guard tests do (no bin, obj, Tests or *.Tests folders). Exit codes: 0 done, 1 refusals with --strict, 2 error.
        """;

    private static int Main(string[] args)
    {
        bool write = false;
        bool aliases = false;
        bool defaults = false;
        bool verbose = false;
        bool strict = false;
        string? root = null;
        var paths = new List<string>();

        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--help" or "-h" or "-?":
                    Console.WriteLine(Usage);
                    return 0;

                case "--write":
                    write = true;
                    break;

                case "--aliases":
                    aliases = true;
                    break;

                case "--defaults":
                    defaults = true;
                    break;

                case "--verbose":
                    verbose = true;
                    break;

                case "--strict":
                    strict = true;
                    break;

                case "--root" when i + 1 < args.Length:
                    root = args[++i];
                    break;

                default:
                    if (args[i].StartsWith("--", StringComparison.Ordinal))
                    {
                        Console.Error.WriteLine($"Unknown option {args[i]}. Use --help.");
                        return 2;
                    }

                    paths.Add(args[i]);
                    break;
            }
        }

        if (paths.Count == 0)
        {
            Console.Error.WriteLine("Name at least one file or folder (the repository root for everything). Use --help.");
            return 2;
        }

        root = root is null ? RepositoryLayout.FindRoot(Directory.GetCurrentDirectory()) : Path.GetFullPath(root);

        if (root is null || !File.Exists(Path.Combine(root, RepositoryLayout.SolutionFile)))
        {
            Console.Error.WriteLine($"The repository root (the folder with {RepositoryLayout.SolutionFile}) was not found. Pass --root.");
            return 2;
        }

        // Without a kind flag a run does both.
        var rewrite = aliases || defaults ? new RewriteOptions(aliases, defaults) : RewriteOptions.All;

        try
        {
            CodemodReport report = CodemodRunner.Run(new CodemodOptions(root, paths, rewrite, write));

            ReportPrinter.Print(report, write, verbose, Console.Out);

            if (report.Problems.Count > 0)
                return 2;

            return strict && report.Files.Any(static file => file.Result.Refusals.Count > 0) ? 1 : 0;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            Console.Error.WriteLine(exception.Message);
            return 2;
        }
    }
}
