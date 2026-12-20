using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.Localization;
using System.IO;
using System.Text.Json;
using TombEditor.Commands.LevelFiles;
using TombEditor.Composition;
using TombLib.Services;
using TombLib.Workbench.Commands;
using TombLib.WPF;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Tests.Composition;

/// <summary>
/// A command host over an editor of the test, with no owner window (as the runner of the characterization goldens gives), for the tests of the command groups. It builds the container
/// of the editor (<c>AddTombEditor</c>), so every registered group is in the catalog.
/// </summary>
internal sealed class GroupHostRig : IDisposable
{
    private readonly ServiceProvider _provider;
    private readonly string _paletteRecentsFile;

    private GroupHostRig(ServiceProvider provider, string paletteRecentsFile)
    {
        _provider = provider;
        _paletteRecentsFile = paletteRecentsFile;
        Host = provider.GetRequiredService<CommandHost>();
    }

    /// <summary>Gets the command host.</summary>
    public CommandHost Host { get; }

    /// <summary>Gets the container.</summary>
    public IServiceProvider Services => _provider;

    /// <summary>
    /// Makes the English texts of the editor, as the language service gives them.
    /// </summary>
    /// <returns>The localizer, with the English language loaded.</returns>
    public static Localizer CreateLocalizer()
    {
        Localizer localizer = AppLocalization.CreateLocalizer(AppLocalization.FindFolder());

        Assert.IsTrue(localizer.LoadLanguage("en"), "The English files were not found in " + AppLocalization.FindFolder() + ".");

        return localizer;
    }

    /// <summary>
    /// Creates a rig.
    /// </summary>
    /// <param name="editor">The editor that the commands run on, or <see langword="null"/> for none.</param>
    /// <param name="localized">Whether the container has the language service with the English texts; without it a title is the key of its text.</param>
    /// <param name="configure">Adds registrations after the root of the editor, for example a command group of the test.</param>
    /// <returns>The rig.</returns>
    public static GroupHostRig Create(Editor? editor, bool localized = false, Action<IServiceCollection>? configure = null)
    {
        var services = new ServiceCollection();

        services.AddSingleton<Func<IWindowOwner?>>(static () => null);

        if (localized)
            services.AddSingleton<ILocalizationService>(new LocalizationService(new AppLocalization(CreateLocalizer())));

        // The commands that the palette runs are kept in a file: a test never writes the file of the user.
        string recents = Path.Combine(Path.GetTempPath(), "te-palette-recents-" + Guid.NewGuid().ToString("N") + ".json");

        // A command that opens or saves a level never writes the recent files of the user.
        services.AddSingleton<IRecentLevelFiles>(new RecordedRecentLevelFiles());
        services.AddTombEditor(() => editor, paletteRecentsFile: recents);
        configure?.Invoke(services);

        return new GroupHostRig(services.BuildServiceProvider(), recents);
    }

    /// <summary>
    /// Runs a command by its id, with arguments as the JSON text of an agent.
    /// </summary>
    /// <param name="id">The id.</param>
    /// <param name="argumentsJson">The arguments, or <see langword="null"/> for none.</param>
    /// <returns>How the run ended.</returns>
    public CommandRunResult Run(string id, string? argumentsJson = null)
        => Host.RunAsync(CreateRequest(id, argumentsJson)).GetAwaiter().GetResult();

    /// <summary>
    /// Makes the request of a run.
    /// </summary>
    /// <param name="id">The id.</param>
    /// <param name="argumentsJson">The arguments, or <see langword="null"/> for none.</param>
    /// <returns>The request.</returns>
    public static CommandRunRequest CreateRequest(string id, string? argumentsJson)
    {
        if (argumentsJson is null)
            return new CommandRunRequest(id);

        // The request keeps a detached copy of the arguments, so the document can go.
        using var document = JsonDocument.Parse(argumentsJson);

        return new CommandRunRequest(id, document.RootElement);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _provider.Dispose();

        File.Delete(_paletteRecentsFile);
    }
}
