using DarkUI.WPF.Theming;
using DarkUI.WPF.Theming.VsCode;
using Microsoft.Extensions.Logging;
using System;
using System.IO;
using System.Text.Json;

namespace TombLib.Theming.Wpf;

/// <summary>
/// The link of one application to the suite theme (owner decision 58): whether it uses the shared theme, which theme that is, and the DarkUI base that it
/// shows when it does not have the theme. <see cref="AppThemeService"/> applies what the link says.
/// </summary>
/// <remarks>
/// The first time an application reads the file after the update (its name is not in the file yet), it joins the suite when the shared theme is its own
/// theme, or when there is no shared theme yet (its theme becomes the shared one), and stays out of it otherwise, so an update changes no theme on screen.
/// A file that cannot be read or written is logged; the application then keeps its own theme and the decision is made again at the next start.
/// </remarks>
internal sealed class SuiteThemeLink
{
    private readonly SuiteThemeOptions _options;
    private readonly ILogger _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="SuiteThemeLink"/> class. The file is not read yet.
    /// </summary>
    /// <param name="options">The shared file and the name of the application.</param>
    /// <param name="logger">Receives the warnings.</param>
    public SuiteThemeLink(SuiteThemeOptions options, ILogger logger)
    {
        _options = options;
        _logger = logger;
    }

    /// <summary>
    /// Gets the shared file.
    /// </summary>
    public string FilePath
        => _options.FilePath;

    /// <summary>
    /// Gets a value indicating whether the application uses the shared theme, as the file last said.
    /// </summary>
    public bool UsesSuiteTheme { get; private set; }

    /// <summary>
    /// Gets the shared theme as the file last said, or <see langword="null"/> when there is none.
    /// </summary>
    public string? ThemeId { get; private set; }

    /// <summary>
    /// Gets the DarkUI theme that the application shows while it does not have the shared theme, or <see langword="null"/> when the file names none.
    /// </summary>
    public BuiltInTheme? Base { get; private set; }

    /// <summary>
    /// Reads the file and decides, the first time, whether the application uses the shared theme.
    /// </summary>
    /// <param name="ownId">The theme that the application stores itself (empty for none, which is Dark).</param>
    /// <param name="getBase">Gives the DarkUI base of a theme of the catalog, or <see langword="null"/> when the catalog does not have it.</param>
    /// <returns>The id to apply: the shared theme when the application uses it, else <paramref name="ownId"/>.</returns>
    public string Resolve(string ownId, Func<string, BuiltInTheme?> getBase)
    {
        if (TryRead() is not { } state)
        {
            UsesSuiteTheme = false;

            return ownId;
        }

        if (state.Apps.TryGetValue(_options.AppName, out bool uses))
            Take(state, uses);
        else
            Join(state, ownId, getBase);

        return UsesSuiteTheme && ThemeId is { } shared ? shared : ownId;
    }

    /// <summary>
    /// Reads the file again after another application wrote it.
    /// </summary>
    /// <returns><see langword="true"/> when the file was read; the properties say what it holds.</returns>
    public bool Refresh()
    {
        if (TryRead() is not { } state)
            return false;

        Take(state, state.Apps.TryGetValue(_options.AppName, out bool uses) ? uses : UsesSuiteTheme);

        return true;
    }

    /// <summary>
    /// Writes the choice of the user: the application uses the shared theme, which becomes <paramref name="themeId"/>, or it keeps its own theme.
    /// </summary>
    /// <param name="usesSuiteTheme">Whether the application uses the shared theme.</param>
    /// <param name="themeId">The theme that the user picked.</param>
    /// <param name="themeBase">The DarkUI base of the theme.</param>
    public void Store(bool usesSuiteTheme, string themeId, BuiltInTheme themeBase)
    {
        UsesSuiteTheme = usesSuiteTheme;

        if (usesSuiteTheme)
        {
            ThemeId = themeId;
            Base = themeBase;
        }

        Write(usesSuiteTheme, usesSuiteTheme ? themeId : null, themeBase.Id);
    }

    /// <summary>
    /// Gets the DarkUI base of a theme: the theme itself for a built-in one, the <c>base</c> of its <c>darkui</c> object, or the DarkUI theme of its kind.
    /// </summary>
    /// <param name="entry">The theme.</param>
    /// <returns>The base.</returns>
    public static BuiltInTheme GetBase(ThemeCatalogEntry entry)
    {
        if (entry.BuiltIn is { } builtIn)
            return builtIn;

        if (entry.Loaded?.Section.Base is { } fileBase)
            return fileBase;

        return entry.Kind switch
        {
            VsCodeThemeKind.Light or VsCodeThemeKind.HighContrastLight => BuiltInThemes.Light,
            VsCodeThemeKind.HighContrastDark => BuiltInThemes.Black,
            _ => BuiltInThemes.Dark
        };
    }

    private void Take(SuiteThemeState state, bool uses)
    {
        UsesSuiteTheme = uses;
        ThemeId = state.ThemeId;
        Base = BuiltInThemes.Find(state.BaseId);
    }

    // The first start after the update: nothing that is on screen changes. The decision is made under the lock of the file, so two applications that start
    // together (TombIDE starts Tomb Editor and Wad Tool) see each other's decision: only the first one shares its theme.
    private void Join(SuiteThemeState read, string ownId, Func<string, BuiltInTheme?> getBase)
    {
        string own = string.IsNullOrWhiteSpace(ownId) ? BuiltInThemes.Dark.Id : ownId;
        string? ownBase = getBase(own)?.Id;

        SuiteThemeChange? Decide(SuiteThemeState state)
        {
            if (state.Apps.ContainsKey(_options.AppName))
                return null;

            return state.ThemeId is null
                ? new SuiteThemeChange(true, own, ownBase)
                : new SuiteThemeChange(string.Equals(state.ThemeId, own, StringComparison.OrdinalIgnoreCase));
        }

        try
        {
            SuiteThemeState written = SuiteThemeFile.Update(_options.FilePath, _options.AppName, Decide);

            Take(written, written.Apps.TryGetValue(_options.AppName, out bool uses) && uses);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(exception, "The suite theme file '{File}' cannot be written; the decision is made again at the next start.", _options.FilePath);

            // The decision holds for this run, from what the file held when it was read.
            SuiteThemeChange change = Decide(read) ?? new SuiteThemeChange(false);
            SuiteThemeState decided = change.ThemeId is null ? read : read with { ThemeId = change.ThemeId, BaseId = change.BaseId };

            Take(decided, change.UsesSuiteTheme);
        }

        _logger.LogInformation("{App} {Decision} the suite theme '{Theme}' (its own theme is '{Own}').", _options.AppName, UsesSuiteTheme ? "uses" : "stays out of", ThemeId, own);
    }

    private SuiteThemeState? TryRead()
    {
        try
        {
            return SuiteThemeFile.Read(_options.FilePath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or ArgumentException)
        {
            _logger.LogWarning(exception, "The suite theme file '{File}' cannot be read; this application keeps its own theme.", _options.FilePath);

            return null;
        }
    }

    private void Write(bool usesSuiteTheme, string? themeId, string? baseId)
    {
        try
        {
            SuiteThemeFile.Write(_options.FilePath, _options.AppName, usesSuiteTheme, themeId, baseId);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(exception, "The suite theme file '{File}' cannot be written; the other applications do not follow this choice.", _options.FilePath);
        }
    }
}
