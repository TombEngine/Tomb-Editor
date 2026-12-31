#nullable enable

using System;
using System.IO;
using System.Xml.Serialization;

namespace TombLib.Wad.AnimationFiles;

/// <summary>
/// Reads one animation from the XML file (<c>.anim</c>) that the animation editor exports: the serialized <see cref="WadAnimation"/> with its parameters, key frames, state changes and commands.
/// </summary>
public static class AnimationXmlReader
{
    private static readonly XmlSerializer s_serializer = new(typeof(WadAnimation));

    /// <summary>Reads the animation of an XML file, with the sound and effect commands of older files moved to their current conditions.</summary>
    /// <param name="reader">The text of the file.</param>
    /// <returns>The animation.</returns>
    /// <exception cref="InvalidDataException">The file is not an animation of the animation editor.</exception>
    /// <remarks>
    /// The text is read as text, not as bytes: the editor writes the file in UTF-8 with a declaration that says UTF-16 (the encoding of the string that it serialized into first), so a
    /// reader that followed the declaration would refuse the file.
    /// </remarks>
    public static WadAnimation Read(TextReader reader)
    {
        object? read;

        try
        {
            read = s_serializer.Deserialize(reader);
        }
        catch (InvalidOperationException exception)
        {
            // The serializer reports XML that does not fit the type as an invalid operation, with the cause inside.
            throw new InvalidDataException("The file is not an animation of the animation editor: " + (exception.InnerException?.Message ?? exception.Message), exception);
        }

        if (read is not WadAnimation animation)
            throw new InvalidDataException("The file is not an animation of the animation editor.");

        foreach (var command in animation.AnimCommands)
        {
            if (command.Type is WadAnimCommandType.FlipEffect or WadAnimCommandType.PlaySound)
                command.ConvertLegacyConditions();
        }

        return animation;
    }
}
