using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using DarkUI.WPF;

namespace ViewRender;

/// <summary>The <c>render</c> command: draws every view of the hosts, in every theme, into the output folder.</summary>
internal static class RenderRun
{
    private static readonly string[] s_spacedPanelNames = ["SpacedGrid", "SpacedStack", "SpacedStackPanel"];

    /// <summary>Runs the command; with no host named, each host runs in a process of its own, because a process holds one WPF application.</summary>
    /// <param name="args">The arguments after the command name.</param>
    /// <returns>The exit code: 0, or 1 when a host failed as a whole.</returns>
    public static int Run(string[] args)
    {
        RenderOptions? options = RenderOptions.Parse(args, out string error);

        if (options is null)
        {
            Console.Error.WriteLine(error);

            return 2;
        }

        if (options.Host is { } host)
            return RunHost(options, host);

        // The pictures and manifests of an earlier run, of every theme, would be compared as if they were this run's.
        foreach (Theme theme in Enum.GetValues<Theme>())
            Clean(Path.Combine(options.Output, theme.ToString()));

        int exitCode = 0;

        // The collapsed states of every panel, and the toggled states, are thousands of pictures for each theme, so each theme has a process of its own (and a longer limit); a run still has to name
        // the views that it draws (--filter) so that a group of views fits, and a call replaces the manifest of the host and theme that it draws.
        bool manyPictures = options.CollapseAllPanels || options.ToggleStates;
        List<string[]> runs = manyPictures && options.Themes.Length > 1
            ? [.. options.Themes.Select(theme => WithThemes(args, theme.ToString()))]
            : [[.. args]];
        TimeSpan limit = manyPictures ? TimeSpan.FromMinutes(60) : TimeSpan.FromMinutes(20);

        foreach (string[] run in runs)
        {
            foreach (HostKind kind in Enum.GetValues<HostKind>())
            {
                var start = new ProcessStartInfo(Environment.ProcessPath ?? throw new InvalidOperationException("The tool has no path."))
                {
                    UseShellExecute = false
                };

                start.ArgumentList.Add("render");

                foreach (string argument in run)
                    start.ArgumentList.Add(argument);

                start.ArgumentList.Add("--host");
                start.ArgumentList.Add(kind.ToString());

                using Process child = Process.Start(start) ?? throw new InvalidOperationException("The host did not start.");

                if (!child.WaitForExit(limit))
                {
                    child.Kill(entireProcessTree: true);
                    Console.Error.WriteLine("The " + kind + " host took more than " + (int)limit.TotalMinutes + " minutes and was stopped.");
                    exitCode = 1;
                }
                else if (child.ExitCode != 0)
                {
                    exitCode = 1;
                }
            }
        }

        return exitCode;
    }

    // The arguments with the themes of --themes replaced by one theme.
    private static string[] WithThemes(string[] args, string theme)
    {
        string[] copy = [.. args];

        for (int i = 0; i < copy.Length - 1; i++)
        {
            if (copy[i] == "--themes")
                copy[i + 1] = theme;
        }

        return copy;
    }

    private static int RunHost(RenderOptions options, HostKind host)
    {
        int bad = 0;
        Exception? failure = RenderHost.Run(host, () =>
        {
            foreach (Theme theme in options.Themes)
            {
                ThemeManager.Apply(theme);
                bad += RenderTheme(options, host, theme);
            }
        });

        if (failure is not null)
        {
            Console.Error.WriteLine("The " + host + " host failed: " + failure);

            return 1;
        }

        if (bad > 0)
        {
            Console.Error.WriteLine($"{bad} pictures failed or never settled; the manifests say why. A view that cannot be drawn on purpose is listed as not covered in the README and is skipped.");

            return 1;
        }

        return 0;
    }

