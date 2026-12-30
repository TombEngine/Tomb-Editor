#nullable enable

using Nickelony.Toolkit.AsyncCoordination.Threading;
using NLog;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombEditor.Documents;
using TombEditor.Extensions;
using TombEditor.Sessions;
using TombLib.Extensions;
using TombLib.Extensions.GameData;
using TombLib.Extensions.Hosting;
using TombLib.LevelData;
using TombLib.WPF.Services.Abstract;
using TombLib.Workbench.Threading;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Reads the pictures with the textures of the open level for one extension, and changes their files when the user agrees.
/// </summary>
/// <param name="extension">The extension.</param>
/// <param name="sessions">Gives the open level.</param>
/// <param name="document">Announces the pictures that were loaded again.</param>
/// <param name="user">Tells what the user is in the middle of.</param>
/// <param name="refusals">Says why a change is refused.</param>
/// <param name="runs">Knows the command that a change comes from.</param>
/// <param name="notices">Tells the extensions of the change, and this one that it is its own.</param>
/// <param name="messages">Asks the user.</param>
/// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to work on the thread of the caller.</param>
internal sealed class LevelTexturePixels(
    ExtensionManifest extension,
    ILevelSessionHost sessions,
    ICurrent<ILevelDocument> document,
    IUserActivity user,
    LevelEditRefusals refusals,
    ExtensionRuns runs,
    ExtensionNotices notices,
    IMessageService messages,
    IUiDispatcher? dispatcher = null) : ILevelTextures
{
    private const int MaxPixels = 4 * 1024 * 1024;

    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    /// <inheritdoc />
    public async Task<ExtensionPicture?> ReadAsync(string file, int x, int y, int width, int height, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan((long)width * height, MaxPixels, nameof(height));

        // The pixels of a loaded picture never change: a texture that is loaded again gets another picture.
        LevelTexture? texture = await dispatcher.RunOnUiThreadAsync(() => sessions.Current is { } session ? FindCopy(session, file) : null, cancellationToken).ConfigureAwait(false);

        return texture is not null && TextureFilePatch.Holds(texture.Image, x, y, width, height)
            ? await Task.Run(() => WadModelReader.ReadPicture(texture.Image, x, y, width, height), cancellationToken).ConfigureAwait(false)
            : null;
    }

    /// <inheritdoc />
    public Task<TextureSettings?> ReadSettingsAsync(string file, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(file);

        return dispatcher.RunOnUiThreadAsync(() =>
        {
            LevelSettings? settings = sessions.Current?.Level.Settings;

            return settings?.Textures.Find(texture => LevelTextures.IsFile(settings, texture.Path, file)) is { } found ? TextureSettingValues.Read(found, settings) : null;
        }, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<TextureOutcome> ChangeAsync(TextureChange change, CancellationToken cancellationToken = default)
    {
        (ExtensionPicture before, ExtensionPicture after) = (change.Before, change.After);

        if ((before.Width, before.Height) != (after.Width, after.Height))
            throw new ArgumentException("The pictures before and after the change do not have the same size.", nameof(change));

        // The UI thread need not know who asked it.
        ExtensionRun? run = runs.Current;
        LevelSession? session = null;
        LevelTexture? texture = null;

        TextureOutcome? refusal = await dispatcher.RunOnUiThreadAsync(() =>
        {
            session = sessions.Current;
            texture = session is null ? null : FindCopy(session, change.File);

            return GetRefusal(session, run) ?? (texture is null ? Refuse(RefusalKind.NotPossible, "TextureMissing", change.File) : null);
        }, cancellationToken).ConfigureAwait(false);

        if (refusal is not null)
            return refusal;

        try
        {
            TextureFilePatch? patch = null;
            TextureFileProblem? problem = await Task.Run(() => TextureFilePatch.TryCreate(change.File, texture!, change, out patch), cancellationToken).ConfigureAwait(false);

            if (problem is { } found)
                return Refuse(found is TextureFileProblem.OtherPicture or TextureFileProblem.OtherFile ? RefusalKind.Changed : RefusalKind.NotPossible, "TextureFile" + found, change.File);

            if (patch!.ChangedPixels == 0)
                return new TextureOutcome(OutcomeKind.Unchanged);

            refusal = await dispatcher.RunOnUiThreadAsync(() => Ask(session!, run, texture!, change.File, patch.ChangedPixels), cancellationToken).ConfigureAwait(false);

            if (refusal is not null)
                return refusal;

            if (!await Task.Run(patch.Write, CancellationToken.None).ConfigureAwait(false))
                return Refuse(RefusalKind.Changed, "TextureFileOtherFile", change.File);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            s_logger.Error(exception, "The change of the texture file '{0}' by an extension failed.", change.File);

            return Refuse(RefusalKind.Failed, "Failed", exception.Message);
        }

        await LoadAgainAsync(session!, change.File).ConfigureAwait(false);

        return new TextureOutcome(OutcomeKind.Done);
    }

    private TextureOutcome? Ask(LevelSession session, ExtensionRun? run, LevelTexture texture, string file, int count)
    {
        if (GetRefusal(session, run) is { } refusal)
            return refusal;

        // The picture can be another one since the new file was made.
        if (FindCopy(session, file) is not { } now || now.Image != texture.Image)
            return Refuse(RefusalKind.Changed, "TextureFileOtherPicture", file);

        string question = refusals.Describe("TextureFileQuestion", extension.Name, count, file);

        return messages.ShowConfirmation(question, refusals.Describe("TextureFileTitle"), defaultValue: false, isRisky: true)
            ? null
            : Refuse(RefusalKind.Declined, "TextureFileDeclined");
    }

    // The file is written, so nothing cancels this. The watcher of the files would load it too, but later, and only when the user has turned it on.
    private async Task LoadAgainAsync(LevelSession session, string file)
    {
        while (true)
        {
            (LevelSettings settings, List<(LevelTexture Texture, LevelTexture Copy)> textures) = await dispatcher.RunOnUiThreadAsync(
                () => (session.Level.Settings.Clone(), Find().ConvertAll(static texture => (texture, (LevelTexture)texture.Clone()))), CancellationToken.None).ConfigureAwait(false);

            await Task.Run(() => textures.ForEach(item => item.Copy.Reload(settings))).ConfigureAwait(false);

            if (await dispatcher.RunOnUiThreadAsync(() => !ReferenceEquals(sessions.Current, session) || TakeOver(textures), CancellationToken.None).ConfigureAwait(false))
                return;
        }

        List<LevelTexture> Find()
            => session.Level.Settings.Textures.FindAll(texture => LevelTextures.IsFile(session.Level.Settings, texture.Path, file));

        // The user works on while the file is read, and an undo can bring back an old picture. A texture that shows the file in another way by now needs another picture than the one that was read.
        bool TakeOver(List<(LevelTexture Texture, LevelTexture Copy)> textures)
        {
            if (!Find().SequenceEqual(textures.Select(static item => item.Texture), ReferenceEqualityComparer.Instance) || !textures.TrueForAll(static item => ShowTheSame(item.Texture, item.Copy)))
                return false;

            return notices.ChangeAs(extension.Id, () =>
            {
                foreach ((LevelTexture texture, LevelTexture copy) in textures)
                    texture.AssignContent(copy);

                document.Value.AnnounceLoadedTexturesChange(watchFiles: false);

                return true;
            });
        }
    }

    private static bool ShowTheSame(LevelTexture texture, LevelTexture copy)
        => (texture.Convert512PixelsToDoubleRows, texture.ReplaceMagentaWithTransparency) == (copy.Convert512PixelsToDoubleRows, copy.ReplaceMagentaWithTransparency);

    private static LevelTexture? FindCopy(LevelSession session, string file)
        => new LevelTextures(session.Level.Settings).FindFile(file) is { } texture ? (LevelTexture)texture.Clone() : null;

    private TextureOutcome? GetRefusal(LevelSession? session, ExtensionRun? run)
    {
        if (session is null)
            return Refuse(RefusalKind.NothingOpen, "NoLevel");

        if (!ReferenceEquals(sessions.Current, session) || run?.CanChange(session) == false)
            return Refuse(RefusalKind.NothingOpen, "GroupOfOtherLevel");

        if (run is { IsReadOnly: true })
            return Refuse(RefusalKind.NotPossible, "BeforeBuild");

        if (user.IsWindowOpen)
            return Refuse(RefusalKind.Busy, "WindowOpen");

        return user.IsDragging ? Refuse(RefusalKind.Busy, "Dragging") : null;
    }

    private TextureOutcome Refuse(RefusalKind kind, string reason, params object[] arguments)
        => new(OutcomeKind.Refused) { Refusal = kind, Reason = refusals.Describe(reason, arguments) };
}
