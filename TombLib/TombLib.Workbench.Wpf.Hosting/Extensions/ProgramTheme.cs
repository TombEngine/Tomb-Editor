using System;
using TombLib.Extensions.Hosting;
using TombLib.Theming.Wpf;

namespace TombLib.Workbench.Wpf.Extensions;

/// <summary>
/// Tells the extensions about the theme that the program shows.
/// </summary>
public sealed class ProgramTheme : IProgramTheme
{
    private readonly AppThemeService? _themes;

    /// <summary>
    /// Initializes a new instance of the <see cref="ProgramTheme"/> class and starts listening.
    /// </summary>
    /// <param name="themes">The themes of the program, or <see langword="null"/> when it has none.</param>
    public ProgramTheme(AppThemeService? themes = null)
    {
        _themes = themes;

        if (themes is not null)
            themes.CurrentChanged += (_, _) => Changed?.Invoke();
    }

    /// <inheritdoc />
    public event Action? Changed;

    /// <inheritdoc />
    public bool IsDark => _themes?.Current.IsDark == true;
}