    private static int RenderTheme(RenderOptions options, HostKind host, Theme theme)
    {
        string folder = Path.Combine(options.Output, theme.ToString());
        var rows = new List<ManifestRow>();
        var skipped = new List<SkippedView>();
        List<ViewEntry> views = ViewCatalog.Discover(host, options.Filters, skipped);

        if (host == HostKind.Ide)
            views.AddRange(IdeScenes.Entries(options.Filters));

        _ = Directory.CreateDirectory(folder);

        rows.AddRange(skipped.Select(static view => ManifestRow.Missing(view.Name, view.Host, "skipped", view.Reason)));

        foreach (ViewEntry entry in views)
        {
            RenderHost.ResetEditor();

            rows.Add(RenderOne(options, entry, folder, entry.Name, collapse: null));

            if (options.CollapseStates && rows[^1].Status == "ok")
                rows.AddRange(options.CollapseAllPanels ? CollapseAll.Render(options, entry, folder) : RenderCollapsedStates(options, entry, folder));

            if (options.ToggleStates && rows[^1].Status == "ok")
                rows.AddRange(RenderToggledStates(options, entry, folder));
        }

        // The scenes have their own shell and fixture folders; the shell scenarios below make theirs.
        IdeScenes.Release();

        // The shell of the IDE is drawn with the data of a project, over the fakes of the shell tests.
        if (host == HostKind.Ide && (options.Filters.Length == 0 || options.Filters.Any(static filter => WindowFilterMatches(filter))))
            rows.AddRange(ShellScenarios.Render(options, folder));

        ManifestRow.Write(Path.Combine(folder, "manifest-" + host.ToString().ToLowerInvariant() + ".tsv"), rows);

        int failed = rows.Count(static row => row.Status == "failed");
        int unsettled = rows.Count(static row => row.Status == "unsettled");

        Console.WriteLine($"{theme} / {host}: {rows.Count(static row => row.Status == "ok")} drawn, {failed} failed, {unsettled} unsettled, {rows.Count(static row => row.Status == "skipped")} not covered.");

        foreach (ManifestRow row in rows.Where(static row => row.Status is "failed" or "unsettled"))
            Console.Error.WriteLine($"  {row.Status}: {row.Name}: {row.Note}");

        return failed + unsettled;
    }

    private static bool WindowFilterMatches(string filter)
        => "TombIDE.Wpf.Views.ShellWindow".Contains(filter, StringComparison.OrdinalIgnoreCase);

    // Draws a fresh copy of a view; with a collapse target, the child of a spaced panel is collapsed before the picture.
    private static ManifestRow RenderOne(RenderOptions options, ViewEntry entry, string folder, string pictureName, (int Panel, int Child)? collapse, string? toggle = null)
    {
        FrameworkElement? view = null;

        _ = RenderHost.TakeUnhandled();

        try
        {
            view = ViewCatalog.Create(entry, out string dataContext);

            string note = string.Empty;

            if (collapse is { } target)
            {
                VisualTreeHelper.SetRootDpi(view, new DpiScale(1.0, 1.0));
                Renderer.Lay(view, new Size(options.FixedSize.Width, options.FixedSize.Height));
                RenderHost.Settle();

                Panel panel = FindSpacedPanels(view)[target.Panel];
                UIElement child = panel.Children[target.Child];

                note = Describe(panel, target.Panel) + " child " + target.Child + " " + Describe(child);
                child.Visibility = Visibility.Collapsed;
            }

            if (toggle is not null)
            {
                VisualTreeHelper.SetRootDpi(view, new DpiScale(1.0, 1.0));
                Renderer.Lay(view, new Size(options.FixedSize.Width, options.FixedSize.Height));
                RenderHost.Settle();

                ToggleTarget toggled = ToggleStates.Find(view).First(candidate => candidate.Key == toggle);

                note = ToggleStates.Toggle(toggled);
            }

            Picture picture = Renderer.Capture(view, entry, options);

            return ManifestRow.Save(folder, pictureName, entry.Host, picture, dataContext, note);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            Exception reason = exception.GetBaseException();

            if (Environment.GetEnvironmentVariable("VIEWRENDER_TRACE") is { Length: > 0 })
                Console.Error.WriteLine(pictureName + ": " + exception);

            return ManifestRow.Missing(pictureName, entry.Host, "failed", reason.GetType().Name + ": " + reason.Message);
        }
        finally
        {
            Release(view);
        }
    }

