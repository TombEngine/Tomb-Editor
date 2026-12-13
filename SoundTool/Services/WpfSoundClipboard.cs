#nullable enable

using System.Windows;

namespace SoundTool.Services;

/// <summary>Keeps the sound info in the Windows clipboard under the format <c>SoundInfo</c>, which the WinForms tool used too.</summary>
public sealed class WpfSoundClipboard : ISoundClipboard
{
    private const string Format = "SoundInfo";

    /// <inheritdoc />
    public void SetSound(byte[] data)
        => Clipboard.SetData(Format, data);

    /// <inheritdoc />
    public byte[]? GetSound()
        => Clipboard.GetData(Format) as byte[];
}
