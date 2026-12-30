using System;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Extensions;

namespace TombEditor.Extensions;

/// <summary>
/// Reads the pictures with the textures of the open level, and changes their files when the user agrees. It can be used on any thread.
/// Only Tomb Editor implements it, and a later version can add members.
/// </summary>
/// <remarks>
/// <see cref="LevelContent.Files"/> lists the files with the size of their pictures. The places are those of <see cref="PickedTexture"/>, in the picture as the level shows it: with magenta turned transparent and wide
/// pages split into double rows, where the level does so.
/// </remarks>
/// <example>
/// Turns the texture that begins at the left top corner of a file into shades of gray:
/// <code>
/// if (await textures.ReadAsync(file, 0, 0, 64, 64, cancellationToken) is not { } color)
///     return;
///
/// byte[] pixels = color.Pixels.ToArray();
///
/// for (int i = 0; i &lt; pixels.Length; i += 4)
///     pixels[i] = pixels[i + 1] = pixels[i + 2] = (byte)((pixels[i] + pixels[i + 1] + pixels[i + 2]) / 3);
///
/// TextureOutcome outcome = await textures.ChangeAsync(new TextureChange(file, 0, 0, color, new ExtensionPicture(64, 64, pixels)), cancellationToken);
/// </code>
/// </example>
public interface ILevelTextures
{
    /// <summary>
    /// Reads a part of a picture. The editor stays usable meanwhile.
    /// </summary>
    /// <param name="file">The full path of the file.</param>
    /// <param name="x">The left edge in pixels.</param>
    /// <param name="y">The top edge in pixels.</param>
    /// <param name="width">The width in pixels.</param>
    /// <param name="height">The height in pixels. One read takes 4,194,304 pixels at most, such as 2048 by 2048; read a larger picture in parts.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>A copy of the pixels, or <see langword="null"/> when the open level has not loaded the file or its picture does not have all of the part.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The part is empty, or larger than one read takes.</exception>
    /// <exception cref="OperationCanceledException">The read was canceled, or the editor has ended.</exception>
    Task<ExtensionPicture?> ReadAsync(string file, int x, int y, int width, int height, CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads the settings of a texture file, such as the sounds of footsteps on its squares. <see cref="ChangeTexture"/> changes them.
    /// </summary>
    /// <param name="file">The full path of the file.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The settings, or <see langword="null"/> when the open level does not use the file.</returns>
    /// <exception cref="OperationCanceledException">The read was canceled, or the editor has ended.</exception>
    Task<TextureSettings?> ReadSettingsAsync(string file, CancellationToken cancellationToken = default);

    /// <summary>
    /// Changes a part of a picture in its file, after the editor has asked the user. The level shows it when the task ends, and <see cref="IOpenLevel.Changed"/> tells it, maybe a second time when the editor sees the new file.
    /// </summary>
    /// <remarks>
    /// The user is asked for each change, so change all of a page at once. It is no undo step, like every work on a file outside of the level; <see cref="TextureChange.Before"/> is what can be put back.
    /// PNG and BMP files can be changed. The file is written anew, so what it holds beside the pixels is lost, such as a palette, a color profile or a comment. A file whose other pixels would not stay as they
    /// are is refused with <see cref="RefusalKind.NotPossible"/>, such as one with 16 bits for each color.
    /// </remarks>
    /// <param name="change">The change.</param>
    /// <param name="cancellationToken">Cancels the change as long as the user has not agreed. After that the file is written whole.</param>
    /// <returns>
    /// What became of it. <see cref="RefusalKind.Declined"/> means that the user did not want it, and <see cref="RefusalKind.Changed"/> that the level or the file does not show <see cref="TextureChange.Before"/> there any more.
    /// </returns>
    /// <exception cref="OperationCanceledException">The change was canceled, or the editor has ended.</exception>
    Task<TextureOutcome> ChangeAsync(TextureChange change, CancellationToken cancellationToken = default);
}

/// <summary>
/// A change of a part of a picture with textures. Pixels that are the same in both pictures stay as the file has them.
/// </summary>
/// <param name="File">The full path of the file, which the open level has loaded.</param>
/// <param name="X">The left edge in pixels.</param>
/// <param name="Y">The top edge in pixels.</param>
/// <param name="Before">What <see cref="ILevelTextures.ReadAsync"/> gave for the part.</param>
/// <param name="After">What it should be, in the same size.</param>
public sealed record TextureChange(string File, int X, int Y, ExtensionPicture Before, ExtensionPicture After);

/// <summary>
/// What became of a change of a picture with textures.
/// </summary>
/// <param name="Kind">How it ended.</param>
public sealed record TextureOutcome(OutcomeKind Kind) : Outcome(Kind);
