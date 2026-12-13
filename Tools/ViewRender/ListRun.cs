namespace ViewRender;

/// <summary>The <c>list</c> command: prints the views that the tool draws and the views that it does not, without drawing anything.</summary>
internal static class ListRun
{
    /// <summary>Runs the command.</summary>
    /// <param name="args">Optionally <c>--filter text,text</c>.</param>
    /// <returns>0.</returns>
    public static int Run(string[] args)
    {
        string[] filters = args is ["--filter", { } value] ? value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) : [];

        foreach (HostKind host in Enum.GetValues<HostKind>())
        {
            var skipped = new List<SkippedView>();

            foreach (ViewEntry view in ViewCatalog.Discover(host, filters, skipped))
                Console.WriteLine($"{host}\tdrawn\t{view.Name}");

            foreach (SkippedView view in skipped)
                Console.WriteLine($"{host}\tnot covered\t{view.Name}\t{view.Reason}");
        }

        return 0;
    }
}
