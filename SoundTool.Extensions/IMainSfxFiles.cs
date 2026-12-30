using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Extensions;

namespace SoundTool.Extensions;

/// <summary>
/// Builds the MAIN.SFX file of Tomb Raider 2 and 3 from the open catalog, and unpacks one. It can be used on any thread, and the work itself does not hold up the window.
/// Only SoundTool implements it, and a later version can add members.
/// </summary>
/// <remarks>
/// <para>
/// The file has the samples of the sounds that are included (<see cref="CatalogSound.Indexed"/>), one after the other in the order of the ids, and names none of them. So only the catalog that it was
/// built from can unpack it, with the same sounds included.
/// </para>
/// <para>The catalog is taken as it is when the call begins, with the changes that are not saved. It does not change, and no window asks or tells the user anything.</para>
/// </remarks>
/// <example>
/// Builds the file after each save of the catalog:
/// <code>
/// catalog.Saved += async notice =&gt;
/// {
///     MainSfxOutcome outcome = await sfx.BuildAsync(Path.Combine(game, "data", "main.sfx"), "TR3", samples, notice.Revision);
///
///     if (outcome.SilentSamples.Count &gt; 0)
///         messages.Show("Without a sound: " + string.Join(", ", outcome.SilentSamples), MessageKind.Warning);
/// };
/// </code>
/// </example>
public interface IMainSfxFiles
{
    /// <summary>
    /// Builds a MAIN.SFX file.
    /// </summary>
    /// <param name="file">The full path of the file, which is replaced when it exists. It cannot be the file of the open catalog.</param>
    /// <param name="engine">The name of the engine (<see cref="EngineInfo.Name"/>): <c>TR2</c> or <c>TR3</c>. The samples are converted to its format.</param>
    /// <param name="sampleFolder">The full path of the folder that has the samples, also in folders inside it. The reference project does not matter here.</param>
    /// <param name="expectedRevision">The revision that the catalog must have (<see cref="IOpenCatalog.Revision"/>), or <see langword="null"/>.</param>
    /// <param name="cancellationToken">Cancels a call that has not begun yet.</param>
    /// <returns>What became of it. <see cref="RefusalKind.NotPossible"/> means that the catalog has no sounds, that there is no such folder or that <paramref name="file"/> leads to the file of the catalog, and <see cref="RefusalKind.Failed"/> that the file could not be written.</returns>
    /// <exception cref="ArgumentException">A path is not a full path, or the engine has no such file.</exception>
    /// <exception cref="OperationCanceledException">The call was canceled, or SoundTool has ended.</exception>
    Task<MainSfxOutcome> BuildAsync(string file, string engine, string sampleFolder, long? expectedRevision = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Writes the samples of a MAIN.SFX file to files with the names that the open catalog has for them.
    /// </summary>
    /// <param name="file">The full path of the MAIN.SFX file.</param>
    /// <param name="sampleFolder">The full path of the folder that gets the samples. It is made when it does not exist, and files with the same names are replaced.</param>
    /// <param name="expectedRevision">The revision that the catalog must have, or <see langword="null"/>.</param>
    /// <param name="cancellationToken">Cancels a call that has not begun yet.</param>
    /// <returns>What became of it. <see cref="RefusalKind.NotPossible"/> means that the catalog has no sounds, and <see cref="RefusalKind.Failed"/> that the file does not belong to the catalog, which writes nothing, or could not be read or written.</returns>
    /// <exception cref="ArgumentException">A path is not a full path.</exception>
    /// <exception cref="OperationCanceledException">The call was canceled, or SoundTool has ended.</exception>
    Task<MainSfxOutcome> UnpackAsync(string file, string sampleFolder, long? expectedRevision = null, CancellationToken cancellationToken = default);
}

/// <summary>
/// What became of a work with a MAIN.SFX file.
/// </summary>
/// <param name="Kind">How it ended.</param>
public sealed record MainSfxOutcome(OutcomeKind Kind) : Outcome(Kind)
{
    /// <summary>Gets the number of sounds whose samples were written.</summary>
    public int SoundCount { get; init; }

    /// <summary>Gets the number of samples that were written.</summary>
    public int SampleCount { get; init; }

    /// <summary>Gets the names of the samples that were not found or could not be read. The built file has a silent sample for each.</summary>
    public IReadOnlyList<string> SilentSamples { get; init; } = [];
}
