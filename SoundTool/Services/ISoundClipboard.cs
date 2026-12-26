#nullable enable

namespace SoundTool.Services;

/// <summary>Holds the sound info that Copy puts aside and Paste takes back, as the bytes of its XML.</summary>
/// <remarks>The members throw when the clipboard cannot be used; a command of the kind Action lets that become a failed run, and no dialog opens.</remarks>
public interface ISoundClipboard
{
    /// <summary>Puts the bytes on the clipboard.</summary>
    /// <param name="data">The XML of the sound info.</param>
    void SetSound(byte[] data);

    /// <summary>Reads the bytes of a sound info from the clipboard.</summary>
    /// <returns>The bytes, or <see langword="null"/> when the clipboard holds no sound info.</returns>
    byte[]? GetSound();
}
