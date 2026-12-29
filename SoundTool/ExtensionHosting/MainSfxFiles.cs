#nullable enable

using Nickelony.Toolkit.AsyncCoordination.Threading;
using NLog;
using SoundTool.Extensions;
using SoundTool.Sfx;
using SoundTool.ViewModels;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Extensions;
using TombLib.Extensions.GameData;
using TombLib.LevelData;
using TombLib.Wad;
using TombLib.WPF.Services.Abstract;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Threading;

namespace SoundTool.ExtensionHosting;

/// <summary>
/// Builds and unpacks MAIN.SFX files for the extensions, on a thread in the background and with a copy of the open catalog.
/// </summary>
/// <param name="viewModel">Holds the open catalog.</param>
/// <param name="catalog">Knows the revision of the catalog.</param>
/// <param name="text">The texts of SoundTool.</param>
/// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to work on the thread of the caller.</param>
public sealed class MainSfxFiles(MainViewModel viewModel, IOpenCatalog catalog, ILocalizationService text, IUiDispatcher? dispatcher = null) : IMainSfxFiles
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    /// <inheritdoc />
    public Task<MainSfxOutcome> BuildAsync(string file, string engine, string sampleFolder, long? expectedRevision = null, CancellationToken cancellationToken = default)
    {
        SoundFileRuns.CheckPath(file);
        SoundFileRuns.CheckPath(sampleFolder);

        TRVersion.Game[] versions = [.. MainSfxFile.Versions.Where(version => EngineCatalog.GetName(version) == engine)];

        if (versions.Length == 0)
            throw new ArgumentException($"There is no MAIN.SFX file for an engine \"{engine}\".", nameof(engine));

        return RunAsync(Build, expectedRevision, cancellationToken);

        MainSfxOutcome Build(IReadOnlyList<WadSoundInfo> sounds, string? catalogFile)
        {
            if (AgentFilePaths.AreSameFile(file, catalogFile))
                return Refuse(RefusalKind.NotPossible, text["~SoundTool.SoundFiles.IsCatalog"]);

            // Without the folder all samples would be silent.
            if (!Directory.Exists(sampleFolder))
                return Refuse(RefusalKind.NotPossible, text["~SoundTool.SoundFiles.NoSampleFolder"]);

            MainSfxBuild built = MainSfxFile.Write(sounds, versions[0], sampleFolder, file);

            return new MainSfxOutcome(OutcomeKind.Done) { SoundCount = built.Sounds, SampleCount = built.Samples, SilentSamples = built.MissingSamples };
        }
    }

    /// <inheritdoc />
    public Task<MainSfxOutcome> UnpackAsync(string file, string sampleFolder, long? expectedRevision = null, CancellationToken cancellationToken = default)
    {
        SoundFileRuns.CheckPath(file);
        SoundFileRuns.CheckPath(sampleFolder);

        return RunAsync(Unpack, expectedRevision, cancellationToken);

        MainSfxOutcome Unpack(IReadOnlyList<WadSoundInfo> sounds, string? catalogFile)
        {
            MainSfxExtraction unpacked = MainSfxFile.Extract(sounds, file, sampleFolder);

            return new MainSfxOutcome(OutcomeKind.Done) { SoundCount = unpacked.Sounds, SampleCount = unpacked.Samples };
        }
    }

    private static MainSfxOutcome Refuse(RefusalKind kind, string reason)
        => new(OutcomeKind.Refused) { Refusal = kind, Reason = reason };

    // The work gets the sounds of the catalog and its file.
    private async Task<MainSfxOutcome> RunAsync(Func<IReadOnlyList<WadSoundInfo>, string?, MainSfxOutcome> work, long? expectedRevision, CancellationToken cancellationToken)
    {
        (IReadOnlyList<WadSoundInfo> sounds, string? catalogFile, long revision) = await dispatcher
            .RunOnUiThreadAsync(() => (viewModel.CreateArchive().SoundInfos, viewModel.CurrentArchive, catalog.Revision), cancellationToken).ConfigureAwait(false);

        if (expectedRevision is { } expected && expected != revision)
            return Refuse(RefusalKind.Changed, text["~SoundTool.SoundEdits.CatalogChanged"]);

        if (sounds.Count == 0)
            return Refuse(RefusalKind.NotPossible, text["~SoundTool.SoundFiles.NoSounds"]);

        return await Task.Run(() => Run(() => work(sounds, catalogFile)), cancellationToken).ConfigureAwait(false);
    }

    private static MainSfxOutcome Run(Func<MainSfxOutcome> work)
    {
        try
        {
            return work();
        }
        catch (Exception exception)
        {
            s_logger.Warn(exception, "The work of an extension with a MAIN.SFX file failed.");

            return Refuse(RefusalKind.Failed, exception.Message);
        }
    }
}
