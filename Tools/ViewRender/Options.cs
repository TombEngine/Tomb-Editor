using System.IO;
using DarkUI.WPF;

namespace ViewRender;

/// <summary>The host that runs a view: the two kinds of application of the suite start their WPF application differently.</summary>
internal enum HostKind
{
    /// <summary>Tomb Editor, Wad Tool, Sound Tool and the shared libraries (<c>WPFInitializer</c>).</summary>
    Suite,

    /// <summary>The TombIDE shell and the Scripting Studio (<c>ShellApplication</c>, the shell templates and the shell localizer).</summary>
    Ide
}

/// <summary>The command line of the <c>render</c> command.</summary>
internal sealed class RenderOptions
{
    /// <summary>Gets the folder that receives one sub folder per theme.</summary>
    public string Output { get; private set; } = string.Empty;

    /// <summary>Gets the themes to draw.</summary>
    public Theme[] Themes { get; private set; } = [Theme.Dark];

    /// <summary>Gets the words that a view name must contain (any of them) to be drawn; empty draws every view.</summary>
    public string[] Filters { get; private set; } = [];

    /// <summary>Gets the host to run, or <see langword="null"/> to run both, each in a process of its own.</summary>
    public HostKind? Host { get; private set; }

    /// <summary>Gets a value that tells whether every child of a spaced panel is also drawn collapsed, one picture each.</summary>
    public bool CollapseStates { get; private set; }

    /// <summary>Gets a value that tells whether every child of a panel of the view is also drawn with its visibility flipped, one picture each.</summary>
    public bool ToggleStates { get; private set; }

    /// <summary>Gets a value that tells whether the collapsed states are those of <see cref="CollapseAll"/>: the children of every panel that the XAML of a view declares.</summary>
    public bool CollapseAllPanels { get; private set; }

    /// <summary>Gets the size of a view that has no size of its own (a docked panel, a control).</summary>
    public (double Width, double Height) FixedSize { get; private set; } = (800.0, 600.0);

    /// <summary>Parses the arguments after the command name.</summary>
    /// <param name="args">The arguments.</param>
    /// <param name="error">The reason when the arguments are wrong.</param>
    /// <returns>The options, or <see langword="null"/> when the arguments are wrong.</returns>
    public static RenderOptions? Parse(IReadOnlyList<string> args, out string error)
    {
        var options = new RenderOptions();

        error = string.Empty;

        for (int i = 0; i < args.Count; i++)
        {
            string name = args[i];

            switch (name)
            {
                case "--output" when i + 1 < args.Count:
                    options.Output = Path.GetFullPath(args[++i]);
                    break;

                case "--themes" when i + 1 < args.Count:
                    options.Themes = [.. args[++i].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(Enum.Parse<Theme>)];
                    break;

                case "--filter" when i + 1 < args.Count:
                    options.Filters = args[++i].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                    break;

                case "--host" when i + 1 < args.Count:
                    options.Host = Enum.Parse<HostKind>(args[++i], ignoreCase: true);
                    break;

                case "--states" when i + 1 < args.Count:
                    string states = args[++i];

                    if (states is not ("collapse" or "collapse-all" or "toggle" or "none"))
                    {
                        error = "--states takes none, collapse, collapse-all or toggle.";

                        return null;
                    }

                    options.CollapseStates = states is "collapse" or "collapse-all";
                    options.CollapseAllPanels = states == "collapse-all";
                    options.ToggleStates = states == "toggle";
                    break;

                case "--size" when i + 1 < args.Count:
                    string[] parts = args[++i].Split('x');

                    if (parts.Length != 2 || !double.TryParse(parts[0], out double width) || !double.TryParse(parts[1], out double height))
                    {
                        error = "--size takes WIDTHxHEIGHT, such as 800x600.";

                        return null;
                    }

                    options.FixedSize = (width, height);
                    break;

                default:
                    error = "Unknown or incomplete argument: " + name;

                    return null;
            }
        }

        if (options.Output.Length == 0)
        {
            error = "--output is required.";

            return null;
        }

        return options;
    }
}