    private static List<ManifestRow> RenderCollapsedStates(RenderOptions options, ViewEntry entry, string folder)
    {
        var rows = new List<ManifestRow>();
        List<(int Panel, int Child)> targets = [];
        FrameworkElement? probe = null;

        // The panels and their visible children are read once, from a view that has been laid out; each state is then drawn from a view of its own.
        try
        {
            probe = ViewCatalog.Create(entry, out _);
            VisualTreeHelper.SetRootDpi(probe, new DpiScale(1.0, 1.0));
            Renderer.Lay(probe, new Size(options.FixedSize.Width, options.FixedSize.Height));
            RenderHost.Settle();

            List<Panel> panels = FindSpacedPanels(probe);

            for (int p = 0; p < panels.Count; p++)
            {
                for (int c = 0; c < panels[p].Children.Count; c++)
                {
                    if (panels[p].Children[c].Visibility == Visibility.Visible)
                        targets.Add((p, c));
                }
            }
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // A view that cannot be probed has no collapsed states; that is a failure of the run, not a view without panels.
            Exception reason = exception.GetBaseException();

            rows.Add(ManifestRow.Missing(entry.Name + "~probe", entry.Host, "failed", "the panels could not be listed: " + reason.GetType().Name + ": " + reason.Message));

            return rows;
        }
        finally
        {
            Release(probe);
        }

        foreach ((int panel, int child) in targets)
            rows.Add(RenderOne(options, entry, folder, entry.Name + "~c" + panel + "." + child, (panel, child)));

        return rows;
    }

    // One picture for each child of a panel of the view, with its visibility flipped; a key names the child whatever panel holds it (ToggleStates).
    private static List<ManifestRow> RenderToggledStates(RenderOptions options, ViewEntry entry, string folder)
    {
        var rows = new List<ManifestRow>();
        List<string> keys = [];
        FrameworkElement? probe = null;

        try
        {
            probe = ViewCatalog.Create(entry, out _);
            VisualTreeHelper.SetRootDpi(probe, new DpiScale(1.0, 1.0));
            Renderer.Lay(probe, new Size(options.FixedSize.Width, options.FixedSize.Height));
            RenderHost.Settle();

            keys.AddRange(ToggleStates.Find(probe).Select(static target => target.Key));
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            Exception reason = exception.GetBaseException();

            rows.Add(ManifestRow.Missing(entry.Name + "~probe", entry.Host, "failed", "the children could not be listed: " + reason.GetType().Name + ": " + reason.Message));

            return rows;
        }
        finally
        {
            Release(probe);
        }

        foreach (string key in keys)
            rows.Add(RenderOne(options, entry, folder, entry.Name + "~t" + ToggleStates.FileKey(key), null, key));

        return rows;
    }

    /// <summary>Finds the spaced panels of a laid out view, in the order of the visual tree. Any panel family that is called <c>SpacedGrid</c>, <c>SpacedStack</c> or <c>SpacedStackPanel</c> counts, so the order is the same before and after the move from one family to the other.</summary>
    /// <param name="root">The view.</param>
    /// <returns>The panels.</returns>
    public static List<Panel> FindSpacedPanels(DependencyObject root)
    {
        var panels = new List<Panel>();

        Walk(root);

        return panels;

        void Walk(DependencyObject node)
        {
            if (node is Panel panel && s_spacedPanelNames.Contains(node.GetType().Name))
                panels.Add(panel);

            int count = node is Visual or Visual3D ? VisualTreeHelper.GetChildrenCount(node) : 0;

            for (int i = 0; i < count; i++)
                Walk(VisualTreeHelper.GetChild(node, i));
        }
    }

    private static string Describe(UIElement element)
    {
        string name = element is FrameworkElement { Name.Length: > 0 } named ? "#" + named.Name : string.Empty;

        return element.GetType().Name + name + "@" + Grid.GetRow(element) + "," + Grid.GetColumn(element);
    }

    private static string Describe(Panel panel, int index)
        => "panel " + index + " " + panel.GetType().Name;

    private static void Release(FrameworkElement? view)
    {
        if (view is Window window)
        {
            try
            {
                window.Close();
            }
            catch (InvalidOperationException)
            {
                // A window that was never shown has nothing to close.
            }
        }
    }

    private static void Clean(string folder)
    {
        if (!Directory.Exists(folder))
            return;

        foreach (string file in Directory.GetFiles(folder, "*.png").Concat(Directory.GetFiles(folder, "manifest-*.tsv")))
            File.Delete(file);
    }
}
