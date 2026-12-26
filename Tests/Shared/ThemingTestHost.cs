using System;
using System.IO;
using TombLib.Theming.Wpf;
using TombLib.WPF.Theming;

namespace TestSupport;

/// <summary>
/// The theme service of a test host: an <see cref="AppThemeService"/> with an in-memory store and a themes folder that does not exist, so a test
/// never reads or writes the configuration of a real installation, and a theme switch of a test touches no file.
/// </summary>
/// <remarks>
/// This file is linked into the test projects that start a WPF host. A host that calls <c>WPFInitializer.InitializeWPF</c> passes
/// <see cref="CreateOptions"/>; a host that builds its own application calls <see cref="Create"/>.
/// </remarks>
internal static class ThemingTestHost
{
    /// <summary>Makes the options of a test host: an in-memory store that holds <paramref name="storedId"/>, an in-memory store of the text rendering, and a user folder that is not created.</summary>
    /// <param name="storedId">The id the store holds at startup, or <see langword="null"/> for the built-in Dark theme.</param>
    /// <param name="userFolder">A folder of user themes, or <see langword="null"/> for one that does not exist.</param>
    public static AppThemeOptions CreateOptions(string? storedId = null, string? userFolder = null)
        => new(ThemeSelectionStore.InMemory(storedId), userFolder ?? Path.Combine(Path.GetTempPath(), "tomb-theming-test-" + Guid.NewGuid().ToString("N")))
        {
            Debounce = TimeSpan.FromMilliseconds(20),
            TextRendering = TextRenderingStore.InMemory()
        };

    /// <summary>
    /// Makes a theme service the way <c>WPFInitializer.InitializeWPF</c> does, on the application that exists: the dialogs bridge is registered
    /// and the stored theme is applied. Dispose the service to release the contributor slot of <c>ThemeManager</c>.
    /// </summary>
    /// <param name="storedId">The id the store holds at startup, or <see langword="null"/> for the built-in Dark theme.</param>
    /// <param name="userFolder">A folder of user themes, or <see langword="null"/> for one that does not exist.</param>
    public static AppThemeService Create(string? storedId = null, string? userFolder = null)
    {
        var themes = new AppThemeService(CreateOptions(storedId, userFolder));

        _ = themes.AddContributor(new DialogsThemeBridge());
        themes.ApplyStored();

        return themes;
    }
}
