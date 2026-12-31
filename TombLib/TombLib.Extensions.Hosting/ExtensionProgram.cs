using Microsoft.Extensions.Logging;
using System;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// Tells the extensions about the program: what it is, when the user can work with it and when it ends.
/// </summary>
public sealed class ExtensionProgram : IProgram
{
    /// <summary>The longest time that a program waits for its extensions when it ends.</summary>
    public static readonly TimeSpan EndingLimit = TimeSpan.FromSeconds(5);

    private readonly ExtensionEnvironment _environment;
    private readonly ExtensionNotices _notices;
    private readonly ILogger<ExtensionProgram>? _logger;
    private readonly IProgramTheme? _theme;

    // It lives as long as the process: work that goes on past the end can still ask its token.
    private readonly CancellationTokenSource _ending = new();

    private bool _wasDark;

    /// <summary>
    /// Initializes a new instance of the <see cref="ExtensionProgram"/> class.
    /// </summary>
    /// <param name="environment">Names the program.</param>
    /// <param name="notices">Calls the extensions.</param>
    /// <param name="logger">Takes what the extensions did not end in time.</param>
    /// <param name="theme">Tells whether the program is dark, or <see langword="null"/> when it has no themes.</param>
    public ExtensionProgram(ExtensionEnvironment environment, ExtensionNotices notices, ILogger<ExtensionProgram>? logger = null, IProgramTheme? theme = null)
    {
        _environment = environment;
        _notices = notices;
        _logger = logger;
        _theme = theme;

        if (theme is null)
            return;

        _wasDark = theme.IsDark;
        theme.Changed += TellTheme;
    }

    /// <inheritdoc />
    public event Func<ProgramNotice, Task>? Ready;

    /// <inheritdoc />
    public event Func<ProgramNotice, Task>? Ending;

    /// <inheritdoc />
    public event Func<ThemeNotice, Task>? ThemeChanged;

    /// <inheritdoc />
    public string Id => _environment.ProgramId;

    /// <inheritdoc />
    public string Name => _environment.ProgramName;

    /// <inheritdoc />
    public Version Version { get; } = ToThreeParts(typeof(ExtensionProgram).Assembly);

    /// <inheritdoc />
    public Version LibraryVersion { get; } = ToThreeParts(typeof(IExtension).Assembly);

    /// <inheritdoc />
    public string Language => _environment.GetLanguage() ?? "en";

    /// <inheritdoc />
    public bool IsDarkTheme => _theme?.IsDark == true;

    /// <inheritdoc />
    public CancellationToken CancellationToken => _ending.Token;

    /// <summary>Gets whether the main window was shown.</summary>
    public bool IsReady { get; private set; }

    /// <summary>Tells the extensions that the main window is shown. The program calls it once. When the user has closed the window by then, they hear only of the end.</summary>
    public void AnnounceReady()
    {
        if (CancellationToken.IsCancellationRequested)
            return;

        IsReady = true;
        _notices.Raise(Ready, new ProgramNotice(CancellationToken));
    }

    /// <summary>
    /// Ends the work of the extensions and tells them that the user has closed the program. The program calls it once, while the UI thread still runs, and keeps it running until the task ends.
    /// </summary>
    /// <param name="limit">The longest time to wait, or <see langword="null"/> for <see cref="EndingLimit"/>.</param>
    /// <returns>A task that ends when the extensions have ended or the time is over. It does not fail.</returns>
    public async Task EndAsync(TimeSpan? limit = null)
    {
        // It is not disposed, because an extension that is late can still ask it.
        var time = new CancellationTokenSource();

        // What listens to the token is code of the extensions, which must neither hold up the UI thread nor throw into the program.
        Task cancel = _ending.CancelAsync();
        Task all = Task.WhenAll(cancel, _notices.RaiseAsync(Ending, _ => new ProgramNotice(time.Token)));

        try
        {
            await all.WaitAsync(limit ?? EndingLimit);
        }
        catch (TimeoutException)
        {
            _logger?.LogWarning("The program ends although an extension still works.");
            _ = time.CancelAsync();
        }
        catch (Exception exception)
        {
            _logger?.LogError(exception, "An extension failed when its work was cancelled.");
        }
    }

    // Many themes are as dark as each other, and an extension has only the two.
    private void TellTheme()
    {
        if (IsDarkTheme == _wasDark)
            return;

        _wasDark = IsDarkTheme;
        _notices.Raise(ThemeChanged, new ThemeNotice(_wasDark));
    }

    // All programs of the suite have the version of the solution.
    private static Version ToThreeParts(Assembly assembly)
        => assembly.GetName().Version is { } version ? new Version(version.Major, version.Minor, Math.Max(version.Build, 0)) : new Version(0, 0, 0);
}
